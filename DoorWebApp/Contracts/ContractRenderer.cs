using System.Globalization;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DoorDB;
using Microsoft.EntityFrameworkCore;

namespace DoorWebApp.Contracts
{
    /// <summary>
    /// 補習服務契約：讀取範本、依學生與繳費期別填入附件一、檢查必要資料、寫入簽署 / 確認紀錄。
    /// 範本中 {{Key}} 於送出審閱時填入並固定；data-rec="Key" 的欄位於簽署、樂光確認時才寫入。
    /// </summary>
    public static class ContractRenderer
    {
        public const string Version = "2026.11.09";
        private const string TemplateResource = "DoorWebApp.Contracts.contract-v20261109.html";
        public const int ReviewDays = 5;
        public const int AdultAge = 18;

        public const int StatusReviewing = 1;
        public const int StatusPendingConfirm = 2;
        public const int StatusEstablished = 3;
        public const int StatusVoid = 9;

        public const int SignerAdultStudent = 1;
        public const int SignerGuardian = 2;

        /// <summary>簽署人須勾選的項目；C 僅法定代理人簽署時需要。</summary>
        public static readonly string[] RequiredChecks = { "CheckA", "CheckB1", "CheckB2", "CheckB3", "CheckB4", "CheckD" };
        public const string GuardianCheck = "CheckC";

        /// <summary>依契約附件三的順序 (A、B1~B4、C、D) 列出這份契約須勾選的項目。</summary>
        public static string[] ChecksFor(bool isMinor) => isMinor
            ? new[] { "CheckA", "CheckB1", "CheckB2", "CheckB3", "CheckB4", GuardianCheck, "CheckD" }
            : RequiredChecks;

        private static readonly Lazy<string> template = new(() =>
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(TemplateResource)
                               ?? throw new InvalidOperationException($"Contract template not found: {TemplateResource}");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        });

        public static string StatusName(int status) => status switch
        {
            StatusReviewing => "審閱中",
            StatusPendingConfirm => "待樂光確認",
            StatusEstablished => "已成立",
            StatusVoid => "已作廢",
            _ => "未知",
        };

        public static string SignerRoleName(int? role) => role switch
        {
            SignerAdultStudent => "成年學生本人",
            SignerGuardian => "法定代理人代為簽署",
            _ => "",
        };

        public static string PlanName(int planType) => planType switch
        {
            1 => "五週次四堂",
            2 => "60天四堂",
            3 => "單堂",
            _ => "",
        };

        public static string Sha256(string text) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

        public static string MaskEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) return "";
            var at = email.IndexOf('@');
            var name = email[..at];
            var visible = name.Length <= 2 ? name[..1] : name[..2];
            return $"{visible}***{email[at..]}";
        }

        public static bool IsMinor(string? birthday, DateTime at)
        {
            if (!DateTime.TryParseExact(birthday, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var b)) return false;
            var age = at.Year - b.Year;
            if (at.Date < b.Date.AddYears(age)) age--;
            return age < AdultAge;
        }

        private static string Tw(DateTime t) => t.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
        private static string Weekday(DateTime d) => "日一二三四五六"[(int)d.DayOfWeek].ToString();
        private static string OrNone(string? s, string none = "無") => string.IsNullOrWhiteSpace(s) ? none : s.Trim();

        /// <summary>上課時間：開始時間加每堂分鐘數（例 09:00 + 50 → 09:00–09:50）；分鐘數未設定時沿用課表結束時間。</summary>
        private static string LessonTime(string start, string end, int minutes)
        {
            if (minutes > 0 && TimeSpan.TryParse(start, CultureInfo.InvariantCulture, out var s))
                return $"{s:hh\\:mm}–{s.Add(TimeSpan.FromMinutes(minutes)):hh\\:mm}";
            return $"{start}–{end}";
        }

        // ── 附件一資料 ──────────────────────────────────────────────

        public sealed class ContractData
        {
            public Dictionary<string, string> Values { get; } = new();
            public List<string> Missing { get; } = new();
            public bool IsMinor { get; set; }
            /// <summary>驗證碼與副本寄送的 Email（未成年 = 法定代理人 Email）</summary>
            public string SignerEmail { get; set; } = "";
            public DateTime? FirstLessonDate { get; set; }
            public List<string> PlannedDates { get; } = new();
            /// <summary>本份契約採用的排課方式（SlotFixed／SlotFlexible）</summary>
            public int SlotMode { get; set; }
        }

        /// <summary>排課方式：固定時段</summary>
        public const int SlotFixed = 1;
        /// <summary>排課方式：彈性約課（依第七條）</summary>
        public const int SlotFlexible = 2;

        /// <summary>課程方案預設的排課方式：60天四堂為彈性約課，其餘為固定時段。</summary>
        public static int DefaultSlotMode(int planType) => planType == 2 ? SlotFlexible : SlotFixed;

        /// <summary>
        /// 依學生、繳費期別與首堂日收集附件一資料，並列出缺少的必要資料。
        /// slotMode 未指定時依課程方案帶入預設值。
        /// </summary>
        public static async Task<ContractData> CollectAsync(DoorDbContext ctx, int userId, int feeId, DateTime? firstLessonDate, DateTime providedTime, int? slotMode = null)
        {
            var data = new ContractData();
            var v = data.Values;

            var user = await ctx.TblUsers.FirstOrDefaultAsync(u => u.Id == userId && !u.IsDelete)
                       ?? throw new InvalidOperationException("查無學生");
            var fee = await ctx.TblStudentPermissionFee
                          .Include(f => f.StudentPermission).ThenInclude(p => p!.Course).ThenInclude(c => c!.CourseFee)
                          .Include(f => f.Payment)
                          .Include(f => f.StudentPermission).ThenInclude(p => p!.Teacher)
                          .FirstOrDefaultAsync(f => f.Id == feeId && !f.IsDelete)
                      ?? throw new InvalidOperationException("查無繳費期別");
            var permission = fee.StudentPermission ?? throw new InvalidOperationException("繳費期別沒有對應的課程");
            if (permission.UserId != userId) throw new InvalidOperationException("繳費期別不屬於這位學生");

            var courseFee = permission.Course?.CourseFee;

            // 同學生 + 同課程 + 同老師的權限視為同一課程（與繳費紀錄相同的分組方式）
            var groupIds = await ctx.TblStudentPermission
                .Where(p => !p.IsDelete && p.UserId == userId && p.CourseId == permission.CourseId && p.TeacherId == permission.TeacherId)
                .Select(p => p.Id).ToListAsync();
            if (!groupIds.Contains(permission.Id)) groupIds.Add(permission.Id);

            var serialNo = await ctx.TblStudentPermissionFee
                .CountAsync(f => !f.IsDelete && groupIds.Contains(f.StudentPermissionId) && f.Id <= fee.Id);

            // ── 學生與簽署人 ──
            data.IsMinor = IsMinor(user.Birthday, providedTime);
            data.SignerEmail = data.IsMinor ? user.GuardianEmail : user.Email;

            v["StudentName"] = user.DisplayName;
            v["Username"] = user.Username;
            v["Birthday"] = OrNone(user.Birthday, "");
            v["Gender"] = OrNone(user.Gender, "未填");
            v["Phone"] = user.Phone;
            v["Address"] = user.Address;
            v["CopyEmail"] = data.SignerEmail;
            v["ContactPerson"] = OrNone(user.ContactPerson);
            v["ContactRelationship"] = OrNone(user.RelationshipTitle);
            v["ContactPhone"] = OrNone(user.ContactPhone);
            if (data.IsMinor)
            {
                v["GuardianName"] = user.GuardianName;
                v["GuardianRelationship"] = user.GuardianRelationship;
                v["GuardianPhone"] = user.GuardianPhone;
                v["GuardianAddress"] = OrNone(user.GuardianAddress, "同學生");
                v["GuardianEmail"] = user.GuardianEmail;
            }
            else
            {
                foreach (var k in new[] { "GuardianName", "GuardianRelationship", "GuardianPhone", "GuardianAddress", "GuardianEmail" })
                    v[k] = "不適用";
            }

            if (string.IsNullOrWhiteSpace(user.Birthday)) data.Missing.Add("學生出生年月日");
            if (string.IsNullOrWhiteSpace(user.Phone)) data.Missing.Add("學生聯絡電話");
            if (string.IsNullOrWhiteSpace(user.Address)) data.Missing.Add("學生通訊地址");
            if (data.IsMinor)
            {
                if (string.IsNullOrWhiteSpace(user.GuardianName)) data.Missing.Add("法定代理人姓名");
                if (string.IsNullOrWhiteSpace(user.GuardianRelationship)) data.Missing.Add("法定代理人與學生關係");
                if (string.IsNullOrWhiteSpace(user.GuardianPhone)) data.Missing.Add("法定代理人電話");
                if (string.IsNullOrWhiteSpace(user.GuardianEmail)) data.Missing.Add("法定代理人 Email（簽署驗證碼寄送對象）");
            }
            else if (string.IsNullOrWhiteSpace(user.Email))
            {
                data.Missing.Add("學生 Email（簽署驗證碼寄送對象）");
            }

            // ── 課程方案 ──
            var planType = courseFee?.PlanType ?? 0;
            var minutes = courseFee?.MinutesPerLesson ?? 0;
            var lessons = (int)Math.Round(fee.Hours);
            if (planType == 0) data.Missing.Add("課程方案類型（課程費用設定）");
            if (minutes <= 0) data.Missing.Add("每堂分鐘數（課程費用設定）");
            if (courseFee?.SingleLessonPrice is null or <= 0) data.Missing.Add("單堂價（課程費用設定）");
            if (lessons <= 0) data.Missing.Add("本期堂數");
            if (fee.TotalAmount <= 0) data.Missing.Add("本期金額");

            // 預定授課日期：同課程的有效課表中，自首堂日起的前 N 堂
            var start = (firstLessonDate ?? providedTime).Date;
            var schedules = (await ctx.TblSchedule
                    .Include(s => s.Classroom)
                    .Where(s => !s.IsDelete && s.IsEnable && groupIds.Contains(s.StudentPermissionId))
                    .ToListAsync())
                .Select(s => new { s, Date = DateTime.ParseExact(s.ScheduleDate, "yyyy/MM/dd", CultureInfo.InvariantCulture) })
                .Where(x => x.Date >= start)
                .OrderBy(x => x.Date).ThenBy(x => x.s.StartTime)
                .Take(Math.Max(lessons, 1))
                .ToList();

            var first = schedules.FirstOrDefault();
            if (first is null) data.Missing.Add("首堂日之後的課表（請先排課）");
            data.FirstLessonDate = first?.Date;
            // 上課時間以每堂分鐘數計算結束時間（課表時段可能含換場時間，例如 09:00–10:00 實際授課 50 分鐘）
            foreach (var x in schedules) data.PlannedDates.Add($"{x.Date:yyyy/MM/dd}（{Weekday(x.Date)}）{LessonTime(x.s.StartTime, x.s.EndTime, minutes)}");

            data.SlotMode = slotMode is SlotFixed or SlotFlexible ? slotMode.Value : DefaultSlotMode(planType);
            var isFlexible = data.SlotMode == SlotFlexible;

            DateTime? deadline = fee.CourseDeadline?.Date;
            if (deadline is null && first is not null)
                deadline = planType switch { 1 => first.Date.AddDays(28), 2 => first.Date.AddDays(59), _ => null };

            var category = OrNone(courseFee?.Category, "個別班");
            var isIndividual = category.Contains("個別");
            var mode = first?.s.CourseMode == 2 ? "遠距（另經同意）" : "實體";

            v["SerialNo"] = serialNo.ToString();
            v["Category"] = category;
            v["CourseName"] = permission.Course?.Name ?? "";
            // 教師帶入系統上的老師顯示名稱（例如「Car」「小朝」）
            var teacherName = permission.Teacher is { IsDelete: false } t ? t.DisplayName : null;
            if (string.IsNullOrWhiteSpace(teacherName)) data.Missing.Add("授課教師（學生權限未指定老師）");
            v["TeacherName"] = teacherName ?? "";
            v["Format"] = $"{(isIndividual ? "個別" : "團體")}；{mode}";
            // 教室以編號呈現（教室資料的 Id），不揭露系統上的教室名稱
            v["Classroom"] = first?.s.Classroom is { } room ? $"{room.Id}號教室" : "依已確認課表";
            v["MaxStudents"] = courseFee?.MaxStudents is > 0 ? $"{courseFee.MaxStudents}人" : (isIndividual ? "個別課1人" : "依課程公告");
            v["PlanName"] = PlanName(planType);
            v["Minutes"] = minutes.ToString();
            v["Lessons"] = lessons.ToString();
            v["TotalMinutes"] = (lessons * minutes).ToString();
            v["FirstLessonDate"] = first is null ? "" : $"{first.Date:yyyy/MM/dd}";
            v["Deadline"] = deadline is null ? (planType == 3 ? "單堂課程不另設使用截止日" : "") : $"{deadline:yyyy/MM/dd} 23:59";
            v["StudyPeriod"] = first is null ? "" : $"{first.Date:yyyy/MM/dd} 至 {(deadline is null ? "依約預約完成" : $"{deadline:yyyy/MM/dd}")}";
            v["FixedSlot"] = isFlexible
                ? "彈性約課，依第七條約課"
                : (first is null ? "" : $"固定時段，每週{Weekday(first.Date)} {LessonTime(first.s.StartTime, first.s.EndTime, minutes)}");
            v["PlannedDates"] = isFlexible ? "依第七條約課" : string.Join("、", data.PlannedDates);
            v["FeeScope"] = $"第{serialNo}期{lessons}堂，新臺幣{fee.TotalAmount:N0}元";

            // ── 附件一 C 費用 ──
            v["Tuition"] = fee.TotalAmount.ToString("N0");
            v["MaterialFee"] = "0（無）";
            v["Total"] = fee.TotalAmount.ToString("N0");
            v["SinglePrice"] = courseFee?.SingleLessonPrice?.ToString("N0") ?? "";
            v["PayMethod"] = "現金或匯款，依樂光收據記載";
            v["PayDeadline"] = first is null ? "首堂上課日前" : $"{first.Date:yyyy/MM/dd} 首堂上課前";
            var payment = fee.Payment is { IsDelete: false } ? fee.Payment : null;
            v["PaidDate"] = payment?.PayDate ?? "付款後按實際登錄";
            v["ReceiptNumber"] = OrNone(payment?.ReceiptNumber, "付款後按實際登錄");

            // ── 審閱紀錄與附件二 ──
            v["Version"] = Version;
            v["ProvidedRecord"] = $"{Tw(providedTime)}（臺灣時間），版本 {Version}，以學生帳號「契約文件」頁面提供並 Email 通知";
            v["ReviewPeriod"] = $"{Tw(providedTime)} 至 {Tw(providedTime.AddDays(ReviewDays))}";
            v["RegionAdmin"] = "臺灣（樂光自有系統主機）";
            v["RegionEmail"] = "美國（Google Gmail 郵件服務）";
            v["RegionStorage"] = "臺灣（樂光自有系統主機）";

            return data;
        }

        /// <summary>以附件一資料填入範本（送出審閱時呼叫，結果即固定的審閱版本）。</summary>
        public static string RenderReview(ContractData data) =>
            Regex.Replace(template.Value, @"\{\{(\w+)\}\}", m =>
                WebUtility.HtmlEncode(data.Values.TryGetValue(m.Groups[1].Value, out var s) ? s : ""));

        /// <summary>寫入簽署 / 確認紀錄欄位（data-rec）。</summary>
        public static string ApplyRecords(string html, IReadOnlyDictionary<string, string> records) =>
            Regex.Replace(html, @"<span class=""rec"" data-rec=""(\w+)"">.*?</span>", m =>
                records.TryGetValue(m.Groups[1].Value, out var s)
                    ? $"<span class=\"rec\" data-rec=\"{m.Groups[1].Value}\">{WebUtility.HtmlEncode(s)}</span>"
                    : m.Value);

        /// <summary>簽署完成時的紀錄。</summary>
        public static Dictionary<string, string> SignRecords(TblContract c)
        {
            var role = SignerRoleName(c.SignerRole);
            var masked = MaskEmail(c.SignerEmail);
            var signed = c.SignedTime is null ? "" : $"{Tw(c.SignedTime.Value)}（臺灣時間）";
            var checks = (c.Checks ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            var isGuardian = c.SignerRole == SignerGuardian;

            var r = new Dictionary<string, string>
            {
                ["SignerSummary"] = $"{c.SignerName}／{role}",
                ["SignedTime"] = signed,
                ["SignerRole"] = role,
                ["VerifyMethod"] = "登入帳號＋Email 驗證碼",
                ["SignerName"] = c.SignerName ?? "",
                ["SignerRole2"] = role,
                ["SignedTime2"] = signed,
                ["VerifyResult"] = $"驗證成功（{masked}，{signed}）",
                ["EarlyStart"] = string.IsNullOrWhiteSpace(c.EarlyStartNote) ? "無" : $"{Tw(c.EarlyStartTime ?? c.ProvidedTime)} {c.EarlyStartNote}（{c.EarlyStartBy}記錄；不表示審閱已滿或權利拋棄）",
                ["ReviewHash"] = c.ReviewHash,
                ["SignedDevice"] = $"{c.SignedIp}／{c.SignedUserAgent}",
                ["GuardianSignName"] = isGuardian ? c.SignerName ?? "" : "不適用",
                ["GuardianSignRelation"] = isGuardian ? c.User?.GuardianRelationship ?? "" : "不適用",
                ["GuardianVerify"] = isGuardian ? $"Email 驗證碼（{masked}）" : "不適用",
                ["GuardianConfirm"] = isGuardian ? $"{c.SignerName}、{c.User?.GuardianRelationship}、Email 驗證碼、{signed}" : "不適用",
                ["PaperSigner"] = $"（電子簽署）{c.SignerName}",
            };
            foreach (var k in RequiredChecks.Append(GuardianCheck))
                r[k] = checks.Contains(k) ? "☑" : "☐";
            return r;
        }

        /// <summary>樂光確認成立時的紀錄。</summary>
        public static Dictionary<string, string> ConfirmRecords(TblContract c)
        {
            var confirmed = c.ConfirmedTime is null ? "" : $"{Tw(c.ConfirmedTime.Value)}（臺灣時間）";
            return new Dictionary<string, string>
            {
                ["ConfirmedTime"] = confirmed,
                ["ConfirmedRecord"] = $"{confirmed}，{c.ConfirmedBy}",
                ["CopyRecord"] = c.CopySentTime is null ? $"{MaskEmail(c.SignerEmail)}，寄送中" : $"{MaskEmail(c.SignerEmail)}，{Tw(c.CopySentTime.Value)} 已寄送",
                ["PaperSeal"] = $"（電子確認）私立樂光音樂短期補習班，經辦：{c.ConfirmedBy}",
                ["PaperDate"] = c.ConfirmedTime is null ? "" : c.ConfirmedTime.Value.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture),
            };
        }

        /// <summary>目前可提供下載的文件：成立後含確認紀錄；簽署後含簽署紀錄；否則為審閱版本。</summary>
        public static string CurrentDocument(TblContract c)
        {
            if (c.SignedHtml is null) return c.ReviewHtml;
            return c.Status == StatusEstablished ? ApplyRecords(c.SignedHtml, ConfirmRecords(c)) : c.SignedHtml;
        }
    }
}
