using System.Globalization;
using System.Security.Cryptography;
using DoorDB;
using DoorDB.Enums;
using DoorWebApp.Contracts;
using DoorWebApp.Extensions;
using DoorWebApp.Models.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DoorWebApp.Controllers
{
    /// <summary>
    /// 補習服務契約電子簽署。
    /// 管理者：產生 → 送出審閱 →（提前開始紀錄）→ 確認成立／作廢。
    /// 學生（或其母帳號）：閱讀 → 取得驗證碼 → 勾選確認並簽署 → 下載副本。
    /// </summary>
    [Route("api/")]
    [ApiController]
    [Authorize]
    public class ContractController : ControllerBase
    {
        private const int RoleAdmin = 1;
        private const int OtpMinutes = 10;
        private const int OtpMaxAttempts = 5;
        private const int OtpResendSeconds = 60;

        private readonly DoorDbContext ctx;
        private readonly ILogger<ContractController> log;
        private readonly AuditLogWritter auditLog;

        public ContractController(ILogger<ContractController> log, DoorDbContext ctx, AuditLogWritter auditLog)
        {
            this.ctx = ctx;
            this.log = log;
            this.auditLog = auditLog;
        }

        private int OperatorId => User.Claims.Where(x => x.Type == "Id").Select(x => int.Parse(x.Value)).FirstOrDefault();
        private string OperatorName => User.Identity?.Name ?? "N/A";

        private Task<bool> IsAdminAsync() =>
            ctx.TblUsers.AnyAsync(u => u.Id == OperatorId && !u.IsDelete && u.Roles.Any(r => r.Id == RoleAdmin));

        private static APIResponse<T> Fail<T>(APIResultCode code, string msg) => new() { result = code, msg = msg };
        private static APIResponse<T> Ok<T>(T content) => new() { result = APIResultCode.success, msg = "success", content = content };

        // ════════════════════════════ 管理者 ════════════════════════════

        public class ReqContractTarget
        {
            public int userId { get; set; }
            public int studentPermissionFeeId { get; set; }
            /// <summary>首堂日 yyyy-MM-dd；未填時取今天之後第一堂</summary>
            public string? firstLessonDate { get; set; }
            /// <summary>排課方式：1=固定時段、2=彈性約課；未填時依課程方案帶入</summary>
            public int? slotMode { get; set; }
        }

        public class ReqContractNote
        {
            public string? note { get; set; }
        }

        /// <summary>學生的繳費期別與契約清單（管理者開啟契約視窗時使用）。</summary>
        [HttpGet("v1/Contract/Student/{userId}")]
        public async Task<IActionResult> GetStudentContracts(int userId)
        {
            if (!await IsAdminAsync()) return base.Ok(Fail<object>(APIResultCode.contract_forbidden, "僅管理者可操作"));

            var user = await ctx.TblUsers.FirstOrDefaultAsync(u => u.Id == userId && !u.IsDelete);
            if (user is null) return base.Ok(Fail<object>(APIResultCode.user_not_found, "查無學生"));

            var fees = await ctx.TblStudentPermissionFee
                .Where(f => !f.IsDelete && f.StudentPermission!.UserId == userId && !f.StudentPermission.IsDelete)
                .OrderByDescending(f => f.Id)
                .Select(f => new
                {
                    studentPermissionFeeId = f.Id,
                    courseName = f.StudentPermission!.Course!.Name,
                    teacherName = f.StudentPermission.Teacher!.DisplayName,
                    hours = f.Hours,
                    totalAmount = f.TotalAmount,
                    courseDeadline = f.CourseDeadline,
                    paid = f.Payment != null && !f.Payment.IsDelete,
                    createdTime = f.CreatedTime,
                })
                .Take(30)
                .ToListAsync();

            var contracts = await ctx.TblContract
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.Id)
                .Select(c => ContractSummary(c))
                .ToListAsync();

            return base.Ok(Ok<object>(new
            {
                userId,
                displayName = user.DisplayName,
                isMinor = ContractRenderer.IsMinor(user.Birthday, DateTime.Now),
                fees,
                contracts,
            }));
        }

        /// <summary>預覽契約（不寫入），並列出缺少的必要資料。</summary>
        [HttpPost("v1/Contract/Preview")]
        public async Task<IActionResult> Preview(ReqContractTarget req)
        {
            if (!await IsAdminAsync()) return base.Ok(Fail<object>(APIResultCode.contract_forbidden, "僅管理者可操作"));
            try
            {
                var data = await ContractRenderer.CollectAsync(ctx, req.userId, req.studentPermissionFeeId, ParseDate(req.firstLessonDate), DateTime.Now, req.slotMode);
                return base.Ok(Ok<object>(new
                {
                    html = ContractRenderer.RenderReview(data),
                    missing = data.Missing,
                    data.IsMinor,
                    signerEmail = ContractRenderer.MaskEmail(data.SignerEmail),
                    firstLessonDate = data.FirstLessonDate?.ToString("yyyy-MM-dd"),
                    plannedDates = data.PlannedDates,
                    slotMode = data.SlotMode,
                }));
            }
            catch (InvalidOperationException ex)
            {
                return base.Ok(Fail<object>(APIResultCode.data_not_found, ex.Message));
            }
        }

        /// <summary>送出審閱：固定契約內容、記錄提供時間，並以 Email 通知簽署人。</summary>
        [HttpPost("v1/Contract/Send")]
        public async Task<IActionResult> Send(ReqContractTarget req)
        {
            if (!await IsAdminAsync()) return base.Ok(Fail<object>(APIResultCode.contract_forbidden, "僅管理者可操作"));
            try
            {
                var active = await ctx.TblContract.AnyAsync(c => c.UserId == req.userId
                    && (c.Status == ContractRenderer.StatusReviewing || c.Status == ContractRenderer.StatusPendingConfirm));
                if (active)
                    return base.Ok(Fail<object>(APIResultCode.contract_state_invalid, "這位學生已有審閱中或待確認的契約，請先處理或作廢"));

                var now = DateTime.Now;
                var data = await ContractRenderer.CollectAsync(ctx, req.userId, req.studentPermissionFeeId, ParseDate(req.firstLessonDate), now, req.slotMode);
                if (data.Missing.Count > 0)
                    return base.Ok(new APIResponse<object> { result = APIResultCode.contract_data_incomplete, msg = "契約資料不完整", content = data.Missing });

                var html = ContractRenderer.RenderReview(data);
                var contract = new TblContract
                {
                    UserId = req.userId,
                    StudentPermissionFeeId = req.studentPermissionFeeId,
                    Version = ContractRenderer.Version,
                    Status = ContractRenderer.StatusReviewing,
                    ReviewHtml = html,
                    ReviewHash = ContractRenderer.Sha256(html),
                    ProvidedTime = now,
                    ReviewEndTime = now.AddDays(ContractRenderer.ReviewDays),
                    ProvidedBy = OperatorName,
                    IsMinor = data.IsMinor,
                    SignerEmail = data.SignerEmail,
                    CreatedTime = now,
                    ModifiedTime = now,
                };
                ctx.TblContract.Add(contract);
                await ctx.SaveChangesAsync();
                auditLog.WriteAuditLog(AuditActType.Create, $"Contract sent for review. ContractId={contract.Id}, UserId={req.userId}, FeeId={req.studentPermissionFeeId}", OperatorName);

                string? mailWarning = null;
                try
                {
                    var studentName = data.Values["StudentName"];
                    MailSender.Send(contract.SignerEmail!, $"樂光音樂教室 補習服務契約審閱通知（{studentName}）",
                        $"<p>您好：</p><p>樂光音樂教室已提供 {studentName} 的補習服務契約（版本 {contract.Version}），完整內容如附件，" +
                        $"也可登入系統後於「契約文件」頁面閱讀。</p><p>審閱期間：{contract.ProvidedTime:yyyy/MM/dd HH:mm} 至 {contract.ReviewEndTime:yyyy/MM/dd HH:mm}。" +
                        "詳閱後即可於系統內完成簽署，也可待審閱期滿再簽署；如有疑問請洽官方 LINE @jxp6956p 或 03-4225220。</p>",
                        new MailSender.Attachment($"補習服務契約_{studentName}_審閱版.pdf", ContractPdf.Render(html)));
                }
                catch (Exception ex)
                {
                    log.LogError(ex, "Contract review mail failed. ContractId={Id}", contract.Id);
                    mailWarning = "契約已送出審閱，但 Email 通知寄送失敗；學生仍可登入系統閱讀。";
                }

                return base.Ok(new APIResponse<object> { result = APIResultCode.success, msg = mailWarning ?? "success", content = new { contractId = contract.Id } });
            }
            catch (InvalidOperationException ex)
            {
                return base.Ok(Fail<object>(APIResultCode.data_not_found, ex.Message));
            }
        }

        /// <summary>記錄學生主動要求在審閱期內提前開始（第二條第六款），寫入契約完成紀錄；選填，不影響是否可簽署。</summary>
        [HttpPost("v1/Contract/{id}/EarlyStart")]
        public async Task<IActionResult> EarlyStart(int id, ReqContractNote req)
        {
            if (!await IsAdminAsync()) return base.Ok(Fail<object>(APIResultCode.contract_forbidden, "僅管理者可操作"));
            if (string.IsNullOrWhiteSpace(req.note))
                return base.Ok(Fail<object>(APIResultCode.missing_parameter, "請記錄學生提出的時間、原始要求與說明內容"));

            var c = await ctx.TblContract.FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return base.Ok(Fail<object>(APIResultCode.contract_not_found, "查無契約"));
            if (c.Status != ContractRenderer.StatusReviewing) return base.Ok(Fail<object>(APIResultCode.contract_state_invalid, "僅審閱中的契約可記錄"));

            c.EarlyStartNote = req.note.Trim();
            c.EarlyStartTime = DateTime.Now;
            c.EarlyStartBy = OperatorName;
            c.ModifiedTime = DateTime.Now;
            await ctx.SaveChangesAsync();
            auditLog.WriteAuditLog(AuditActType.Modify, $"Contract early start recorded. ContractId={id}", OperatorName);
            return base.Ok(Ok<object>(ContractSummary(c)));
        }

        /// <summary>樂光確認成立，並寄送正式副本。</summary>
        [HttpPost("v1/Contract/{id}/Confirm")]
        public async Task<IActionResult> Confirm(int id)
        {
            if (!await IsAdminAsync()) return base.Ok(Fail<object>(APIResultCode.contract_forbidden, "僅管理者可操作"));

            var c = await ctx.TblContract.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return base.Ok(Fail<object>(APIResultCode.contract_not_found, "查無契約"));
            if (c.Status != ContractRenderer.StatusPendingConfirm) return base.Ok(Fail<object>(APIResultCode.contract_state_invalid, "僅待確認的契約可確認成立"));

            c.Status = ContractRenderer.StatusEstablished;
            c.ConfirmedTime = DateTime.Now;
            c.ConfirmedBy = OperatorName;
            c.ModifiedTime = DateTime.Now;
            await ctx.SaveChangesAsync();
            auditLog.WriteAuditLog(AuditActType.Modify, $"Contract confirmed. ContractId={id}", OperatorName);

            string? mailWarning = null;
            try
            {
                var copy = ContractRenderer.CurrentDocument(WithCopySent(c, DateTime.Now));
                MailSender.Send(c.SignerEmail!, $"樂光音樂教室 補習服務契約副本（{c.User.DisplayName}）",
                    $"<p>您好：</p><p>{c.User.DisplayName} 的補習服務契約已於 {c.ConfirmedTime:yyyy/MM/dd HH:mm} 成立，正式副本如附件，" +
                    "也可隨時登入系統於「契約文件」頁面下載。</p>",
                    new MailSender.Attachment($"補習服務契約_{c.User.DisplayName}_{c.ConfirmedTime:yyyyMMdd}.pdf", ContractPdf.Render(copy)));
                c.CopySentTime = DateTime.Now;
                await ctx.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Contract copy mail failed. ContractId={Id}", id);
                mailWarning = "契約已成立，但副本 Email 寄送失敗；學生仍可登入系統下載。";
            }

            return base.Ok(new APIResponse<object> { result = APIResultCode.success, msg = mailWarning ?? "success", content = ContractSummary(c) });
        }

        /// <summary>作廢（尚未成立的契約，例如資料有誤需重新產生）。</summary>
        [HttpPost("v1/Contract/{id}/Void")]
        public async Task<IActionResult> Void(int id, ReqContractNote req)
        {
            if (!await IsAdminAsync()) return base.Ok(Fail<object>(APIResultCode.contract_forbidden, "僅管理者可操作"));
            if (string.IsNullOrWhiteSpace(req.note)) return base.Ok(Fail<object>(APIResultCode.missing_parameter, "請填寫作廢原因"));

            var c = await ctx.TblContract.FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return base.Ok(Fail<object>(APIResultCode.contract_not_found, "查無契約"));
            if (c.Status is not (ContractRenderer.StatusReviewing or ContractRenderer.StatusPendingConfirm))
                return base.Ok(Fail<object>(APIResultCode.contract_state_invalid, "已成立或已作廢的契約不可作廢"));

            c.Status = ContractRenderer.StatusVoid;
            c.VoidReason = req.note.Trim();
            c.OtpHash = null;
            c.ModifiedTime = DateTime.Now;
            await ctx.SaveChangesAsync();
            auditLog.WriteAuditLog(AuditActType.Modify, $"Contract voided. ContractId={id}, Reason={c.VoidReason}", OperatorName);
            return base.Ok(Ok<object>(ContractSummary(c)));
        }

        /// <summary>審閱中與待確認的契約（管理者首頁提示用）。</summary>
        [HttpGet("v1/Contracts/Open")]
        public async Task<IActionResult> OpenContracts()
        {
            if (!await IsAdminAsync()) return base.Ok(Fail<object>(APIResultCode.contract_forbidden, "僅管理者可操作"));
            var rows = await ctx.TblContract
                .Where(c => c.Status == ContractRenderer.StatusReviewing || c.Status == ContractRenderer.StatusPendingConfirm)
                .OrderBy(c => c.Status == ContractRenderer.StatusPendingConfirm ? 0 : 1).ThenBy(c => c.Id)
                .Select(c => new { c.Id, c.UserId, studentName = c.User.DisplayName, summary = ContractSummary(c) })
                .ToListAsync();
            return base.Ok(Ok<object>(rows));
        }

        /// <summary>管理者下載契約文件。</summary>
        [HttpGet("v1/Contract/{id}/Document")]
        public async Task<IActionResult> AdminDocument(int id)
        {
            if (!await IsAdminAsync()) return Forbid();
            var c = await ctx.TblContract.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return NotFound();
            return DocumentFile(c);
        }

        // ════════════════════════════ 學生 ════════════════════════════

        public class ReqSendCode
        {
            public int signerRole { get; set; }
        }

        public class ReqSign
        {
            public int signerRole { get; set; }
            public string signerName { get; set; } = "";
            public string code { get; set; } = "";
            public List<string> checks { get; set; } = new();
        }

        /// <summary>登入者本人或其子帳號（母帳號代為處理）的契約。</summary>
        private IQueryable<TblContract> MyContractsQuery()
        {
            var me = OperatorId;
            return ctx.TblContract.Where(c => c.Status != ContractRenderer.StatusVoid
                                              && (c.UserId == me || c.User.ParentId == me));
        }

        [HttpGet("v1/MyContracts")]
        public async Task<IActionResult> MyContracts()
        {
            var rows = await MyContractsQuery()
                .OrderByDescending(c => c.Id)
                .Select(c => new { c.Id, studentName = c.User.DisplayName, summary = ContractSummary(c) })
                .ToListAsync();
            return base.Ok(Ok<object>(rows));
        }

        [HttpGet("v1/MyContract/{id}")]
        public async Task<IActionResult> MyContract(int id)
        {
            var c = await MyContractsQuery().Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return base.Ok(Fail<object>(APIResultCode.contract_not_found, "查無契約"));

            return base.Ok(Ok<object>(new
            {
                c.Id,
                studentName = c.User.DisplayName,
                summary = ContractSummary(c),
                html = ContractRenderer.CurrentDocument(c),
                c.IsMinor,
                // 未成年由法定代理人簽署；成年由學生本人簽署
                signerRole = c.IsMinor ? ContractRenderer.SignerGuardian : ContractRenderer.SignerAdultStudent,
                signerRoleName = ContractRenderer.SignerRoleName(c.IsMinor ? ContractRenderer.SignerGuardian : ContractRenderer.SignerAdultStudent),
                defaultSignerName = c.IsMinor ? c.User.GuardianName : c.User.DisplayName,
                signerEmail = ContractRenderer.MaskEmail(c.SignerEmail),
                requiredChecks = ContractRenderer.ChecksFor(c.IsMinor),
            }));
        }

        /// <summary>寄送簽署驗證碼到簽署人 Email。</summary>
        [HttpPost("v1/MyContract/{id}/SendCode")]
        public async Task<IActionResult> SendCode(int id, ReqSendCode req)
        {
            var c = await MyContractsQuery().FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return base.Ok(Fail<object>(APIResultCode.contract_not_found, "查無契約"));

            var error = CheckCanSign(c, req.signerRole);
            if (error is not null) return base.Ok(error);

            var now = DateTime.Now;
            if (c.OtpSentTime is not null && (now - c.OtpSentTime.Value).TotalSeconds < OtpResendSeconds)
                return base.Ok(Fail<object>(APIResultCode.contract_code_invalid, $"驗證碼已寄出，請 {OtpResendSeconds} 秒後再重新寄送"));

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            c.OtpHash = ContractRenderer.Sha256($"{c.Id}:{code}");
            c.OtpSentTime = now;
            c.OtpExpireTime = now.AddMinutes(OtpMinutes);
            c.OtpAttempts = 0;
            c.OtpSignerRole = req.signerRole;
            c.ModifiedTime = now;
            await ctx.SaveChangesAsync();

            try
            {
                MailSender.Send(c.SignerEmail!, "樂光音樂教室 契約簽署驗證碼",
                    $"<p>您的契約簽署驗證碼為：<b style=\"font-size:20px\">{code}</b></p><p>{OtpMinutes} 分鐘內有效。若非本人操作，請忽略此信並與樂光聯繫。</p>");
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Contract OTP mail failed. ContractId={Id}", id);
                return base.Ok(Fail<object>(APIResultCode.unknow_error, "驗證碼寄送失敗，請稍後再試或聯繫樂光"));
            }

            return base.Ok(Ok<object>(new { sentTo = ContractRenderer.MaskEmail(c.SignerEmail), expireMinutes = OtpMinutes }));
        }

        /// <summary>簽署並送出：驗證碼 + 全部確認項目，送出後狀態為「待樂光確認」。</summary>
        [HttpPost("v1/MyContract/{id}/Sign")]
        public async Task<IActionResult> Sign(int id, ReqSign req)
        {
            var c = await MyContractsQuery().Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return base.Ok(Fail<object>(APIResultCode.contract_not_found, "查無契約"));

            var error = CheckCanSign(c, req.signerRole);
            if (error is not null) return base.Ok(error);

            if (string.IsNullOrWhiteSpace(req.signerName))
                return base.Ok(Fail<object>(APIResultCode.missing_parameter, "請填寫簽署人姓名"));

            var required = ContractRenderer.ChecksFor(c.IsMinor);
            var checks = (req.checks ?? new()).ToHashSet();
            if (required.Any(k => !checks.Contains(k)))
                return base.Ok(Fail<object>(APIResultCode.missing_parameter, "請逐項勾選全部確認項目"));

            var now = DateTime.Now;
            if (c.OtpHash is null || c.OtpExpireTime is null || now > c.OtpExpireTime || c.OtpSignerRole != req.signerRole)
                return base.Ok(Fail<object>(APIResultCode.contract_code_invalid, "驗證碼已失效，請重新取得"));
            if (c.OtpAttempts >= OtpMaxAttempts)
                return base.Ok(Fail<object>(APIResultCode.contract_code_invalid, "驗證碼錯誤次數過多，請重新取得"));
            if (ContractRenderer.Sha256($"{c.Id}:{(req.code ?? "").Trim()}") != c.OtpHash)
            {
                c.OtpAttempts++;
                await ctx.SaveChangesAsync();
                return base.Ok(Fail<object>(APIResultCode.contract_code_invalid, $"驗證碼錯誤（剩餘 {OtpMaxAttempts - c.OtpAttempts} 次）"));
            }

            c.SignerRole = req.signerRole;
            c.SignerName = req.signerName.Trim();
            c.SignedByUserId = OperatorId;
            c.SignedTime = now;
            c.SignedIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
            c.SignedUserAgent = Request.Headers.UserAgent.ToString() is { Length: > 300 } ua ? ua[..300] : Request.Headers.UserAgent.ToString();
            c.Checks = string.Join(",", required.Where(checks.Contains));
            c.OtpHash = null;
            c.SignedHtml = ContractRenderer.ApplyRecords(c.ReviewHtml, ContractRenderer.SignRecords(c));
            c.SignedHash = ContractRenderer.Sha256(c.SignedHtml);
            c.Status = ContractRenderer.StatusPendingConfirm;
            c.ModifiedTime = now;
            await ctx.SaveChangesAsync();
            auditLog.WriteAuditLog(AuditActType.Modify, $"Contract signed. ContractId={id}, SignerRole={c.SignerRole}, IP={c.SignedIp}", OperatorName);

            return base.Ok(Ok<object>(ContractSummary(c)));
        }

        [HttpGet("v1/MyContract/{id}/Document")]
        public async Task<IActionResult> MyDocument(int id)
        {
            var c = await MyContractsQuery().Include(x => x.User).FirstOrDefaultAsync(x => x.Id == id);
            if (c is null) return NotFound();
            return DocumentFile(c);
        }

        // ════════════════════════════ 共用 ════════════════════════════

        private static object ContractSummary(TblContract c) => new
        {
            contractId = c.Id,
            c.Version,
            c.Status,
            statusName = ContractRenderer.StatusName(c.Status),
            c.ProvidedTime,
            c.ReviewEndTime,
            reviewCompleted = DateTime.Now >= c.ReviewEndTime,
            earlyStart = c.EarlyStartTime != null,
            canSign = c.Status == ContractRenderer.StatusReviewing,
            c.IsMinor,
            c.SignerName,
            signerRoleName = ContractRenderer.SignerRoleName(c.SignerRole),
            c.SignedTime,
            c.ConfirmedTime,
            c.CopySentTime,
            c.VoidReason,
        };

        private static APIResponse<object>? CheckCanSign(TblContract c, int signerRole)
        {
            // 審閱期內也可簽署（不須等滿五日）；審閱起訖與實際簽署時間仍照實記錄於契約
            if (c.Status != ContractRenderer.StatusReviewing)
                return Fail<object>(APIResultCode.contract_state_invalid, "這份契約目前不需要簽署");
            var expected = c.IsMinor ? ContractRenderer.SignerGuardian : ContractRenderer.SignerAdultStudent;
            if (signerRole != expected)
                return Fail<object>(APIResultCode.contract_forbidden, c.IsMinor ? "學生未成年，須由法定代理人簽署" : "成年學生須由本人簽署");
            if (string.IsNullOrWhiteSpace(c.SignerEmail))
                return Fail<object>(APIResultCode.contract_data_incomplete, "缺少簽署人 Email，請聯繫樂光補正");
            return null;
        }

        private static TblContract WithCopySent(TblContract c, DateTime sentTime)
        {
            c.CopySentTime ??= sentTime;
            return c;
        }

        private FileContentResult DocumentFile(TblContract c)
        {
            var html = ContractRenderer.CurrentDocument(c);
            var suffix = c.Status switch
            {
                ContractRenderer.StatusEstablished => "正式副本",
                ContractRenderer.StatusPendingConfirm => "已簽署",
                _ => "審閱版",
            };
            return File(ContractPdf.Render(html), "application/pdf", $"補習服務契約_{c.User.DisplayName}_{suffix}.pdf");
        }

        private static DateTime? ParseDate(string? s) =>
            DateTime.TryParseExact(s?.Replace('/', '-'), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }
}
