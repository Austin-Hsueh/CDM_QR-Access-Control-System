using DoorDB;
using DoorDB.Enums;
using DoorWebApp.Extensions;
using DoorWebApp.Models;
using DoorWebApp.Models.DTO;
using DoorWebDB.Migrations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace DoorWebApp.Controllers
{
    [Route("api/")]
    [ApiController]
    public class ScheduleController : ControllerBase
    {
        private readonly DoorDbContext ctx;
        private readonly ILogger<ScheduleController> log;
        private readonly AuditLogWritter auditLog;
        
        public ScheduleController(ILogger<ScheduleController> log, DoorDbContext ctx, AuditLogWritter auditLog)
        {
            this.ctx = ctx;
            this.log = log;
            this.auditLog = auditLog;
        }

        /// <summary>
        /// 取得課表清單
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("v1/Schedules")]
        public async Task<IActionResult> GetSchedules(ReqScheduleQueryDTO queryDTO)
        {
            APIResponse<PagingDTO<ResScheduleDTO>> res = new APIResponse<PagingDTO<ResScheduleDTO>>();

            try
            {
                // 1. 建立查詢
                var query = ctx.TblSchedule
                    .Include(x => x.Classroom)
                    .Include(x => x.StudentPermission)
                        .ThenInclude(x => x.Course)
                    .Include(x => x.StudentPermission)
                        .ThenInclude(x => x.User)
                    .Include(x => x.StudentPermission)
                        .ThenInclude(x => x.Teacher)
                    .Where(x => x.IsDelete == false && x.StudentPermission.IsDelete == false)
                    // 過濾條件：租借教室保留，上課類型必須有老師
                    .Where(x => x.StudentPermission.Type == 2 ||
                               (x.StudentPermission.Type == 1 && x.StudentPermission.Teacher != null && x.StudentPermission.Teacher.DisplayName != null && x.StudentPermission.Teacher.DisplayName.Trim() != ""));

                // 教室篩選
                if (queryDTO.ClassroomId.HasValue && queryDTO.ClassroomId > 0)
                {
                    query = query.Where(x => x.ClassroomId == queryDTO.ClassroomId);
                }

                // 課程模式篩選
                if (queryDTO.CourseMode > 0)
                {
                    query = query.Where(x => x.CourseMode == queryDTO.CourseMode);
                }

                // 課程狀態篩選
                if (queryDTO.Status > 0)
                {
                    query = query.Where(x => x.Status == queryDTO.Status);
                }

                // 日期篩選
                if (!string.IsNullOrEmpty(queryDTO.DateFrom))
                {
                    query = query.Where(x => string.Compare(x.ScheduleDate, queryDTO.DateFrom.Replace("-", "/")) >= 0);
                }
                if (!string.IsNullOrEmpty(queryDTO.DateTo))
                {
                    query = query.Where(x => string.Compare(x.ScheduleDate, queryDTO.DateTo.Replace("-", "/")) <= 0);
                }

                // 關鍵字搜尋 (課程名稱或教室名稱)
                if (!string.IsNullOrEmpty(queryDTO.SearchText))
                {
                    var keyword = queryDTO.SearchText;
                    query = query.Where(x =>
                        (x.StudentPermission.Course != null && x.StudentPermission.Course.Name.Contains(keyword)) ||
                        (x.Classroom != null && x.Classroom.Name.Contains(keyword))
                    );
                }

                // 排除「該日最新出席狀態為請假(AttendanceType=2)」的課程
                // 取同學生權限+同日期、未刪除的出席紀錄中 Id 最大(最新)的一筆，其 AttendanceType==2 才排除
                // 重新簽到/曠課後會新增較新的紀錄，最新狀態不再是請假即會恢復顯示
                // 注意：課表 ScheduleDate 為 yyyy/MM/dd，出席 AttendanceDate 為 yyyy-MM-dd，需正規化日期格式
                query = query.Where(x => ctx.TblAttendance
                    .Where(a => a.IsDelete == false
                        && a.StudentPermissionId == x.StudentPermissionId
                        && a.AttendanceDate.Replace("-", "/") == x.ScheduleDate)
                    .OrderByDescending(a => a.Id)
                    .Select(a => (int?)a.AttendanceType)
                    .FirstOrDefault() != 2);

                // 排序
                query = query.OrderBy(x => x.ScheduleDate).ThenBy(x => x.StartTime);

                // 2. 分頁處理
                int totalRecords = await query.CountAsync();
                int onePage = queryDTO.SearchPage;
                int allPages = (int)Math.Ceiling((double)totalRecords / onePage);

                if (totalRecords == 0)
                {
                    res.result = APIResultCode.success;
                    res.msg = "success 但是無資料";
                    res.content = new PagingDTO<ResScheduleDTO>()
                    {
                        pageItems = new List<ResScheduleDTO>()
                    };
                    return Ok(res);
                }

                if (allPages < queryDTO.Page)
                {
                    queryDTO.Page = allPages;
                }

                var schedules = await query
                    .Skip(onePage * (queryDTO.Page - 1))
                    .Take(onePage)
                    .ToListAsync();

                // 3. 轉換為 DTO
                var scheduleList = schedules.Select(x => new ResScheduleDTO()
                {
                    ScheduleId = x.Id,
                    StudentPermissionId = x.StudentPermissionId,
                    ClassroomId = x.ClassroomId,
                    ClassroomName = x.Classroom.Name,
                    ScheduleDate = x.ScheduleDate,
                    StartTime = x.StartTime,
                    EndTime = x.EndTime,
                    CourseMode = x.CourseMode,
                    CourseModeName = GetCourseModeName(x.CourseMode),
                    ScheduleMode = x.ScheduleMode,
                    ScheduleModeName = GetScheduleModeName(x.ScheduleMode),
                    QRCodeContent = x.QRCodeContent,
                    Status = x.Status,
                    StatusName = GetStatusName(x.Status),
                    Remark = x.Remark,
                    StudentId = x.StudentPermission.UserId,
                    StudentName = x.StudentPermission?.User?.DisplayName,
                    CourseName = x.StudentPermission?.Course?.Name,
                    TeacherName = x.StudentPermission?.Teacher?.DisplayName,
                    Type = (int)(x.StudentPermission?.Type)
                }).ToList();

                // 4. 回傳結果
                res.result = APIResultCode.success;
                res.msg = "success";
                res.content = new PagingDTO<ResScheduleDTO>()
                {
                    totalItems = totalRecords,
                    totalPages = allPages,
                    pageSize = onePage,
                    pageItems = scheduleList
                };

                log.LogInformation($"[{Request.Path}] Schedule list query success! Total:{totalRecords}");

                return Ok(res);
            }
            catch (Exception err)
            {
                log.LogError(err, $"[{Request.Path}] Error : {err}");
                res.result = APIResultCode.unknow_error;
                res.msg = err.Message;
                return Ok(res);
            }
        }

        /// <summary>
        /// 取得當前學生課表
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("v1/MySchedules")]
        public async Task<IActionResult> GetMySchedules(ReqScheduleQueryDTO queryDTO)
        {
            APIResponse<PagingDTO<ResScheduleDTO>> res = new APIResponse<PagingDTO<ResScheduleDTO>>();

            try
            {
                // 取得當前登入使用者ID
                int currentUserId = User.Claims.Where(x => x.Type == "Id").Select(x => int.Parse(x.Value)).FirstOrDefault();
                string currentUsername = User.Identity?.Name ?? "N/A";

                log.LogInformation($"[{Request.Path}] Get my schedules. UserId:{currentUserId}, Username:{currentUsername}");

                if (currentUserId <= 0)
                {
                    res.result = APIResultCode.parameter_error;
                    res.msg = "無法取得使用者資訊";
                    return Ok(res);
                }

                // 1. 建立查詢 - 只查詢當前使用者的課表
                var query = ctx.TblSchedule
                    .Include(x => x.Classroom)
                    .Include(x => x.StudentPermission)
                    .ThenInclude(x => x.Course)
                    .Include(x => x.StudentPermission)
                    .ThenInclude(x => x.User)
                    .Where(x => x.IsDelete == false && x.StudentPermission.IsDelete == false)
                    .Where(x => x.StudentPermission.User.Id == currentUserId); // 只查詢當前使用者的課表

                // 教室篩選
                if (queryDTO.ClassroomId.HasValue && queryDTO.ClassroomId > 0)
                {
                    query = query.Where(x => x.ClassroomId == queryDTO.ClassroomId);
                }

                // 課程模式篩選
                if (queryDTO.CourseMode > 0)
                {
                    query = query.Where(x => x.CourseMode == queryDTO.CourseMode);
                }

                // 課程狀態篩選
                if (queryDTO.Status > 0)
                {
                    query = query.Where(x => x.Status == queryDTO.Status);
                }

                // 日期篩選
                if (!string.IsNullOrEmpty(queryDTO.DateFrom))
                {
                    query = query.Where(x => string.Compare(x.ScheduleDate, queryDTO.DateFrom.Replace("-", "/")) >= 0);
                }
                if (!string.IsNullOrEmpty(queryDTO.DateTo))
                {
                    query = query.Where(x => string.Compare(x.ScheduleDate, queryDTO.DateTo.Replace("-", "/")) <= 0);
                }

                // 關鍵字搜尋 (課程名稱或教室名稱)
                if (!string.IsNullOrEmpty(queryDTO.SearchText))
                {
                    query = query.Where(x => x.StudentPermission.Course.Name.Contains(queryDTO.SearchText) ||
                                           x.Classroom.Name.Contains(queryDTO.SearchText));
                }

                // 排序 - 依日期和時間排序
                query = query.OrderBy(x => x.ScheduleDate).ThenBy(x => x.StartTime);

                // 2. 分頁處理
                int totalRecords = await query.CountAsync();
                int onePage = queryDTO.SearchPage;
                int allPages = (int)Math.Ceiling((double)totalRecords / onePage);

                if (totalRecords == 0)
                {
                    res.result = APIResultCode.success;
                    res.msg = "success 但是無資料";
                    res.content = new PagingDTO<ResScheduleDTO>()
                    {
                        pageItems = new List<ResScheduleDTO>()
                    };
                    return Ok(res);
                }

                if (allPages < queryDTO.Page)
                {
                    queryDTO.Page = allPages;
                }

                var schedules = await query
                    .Skip(onePage * (queryDTO.Page - 1))
                    .Take(onePage)
                    .ToListAsync();

                // 3. 轉換為 DTO
                var scheduleList = schedules.Select(x => new ResScheduleDTO()
                {
                    ScheduleId = x.Id,
                    StudentPermissionId = x.StudentPermissionId,
                    ClassroomId = x.ClassroomId,
                    ClassroomName = x.Classroom.Name,
                    ScheduleDate = x.ScheduleDate,
                    StartTime = x.StartTime,
                    EndTime = x.EndTime,
                    CourseMode = x.CourseMode,
                    CourseModeName = GetCourseModeName(x.CourseMode),
                    ScheduleMode = x.ScheduleMode,
                    ScheduleModeName = GetScheduleModeName(x.ScheduleMode),
                    QRCodeContent = x.QRCodeContent,
                    Status = x.Status,
                    StatusName = GetStatusName(x.Status),
                    Remark = x.Remark,
                    // 新增學生相關資訊
                    StudentName = x.StudentPermission.User.DisplayName,
                    CourseName = x.StudentPermission.Course?.Name ?? "未指定課程",
                    Type = x.StudentPermission?.Type ?? 1
                }).ToList();

                // 4. 回傳結果
                res.result = APIResultCode.success;
                res.msg = "success";
                res.content = new PagingDTO<ResScheduleDTO>()
                {
                    totalItems = totalRecords,
                    totalPages = allPages,
                    pageSize = onePage,
                    pageItems = scheduleList
                };

                log.LogInformation($"[{Request.Path}] My schedule list query success! UserId:{currentUserId}, Total:{totalRecords}");

                return Ok(res);
            }
            catch (Exception err)
            {
                log.LogError(err, $"[{Request.Path}] Error : {err}");
                res.result = APIResultCode.unknow_error;
                res.msg = err.Message;
                return Ok(res);
            }
        }

        /// <summary>
        /// 取得當前學生今日課表
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpGet("v1/MyTodaySchedules")]
        public async Task<IActionResult> GetMyTodaySchedules()
        {
            APIResponse<List<ResScheduleDTO>> res = new APIResponse<List<ResScheduleDTO>>();

            try
            {
                // 取得當前登入使用者ID
                int currentUserId = User.Claims.Where(x => x.Type == "Id").Select(x => int.Parse(x.Value)).FirstOrDefault();
                string currentUsername = User.Identity?.Name ?? "N/A";

                log.LogInformation($"[{Request.Path}] Get my today schedules. UserId:{currentUserId}, Username:{currentUsername}");

                if (currentUserId <= 0)
                {
                    res.result = APIResultCode.parameter_error;
                    res.msg = "無法取得使用者資訊";
                    return Ok(res);
                }

                // 取得今日日期
                string today = DateTime.Now.ToString("yyyy/MM/dd");

                // 1. 查詢今日課表
                var schedules = await ctx.TblSchedule
                    .Include(x => x.Classroom)
                    .Include(x => x.StudentPermission)
                    .ThenInclude(x => x.Course)
                    .Include(x => x.StudentPermission)
                    .ThenInclude(x => x.User)
                    .Where(x => x.IsDelete == false && x.StudentPermission.IsDelete == false)
                    .Where(x => x.StudentPermission.User.Id == currentUserId)
                    .Where(x => x.ScheduleDate == today)
                    .Where(x => x.Status == (int)ScheduleStatusType.Normal) // 只顯示正常狀態的課程
                    .OrderBy(x => x.StartTime)
                    .ToListAsync();

                // 2. 轉換為 DTO
                var scheduleList = schedules.Select(x => new ResScheduleDTO()
                {
                    ScheduleId = x.Id,
                    StudentPermissionId = x.StudentPermissionId,
                    ClassroomId = x.ClassroomId,
                    ClassroomName = x.Classroom.Name,
                    ScheduleDate = x.ScheduleDate,
                    StartTime = x.StartTime,
                    EndTime = x.EndTime,
                    CourseMode = x.CourseMode,
                    CourseModeName = GetCourseModeName(x.CourseMode),
                    ScheduleMode = x.ScheduleMode,
                    ScheduleModeName = GetScheduleModeName(x.ScheduleMode),
                    QRCodeContent = x.QRCodeContent,
                    Status = x.Status,
                    StatusName = GetStatusName(x.Status),
                    Remark = x.Remark,
                    StudentName = x.StudentPermission.User.DisplayName,
                    CourseName = x.StudentPermission.Course?.Name ?? "未指定課程",
                    Type = x.StudentPermission?.Type ?? 1
                }).ToList();

                // 3. 回傳結果
                res.result = APIResultCode.success;
                res.msg = scheduleList.Any() ? "success" : "今日無課程安排";
                res.content = scheduleList;

                log.LogInformation($"[{Request.Path}] My today schedule query success! UserId:{currentUserId}, Count:{scheduleList.Count}");

                return Ok(res);
            }
            catch (Exception err)
            {
                log.LogError(err, $"[{Request.Path}] Error : {err}");
                res.result = APIResultCode.unknow_error;
                res.msg = err.Message;
                return Ok(res);
            }
        }

        /// <summary>
        /// 取得單一課表詳細資訊
        /// </summary>
        /// <param name="scheduleId">課表ID</param>
        /// <returns></returns>
        [HttpGet("v1/Schedule/{scheduleId}")]
        public async Task<IActionResult> GetScheduleById(int scheduleId)
        {
            APIResponse<ResScheduleDTO> res = new APIResponse<ResScheduleDTO>();

            try
            {
                var schedule = await ctx.TblSchedule
                    .Include(x => x.Classroom)
                    .Include(x => x.StudentPermission)
                    .ThenInclude(x => x.Course)
                    .Include(x => x.StudentPermission)
                    .ThenInclude(x => x.User)
                    .Where(x => x.IsDelete == false && x.Id == scheduleId)
                    .FirstOrDefaultAsync();

                if (schedule == null)
                {
                    res.result = APIResultCode.data_not_found;
                    res.msg = "查無此課表";
                    return Ok(res);
                }

                var scheduleDTO = new ResScheduleDTO()
                {
                    ScheduleId = schedule.Id,
                    StudentPermissionId = schedule.StudentPermissionId,
                    ClassroomId = schedule.ClassroomId,
                    ClassroomName = schedule.Classroom.Name,
                    ScheduleDate = schedule.ScheduleDate,
                    StartTime = schedule.StartTime,
                    EndTime = schedule.EndTime,
                    CourseMode = schedule.CourseMode,
                    CourseModeName = GetCourseModeName(schedule.CourseMode),
                    ScheduleMode = schedule.ScheduleMode,
                    ScheduleModeName = GetScheduleModeName(schedule.ScheduleMode),
                    QRCodeContent = schedule.QRCodeContent,
                    Status = schedule.Status,
                    StatusName = GetStatusName(schedule.Status),
                    Remark = schedule.Remark,
                    Type = schedule.StudentPermission?.Type ?? 1
                };

                res.result = APIResultCode.success;
                res.msg = "success";
                res.content = scheduleDTO;

                log.LogInformation($"[{Request.Path}] Schedule query success! ID:{scheduleId}");

                return Ok(res);
            }
            catch (Exception err)
            {
                log.LogError(err, $"[{Request.Path}] Error : {err}");
                res.result = APIResultCode.unknow_error;
                res.msg = err.Message;
                return Ok(res);
            }
        }

        /// <summary>
        /// 新增課表
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPost("v1/Schedule")]
        public async Task<IActionResult> AddSchedule(ReqNewScheduleDTO scheduleDTO)
        {
            APIResponse res = new APIResponse();
            
            try
            {
                int operatorId = User.Claims.Where(x => x.Type == "Id").Select(x => int.Parse(x.Value)).FirstOrDefault();
                string operatorUsername = User.Identity?.Name ?? "N/A";

                log.LogInformation($"[{Request.Path}] AddSchedule Request : OperatorId:{operatorId}");

                // 1. 檢查輸入參數
                if (scheduleDTO.StudentPermissionId <= 0)
                {
                    res.result = APIResultCode.parameter_error;
                    res.msg = "學生權限Id為必填";
                    return Ok(res);
                }

                if (scheduleDTO.ClassroomId <= 0)
                {
                    res.result = APIResultCode.parameter_error;
                    res.msg = "教室Id為必填";
                    return Ok(res);
                }

                // 檢查學生權限是否存在
                var studentPermission = await ctx.TblStudentPermission
                    .Include(x => x.User)
                    .Where(x => x.Id == scheduleDTO.StudentPermissionId && x.IsDelete == false)
                    .FirstOrDefaultAsync();

                if (studentPermission == null)
                {
                    res.result = APIResultCode.data_not_found;
                    res.msg = "查無學生權限資料";
                    return Ok(res);
                }

                // 檢查教室是否存在
                var classroom = await ctx.TblClassroom
                    .Where(x => x.Id == scheduleDTO.ClassroomId && x.IsDelete == false)
                    .FirstOrDefaultAsync();

                if (classroom == null)
                {
                    res.result = APIResultCode.classroom_not_found;
                    res.msg = "查無教室資料";
                    return Ok(res);
                }

                // 2. 產生課表
                var schedules = GenerateSchedules(scheduleDTO);

                foreach (var schedule in schedules)
                    ctx.TblSchedule.Add(schedule);

                int effectRow = await ctx.SaveChangesAsync();
                log.LogInformation($"[{Request.Path}] Create Schedule : Count={schedules.Count}, EffectRow:{effectRow}");

                // 3. 回傳結果
                res.result = APIResultCode.success;
                res.msg = "success";

                auditLog.WriteAuditLog(AuditActType.Create, $"建立課表 : 共{schedules.Count}筆課表", operatorUsername);

                return Ok(res);
            }
            catch (Exception err)
            {
                log.LogError(err, $"[{Request.Path}] Error : {err}");
                res.result = APIResultCode.unknow_error;
                res.msg = err.Message;
                return Ok(res);
            }
        }

        /// <summary>
        /// 更新課表
        /// UpdateMode: 1=單次修改, 2=某日後全部修改, 3=全部修改
        /// </summary>
        /// <returns></returns>
        [Authorize]
        [HttpPatch("v1/Schedule")]
        public async Task<IActionResult> UpdateSchedule(ReqUpdateScheduleDTO scheduleDTO)
        {
            APIResponse<object> res = new();

            try
            {
                int operatorId = User.Claims.Where(x => x.Type == "Id").Select(x => int.Parse(x.Value)).FirstOrDefault();
                string operatorUsername = User.Identity?.Name ?? "N/A";

                log.LogInformation($"[{Request.Path}] Update schedule. OperatorId:{operatorId}, ScheduleId:{scheduleDTO.ScheduleId}, UpdateMode:{scheduleDTO.UpdateMode}");

                // 1. 資料檢核
                var scheduleEntity = await ctx.TblSchedule
                    .Include(x => x.StudentPermission)
                    .Where(x => x.Id == scheduleDTO.ScheduleId && x.IsDelete == false)
                    .FirstOrDefaultAsync();

                if (scheduleEntity == null)
                {
                    log.LogWarning($"[{Request.Path}] Schedule (Id:{scheduleDTO.ScheduleId}) not found");
                    res.result = APIResultCode.data_not_found;
                    res.msg = "查無課表資訊";
                    return Ok(res);
                }

                // 2. 根據 UpdateMode 決定要操作的課表範圍
                List<TblSchedule> schedulesToUpdate = new List<TblSchedule>();
                List<TblSchedule> teacherSchedulesToUpdate = new List<TblSchedule>();

                switch (scheduleDTO.UpdateMode)
                {
                    case 1: // 單次修改
                        schedulesToUpdate.Add(scheduleEntity);
                        log.LogInformation($"[{Request.Path}] Single schedule update mode");
                        break;

                    case 2: // 某日後全部修改
                        if (string.IsNullOrEmpty(scheduleDTO.FromDate))
                        {
                            res.result = APIResultCode.parameter_error;
                            res.msg = "某日後全部修改模式需要提供起始日期 (FromDate)";
                            return Ok(res);
                        }
                        
                        var fromDate = scheduleDTO.FromDate.Replace("-", "/");
                        schedulesToUpdate = await ctx.TblSchedule
                            .Where(x => x.StudentPermissionId == scheduleEntity.StudentPermissionId &&
                                       x.IsDelete == false && string.Compare(x.ScheduleDate, fromDate) >= 0)
                            .ToListAsync();

                        log.LogInformation($"[{Request.Path}] Update from date mode. FromDate:{fromDate}, Count:{schedulesToUpdate.Count}");
                        break;

                    case 3: // 全部修改
                        schedulesToUpdate = await ctx.TblSchedule
                            .Where(x => x.StudentPermissionId == scheduleEntity.StudentPermissionId &&
                                       x.IsDelete == false)
                            .ToListAsync();

                        log.LogInformation($"[{Request.Path}] Update all schedules mode. Count:{schedulesToUpdate.Count}");
                        break;

                    default:
                        res.result = APIResultCode.parameter_error;
                        res.msg = "UpdateMode 參數錯誤 (1=單次修改, 2=某日後全部修改, 3=全部修改)";
                        return Ok(res);
                }

                // 3. 處理刪除請求
                if (scheduleDTO.IsDelete)
                {
                    var modeText = scheduleDTO.UpdateMode switch
                    {
                        1 => "單次課表",
                        2 => "某日後全部課表",
                        3 => "全部課表",
                        _ => "課表"
                    };

                    // 檢查是否有出席記錄 (StudentPermissionId + ScheduleDate)
                    var attendanceConflicts = new List<dynamic>();
                    foreach (var schedule in schedulesToUpdate)
                    {
                        var attendances = await ctx.TblAttendance
                            .Where(x => x.StudentPermissionId == schedule.StudentPermissionId &&
                                       x.AttendanceDate == schedule.ScheduleDate.Replace("/", "-") &&
                                       x.IsDelete == false)
                            .ToListAsync();

                        if (attendances.Count > 0)
                        {
                            attendanceConflicts.Add(new
                            {
                                scheduleId = schedule.Id,
                                scheduleDate = schedule.ScheduleDate,
                                schedule.StartTime,
                                schedule.EndTime,
                                studentPermissionId = schedule.StudentPermissionId,
                                attendanceCount = attendances.Count,
                                attendanceTypes = string.Join(", ", attendances.Select(a => 
                                    a.AttendanceType switch { 0 => "缺席", 1 => "出席", 2 => "請假", _ => "未知" }))
                            });
                        }
                    }

                    // 若有出席記錄則停止刪除並返回錯誤
                    if (attendanceConflicts.Count > 0)
                    {
                        log.LogWarning($"[{Request.Path}] Cannot delete schedule. Found {attendanceConflicts.Count} schedule(s) with attendance records. Mode:{scheduleDTO.UpdateMode}");
                        
                        res.result = APIResultCode.item_is_being_used;
                        res.msg = $"無法刪除{modeText}，因為以下課表已有出席記錄";
                        res.content = attendanceConflicts;
                        return Ok(res);
                    }

                    // 刪除後這筆課程設定已無任何課表時，課程設定會被標記刪除；
                    // 若底下已有繳費，繳費會與課程脫鉤（學生簽到表看不到該期繳費），因此不允許刪除
                    var deletingScheduleIds = schedulesToUpdate.Select(x => x.Id).ToList();
                    bool permissionWillBeEmpty = !await ctx.TblSchedule
                        .Where(x => x.StudentPermissionId == scheduleEntity.StudentPermissionId && x.IsDelete == false)
                        .Where(x => !deletingScheduleIds.Contains(x.Id))
                        .AnyAsync();
                    if (permissionWillBeEmpty)
                    {
                        int feeCount = await ctx.TblStudentPermissionFee
                            .CountAsync(x => x.StudentPermissionId == scheduleEntity.StudentPermissionId && x.IsDelete == false);
                        if (feeCount > 0)
                        {
                            log.LogWarning($"[{Request.Path}] Cannot delete schedule. StudentPermission (Id:{scheduleEntity.StudentPermissionId}) has {feeCount} fee period(s). Mode:{scheduleDTO.UpdateMode}");

                            res.result = APIResultCode.item_is_being_used;
                            res.msg = $"無法刪除{modeText}：這是此課程最後的課表，且已綁定 {feeCount} 期繳費，刪除後繳費會與課程脫鉤。調課請改用「修改時間／日期」；確定要取消這門課，請先處理繳費紀錄。";
                            return Ok(res);
                        }
                    }

                    foreach (var schedule in schedulesToUpdate)
                    {
                        schedule.IsDelete = true;
                        schedule.ModifiedTime = DateTime.Now;
                    }

                    // 同步刪除對應的老師課表（同時段已沒有其他學生上課時才刪，避免影響團體課）
                    int teacherSchedulesDeleted = 0;
                    var deletingPermission = scheduleEntity.StudentPermission;
                    if (deletingPermission?.TeacherId > 0)
                    {
                        int teacherId = deletingPermission.TeacherId.Value;
                        var deletingIds = schedulesToUpdate.Select(x => x.Id).ToList();
                        foreach (var schedule in schedulesToUpdate)
                        {
                            var teacherSchedule = await GetTeacherSchedulesToUpdateAsync(
                                teacherId,
                                deletingPermission.CourseId,
                                deletingPermission.Type,
                                schedule,
                                1,
                                log);
                            if (teacherSchedule == null)
                                continue;

                            bool otherStudentInSlot = await ctx.TblSchedule
                                .Where(x => !deletingIds.Contains(x.Id) && x.IsDelete == false)
                                .Where(x => x.ScheduleDate == schedule.ScheduleDate && x.StartTime == schedule.StartTime)
                                .Where(x => x.StudentPermission.TeacherId == teacherId && x.StudentPermission.IsDelete == false)
                                .AnyAsync();
                            if (otherStudentInSlot)
                                continue;

                            teacherSchedule.IsDelete = true;
                            teacherSchedule.ModifiedTime = DateTime.Now;
                            teacherSchedulesDeleted++;
                        }
                    }

                    int effectRowDelete = await ctx.SaveChangesAsync();
                    log.LogInformation($"[{Request.Path}] Delete schedules success. Mode:{scheduleDTO.UpdateMode}, Count:{schedulesToUpdate.Count}, TeacherSchedules:{teacherSchedulesDeleted}, EffectRow:{effectRowDelete}");

                    // 更新門禁權限時間範圍
                    if (scheduleDTO.UpdateMode == 3)
                    {
                        await UpdateStudentPermissionTimeRangeAsync(scheduleEntity.StudentPermissionId, log);
                        log.LogInformation($"[{Request.Path}] Updated StudentPermission time range for StudentPermissionId: {scheduleEntity.StudentPermissionId}");
                    }

                    // 檢查是否需要刪除門禁權限
                    var remainingSchedules = await ctx.TblSchedule
                        .Where(x => x.StudentPermissionId == scheduleEntity.StudentPermissionId && x.IsDelete == false)
                        .AnyAsync();

                    if (!remainingSchedules)
                    {
                        var studentPermission = await ctx.TblStudentPermission
                           .Where(x => x.Id == scheduleEntity.StudentPermissionId)
                           .FirstOrDefaultAsync();
                        if (studentPermission != null)
                        {
                            studentPermission.IsDelete = true;
                            await ctx.SaveChangesAsync();
                            log.LogInformation($"Updated StudentPermission isDelete: id={scheduleEntity.StudentPermissionId}");

                            // 刪除老師的相關門禁權限
                            if (studentPermission.TeacherId > 0)
                            {
                                await DeleteTeacherPermissionAsync(studentPermission, operatorUsername);
                            }
                        }
                    }

                    auditLog.WriteAuditLog(AuditActType.Modify, $"刪除{modeText}. StudentPermissionId: {scheduleEntity.StudentPermissionId}, 共 {schedulesToUpdate.Count} 筆", operatorUsername);

                    res.result = APIResultCode.success;
                    res.msg = "success";
                    return Ok(res);
                }

                // 4. 驗證教室是否存在（如果有提供）
                if (scheduleDTO.ClassroomId > 0)
                {
                    var classroom = await ctx.TblClassroom
                        .Where(x => x.Id == scheduleDTO.ClassroomId && x.IsDelete == false && x.IsEnable == true)
                        .FirstOrDefaultAsync();

                    if (classroom == null)
                    {
                        log.LogWarning($"[{Request.Path}] Classroom (Id:{scheduleDTO.ClassroomId}) not found or disabled");
                        res.result = APIResultCode.unknow_error;
                        res.msg = "查無教室或教室已停用";
                        return Ok(res);
                    }
                }

                // 計算日期差距（UpdateMode 2 和 3）
                // 被拖曳課程從「原始日期(scheduleEntity.ScheduleDate)」移到「目標日期(ScheduleDate)」，
                // 其餘符合條件的課程依相同天數位移。FromDate 僅作為篩選起始邊界，不再作為位移目標。
                int dateDifference = 0;
                if ((scheduleDTO.UpdateMode == 2 || scheduleDTO.UpdateMode == 3) && !string.IsNullOrEmpty(scheduleDTO.ScheduleDate))
                {
                    // 原始課表日期（被拖曳課程的原日期）
                    DateTime originalScheduleDate = DateTime.ParseExact(scheduleEntity.ScheduleDate, "yyyy/MM/dd", null);
                    // 新的目標日期（被拖曳課程拖曳後的日期）
                    DateTime newTargetDate = DateTime.ParseExact(scheduleDTO.ScheduleDate.Replace("-", "/"), "yyyy/MM/dd", null);
                    // 計算日期差距
                    dateDifference = (newTargetDate - originalScheduleDate).Days;

                    log.LogInformation($"[{Request.Path}] Date difference calculated: {dateDifference} days. Original:{scheduleEntity.ScheduleDate}, Target:{scheduleDTO.ScheduleDate}");
                }

                // 5. 更新課表資訊
                foreach (var schedule in schedulesToUpdate)
                {

                    // 5.1 查找並同時更新對應的老師課表
                    if (scheduleEntity.StudentPermission?.TeacherId > 0)
                    {
                        // 為這個學生課表查找對應的老師課表
                        var teacherSchedule = await GetTeacherSchedulesToUpdateAsync(
                            scheduleEntity.StudentPermission.TeacherId.Value,
                            scheduleEntity.StudentPermission.CourseId,
                            scheduleEntity.StudentPermission.Type,
                            schedule,  // 只查找對應這個學生課表的老師課表
                            1,  // 使用 Mode 1（單次匹配時間）
                            log);

                        // 應用相同的更改到老師課表
                        if (teacherSchedule != null)
                        {
                            // 更新教室（如果有提供）
                            if (scheduleDTO.ClassroomId > 0)
                                teacherSchedule.ClassroomId = scheduleDTO.ClassroomId;

                            if (scheduleDTO.UpdateMode == 1)
                            {
                                if (!string.IsNullOrEmpty(scheduleDTO.ScheduleDate))
                                    teacherSchedule.ScheduleDate = scheduleDTO.ScheduleDate.Replace("-", "/");
                            }

                            // 更新日期
                            if (!string.IsNullOrEmpty(scheduleDTO.FromDate))
                            {
                                if (scheduleDTO.UpdateMode == 2 || scheduleDTO.UpdateMode == 3)
                                {
                                    DateTime currentScheduleDate = DateTime.ParseExact(teacherSchedule.ScheduleDate, "yyyy/MM/dd", null);
                                    DateTime newScheduleDate = currentScheduleDate.AddDays(dateDifference);
                                    teacherSchedule.ScheduleDate = newScheduleDate.ToString("yyyy/MM/dd");
                                }
                            }

                            // 更新時間
                            if (!string.IsNullOrEmpty(scheduleDTO.StartTime))
                                teacherSchedule.StartTime = scheduleDTO.StartTime;

                            if (!string.IsNullOrEmpty(scheduleDTO.EndTime))
                                teacherSchedule.EndTime = scheduleDTO.EndTime;

                            // 更新課程模式
                            if (scheduleDTO.CourseMode > 0)
                            {
                                teacherSchedule.CourseMode = scheduleDTO.CourseMode;
                                if (scheduleDTO.CourseMode == 1)
                                {
                                    teacherSchedule.QRCodeContent = GenerateQRCodeContent(teacherSchedule);
                                }
                                else
                                {
                                    teacherSchedule.QRCodeContent = null;
                                }
                            }
                            else
                            {
                                if (teacherSchedule.CourseMode == 1)
                                {
                                    teacherSchedule.QRCodeContent = GenerateQRCodeContent(teacherSchedule);
                                }
                            }

                            // 更新狀態
                            if (scheduleDTO.Status > 0)
                                teacherSchedule.Status = scheduleDTO.Status;

                            // 更新備註
                            if (!string.IsNullOrEmpty(scheduleDTO.Remark))
                                teacherSchedule.Remark = scheduleDTO.Remark;

                            teacherSchedule.ModifiedTime = DateTime.Now;
                            teacherSchedulesToUpdate.Add(teacherSchedule);

                            log.LogInformation($"[{Request.Path}] Found and updated teacher schedule for TeacherId: {scheduleEntity.StudentPermission.TeacherId}");
                        }
                    }

                    // 更新教室（如果有提供）
                    if (scheduleDTO.ClassroomId > 0)
                        schedule.ClassroomId = scheduleDTO.ClassroomId;

                    if (scheduleDTO.UpdateMode == 1)
                    {
                        if (!string.IsNullOrEmpty(scheduleDTO.ScheduleDate))
                            schedule.ScheduleDate = scheduleDTO.ScheduleDate.Replace("-", "/");
                    }

                    // 更新日期
                    if (!string.IsNullOrEmpty(scheduleDTO.FromDate))
                    {
                        if (scheduleDTO.UpdateMode == 2 || scheduleDTO.UpdateMode == 3)
                        {
                            // 批次修改：根據日期差距調整
                            DateTime currentScheduleDate = DateTime.ParseExact(schedule.ScheduleDate, "yyyy/MM/dd", null);
                            DateTime newScheduleDate = currentScheduleDate.AddDays(dateDifference);
                            schedule.ScheduleDate = newScheduleDate.ToString("yyyy/MM/dd");
                        }
                    }

                    // 更新時間
                    if (!string.IsNullOrEmpty(scheduleDTO.StartTime))
                        schedule.StartTime = scheduleDTO.StartTime;

                    if (!string.IsNullOrEmpty(scheduleDTO.EndTime))
                        schedule.EndTime = scheduleDTO.EndTime;

                    // 更新課程模式
                    if (scheduleDTO.CourseMode > 0)
                    {
                        schedule.CourseMode = scheduleDTO.CourseMode;

                        // 重新產生 QR Code
                        if (scheduleDTO.CourseMode == 1) // 現場課程
                        {
                            schedule.QRCodeContent = GenerateQRCodeContent(schedule);
                        }
                        else
                        {
                            schedule.QRCodeContent = null;
                        }
                    }
                    else
                    {
                        // 如果沒有提供 CourseMode，保持原有的 QR Code 邏輯
                        if (schedule.CourseMode == 1)
                        {
                            schedule.QRCodeContent = GenerateQRCodeContent(schedule);
                        }
                    }

                    // 更新狀態
                    if (scheduleDTO.Status > 0)
                        schedule.Status = scheduleDTO.Status;

                    // 更新備註
                    if (!string.IsNullOrEmpty(scheduleDTO.Remark))
                        schedule.Remark = scheduleDTO.Remark;

                    schedule.ModifiedTime = DateTime.Now;
                }

                // 6. 存檔
                int effectRow = await ctx.SaveChangesAsync();
                log.LogInformation($"[{Request.Path}] Update success. Mode:{scheduleDTO.UpdateMode}, StudentSchedules:{schedulesToUpdate.Count}, TeacherSchedules:{teacherSchedulesToUpdate.Count}, EffectRow:{effectRow}");

                // 6.1 新增 StudentPermission 處理 (UpdateMode 1 和 2)
                if (scheduleDTO.UpdateMode == 1 || scheduleDTO.UpdateMode == 2)
                {
                    try
                    {
                        await CreateStudentPermissionFromSchedules(schedulesToUpdate, teacherSchedulesToUpdate, operatorUsername);
                        log.LogInformation($"[{Request.Path}] Created StudentPermission for UpdateMode: {scheduleDTO.UpdateMode}");
                    }
                    catch (Exception ex)
                    {
                        log.LogError(ex, $"[{Request.Path}] Error creating StudentPermission for UpdateMode: {scheduleDTO.UpdateMode}");
                    }
                }

                // 7. 同步更新門禁權限時間範圍
                if (scheduleDTO.UpdateMode == 3)
                {
                    // 同步更新老師的門禁權限時間範圍
                    if (scheduleEntity.StudentPermission?.TeacherId > 0)
                    {
                        await UpdateTeacherPermissionTimeRangeAsync(scheduleEntity.StudentPermission, log);
                        log.LogInformation($"[{Request.Path}] Updated teacher permission time range for TeacherId: {scheduleEntity.StudentPermission.TeacherId}");
                    }

                    await UpdateStudentPermissionTimeRangeAsync(scheduleEntity.StudentPermissionId, log);
                    log.LogInformation($"[{Request.Path}] Updated StudentPermission time range for StudentPermissionId: {scheduleEntity.StudentPermissionId}");
                }

                // 8. 寫入稽核紀錄
                var updateModeText = scheduleDTO.UpdateMode switch
                {
                    1 => "單次課表",
                    2 => "某日後全部課表",
                    3 => "全部課表",
                    _ => "課表"
                };

                auditLog.WriteAuditLog(AuditActType.Modify, $"更新{updateModeText}資訊. StudentPermissionId: {scheduleEntity.StudentPermissionId}, 共 {schedulesToUpdate.Count} 筆", operatorUsername);

                res.result = APIResultCode.success;
                res.msg = "success";

                return Ok(res);
            }
            catch (Exception err)
            {
                log.LogError(err, $"[{Request.Path}] Error : {err}");
                res.result = APIResultCode.unknow_error;
                res.msg = err.Message;
                return Ok(res);
            }
        }

        #region Private Methods

        /// <summary>
        /// 查找老師的課表，根據時間匹配（支持多個學生上同一個老師的課）
        /// </summary>
        private async Task<TblSchedule?> GetTeacherSchedulesToUpdateAsync(
            int teacherId,
            int? courseId,
            int type,
            TblSchedule studentSchedule,
            int updateMode,
            ILogger log)
        {
            try
            {
                if (studentSchedule == null)
                {
                    log.LogInformation("No student schedule provided for matching teacher schedule.");
                    return null;
                }

                // 取得學生的權限資料，用於比對老師權限的時間範圍
                var studentPermission = await ctx.TblStudentPermission
                    .Where(x => x.Id == studentSchedule.StudentPermissionId)
                    .FirstOrDefaultAsync();

                if (studentPermission == null)
                {
                    log.LogInformation($"StudentPermission not found for scheduleId:{studentSchedule.Id}");
                    return null;
                }

                // 取得老師的權限：同時間範圍、Type，相同老師(UserId)，TeacherId=0，PermissionLevel=1
                var teacherPermissions = await ctx.TblStudentPermission
                    .Where(x => x.UserId == teacherId)
                    .Where(x => x.CourseId == courseId)
                    .Where(x => x.IsDelete == false)
                    .Where(x => x.Type == type)
                    .Where(x => x.TeacherId == 0)
                    .Where(x => x.PermissionLevel == 1)
                    .Where(x => x.DateFrom == studentPermission.DateFrom)
                    .Where(x => x.DateTo == studentPermission.DateTo)
                    .Where(x => x.TimeFrom == studentPermission.TimeFrom)
                    .Where(x => x.TimeTo == studentPermission.TimeTo)
                    .Where(x => x.Days == studentPermission.Days)
                    .ToListAsync();

                if (!teacherPermissions.Any())
                {
                    log.LogInformation($"No teacher permissions found for TeacherId: {teacherId} with matching time range");
                    return null;
                }

                var teacherPermissionIds = teacherPermissions.Select(x => x.Id).ToList();

                // 根據 UpdateMode 查找對應的老師課表 - 從 ctx.TblSchedule 撈取並按條件匹配
                TblSchedule? teacherSchedule = null;

                if (updateMode == 1)
                {
                    // 單次修改：匹配同一時段且相同教室/模式/狀態
                    teacherSchedule = await ctx.TblSchedule
                        .Where(x => teacherPermissionIds.Contains(x.StudentPermissionId))
                        .Where(x => x.IsDelete == false)
                        .Where(x => x.ScheduleDate == studentSchedule.ScheduleDate)
                        .Where(x => x.StartTime == studentSchedule.StartTime)
                        .Where(x => x.EndTime == studentSchedule.EndTime)
                        .Where(x => x.ClassroomId == studentSchedule.ClassroomId)
                        .Where(x => x.CourseMode == studentSchedule.CourseMode)
                        .Where(x => x.ScheduleMode == studentSchedule.ScheduleMode)
                        .Where(x => x.Status == studentSchedule.Status)
                        .FirstOrDefaultAsync();
                    
                    log.LogInformation($"Single mode: Found {(teacherSchedule != null ? "1" : "0")} teacher schedule matching date:{studentSchedule.ScheduleDate} time:{studentSchedule.StartTime}-{studentSchedule.EndTime}");
                }

                log.LogInformation($"Found {(teacherSchedule != null ? "1" : "0")} teacher schedule for TeacherId: {teacherId}, UpdateMode: {updateMode}");
                return teacherSchedule;
            }
            catch (Exception ex)
            {
                log.LogError(ex, $"Error getting teacher schedule for TeacherId: {teacherId}");
                return null;
            }
        }

        /// <summary>
        /// 同步更新老師的門禁權限時間範圍（支持多個學生上同一個老師的課）
        /// </summary>
        private async Task UpdateTeacherPermissionTimeRangeAsync(
            TblStudentPermission studentPermission,
            ILogger log)
        {
            try
            {
                // 取得老師的所有 StudentPermission（不限制 CourseId）
                var teacherPermission = await ctx.TblStudentPermission
                    .Include(x=>x.Schedules)
                    .Where(x => x.UserId == studentPermission.TeacherId)
                    .Where(x => x.CourseId == studentPermission.CourseId)
                    .Where(x => x.IsDelete == false)
                    .Where(x => x.Type == studentPermission.Type)
                    .Where(x => x.TeacherId == 0)
                    .Where(x => x.PermissionLevel == 1)
                    .Where(x => x.DateFrom == studentPermission.DateFrom)
                    .Where(x => x.DateTo == studentPermission.DateTo)
                    .Where(x => x.TimeFrom == studentPermission.TimeFrom)
                    .Where(x => x.TimeTo == studentPermission.TimeTo)
                    .Where(x => x.Days == studentPermission.Days)
                    .FirstAsync();

                // 按照時間段進行分組和更新
                var timeSlotGroups = new Dictionary<string, List<TblStudentPermission>>();

                var relatedSchedules = teacherPermission.Schedules
                        .Where(x => !x.IsDelete)
                        .OrderBy(x => x.ScheduleDate)
                        .ThenBy(x => x.StartTime)
                        .ToList();

                // 計算時間範圍
                var dates = relatedSchedules.Select(x => DateTime.ParseExact(x.ScheduleDate, "yyyy/MM/dd", null)).ToList();
                var startTimes = relatedSchedules.Select(x => TimeSpan.Parse(x.StartTime)).ToList();
                var endTimes = relatedSchedules.Select(x => TimeSpan.Parse(x.EndTime)).ToList();

                DateTime minDate = dates.Min();
                DateTime maxDate = dates.Max();
                TimeSpan minStartTime = startTimes.Min();
                TimeSpan maxEndTime = endTimes.Max();

                // 計算涉及的星期幾
                var daysOfWeek = relatedSchedules
                    .Select(x =>
                    {
                        var date = DateTime.ParseExact(x.ScheduleDate, "yyyy/MM/dd", null);
                        int day = (int)date.DayOfWeek;
                        return day == 0 ? 7 : day;
                    })
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();

                // 更新老師門禁權限
                teacherPermission.DateFrom = minDate.ToString("yyyy/MM/dd");
                teacherPermission.DateTo = maxDate.ToString("yyyy/MM/dd");
                teacherPermission.TimeFrom = minStartTime.ToString(@"hh\:mm");
                teacherPermission.TimeTo = maxEndTime.ToString(@"hh\:mm");
                teacherPermission.Days = string.Join(",", daysOfWeek);

                log.LogInformation($"Updated teacher permission {teacherPermission.Id}: DateRange={teacherPermission.DateFrom}-{teacherPermission.DateTo}, TimeRange={teacherPermission.TimeFrom}-{teacherPermission.TimeTo}, Days={teacherPermission.Days}");

                await ctx.SaveChangesAsync();
                log.LogInformation($"Updated teacher permission time ranges for TeacherId: {studentPermission.TeacherId}");
            }
            catch (Exception ex)
            {
                log.LogError(ex, $"Error updating teacher permission time range for TeacherId: {studentPermission.TeacherId}");
            }
        }

        /// <summary>
        /// 產生課表
        /// </summary>
        private List<TblSchedule> GenerateSchedules(ReqNewScheduleDTO scheduleDTO)
        {
            var schedules = new List<TblSchedule>();

            DateTime startDate = DateTime.ParseExact(scheduleDTO.StartDate.Replace("-", "/"), "yyyy/MM/dd", CultureInfo.InvariantCulture);
            DateTime endDate = DateTime.ParseExact(scheduleDTO.EndDate.Replace("-", "/"), "yyyy/MM/dd", CultureInfo.InvariantCulture);

            switch (scheduleDTO.ScheduleMode)
            {
                case (int)ScheduleModeType.Weekly: // 每週固定
                    GenerateWeeklySchedules(schedules, scheduleDTO, startDate, endDate, 1);
                    break;

                case (int)ScheduleModeType.BiWeekly: // 每兩週固定
                    GenerateWeeklySchedules(schedules, scheduleDTO, startDate, endDate, 2);
                    break;

                case (int)ScheduleModeType.OneTime: // 單次課程
                    GenerateOneTimeSchedule(schedules, scheduleDTO, startDate);
                    break;
            }

            return schedules;
        }

        /// <summary>
        /// 產生週期性課表
        /// </summary>
        private void GenerateWeeklySchedules(List<TblSchedule> schedules, ReqNewScheduleDTO scheduleDTO,
            DateTime startDate, DateTime endDate, int weekInterval)
        {
            if (!scheduleDTO.DayOfWeek.HasValue)
                return;

            DateTime currentDate = startDate;

            // 找到第一個符合星期幾的日期
            while (currentDate <= endDate && (int)currentDate.DayOfWeek != (scheduleDTO.DayOfWeek.Value % 7))
            {
                currentDate = currentDate.AddDays(1);
            }

            // 產生課表
            while (currentDate <= endDate)
            {
                var schedule = CreateScheduleEntity(scheduleDTO, currentDate);
                schedules.Add(schedule);

                currentDate = currentDate.AddDays(7 * weekInterval); // 下一次課程
            }
        }

        /// <summary>
        /// 產生單次課表
        /// </summary>
        private void GenerateOneTimeSchedule(List<TblSchedule> schedules, ReqNewScheduleDTO scheduleDTO, DateTime scheduleDate)
        {
            var schedule = CreateScheduleEntity(scheduleDTO, scheduleDate);
            schedules.Add(schedule);
        }

        /// <summary>
        /// 建立課表實體
        /// </summary>
        private TblSchedule CreateScheduleEntity(ReqNewScheduleDTO scheduleDTO, DateTime scheduleDate)
        {
            return new TblSchedule()
            {
                StudentPermissionId = scheduleDTO.StudentPermissionId,
                ClassroomId = scheduleDTO.ClassroomId,
                ScheduleDate = scheduleDate.ToString("yyyy/MM/dd"),
                StartTime = scheduleDTO.StartTime,
                EndTime = scheduleDTO.EndTime,
                CourseMode = scheduleDTO.CourseMode,
                ScheduleMode = scheduleDTO.ScheduleMode,
                Status = (int)ScheduleStatusType.Normal,
                Remark = scheduleDTO.Remark,
                IsEnable = true,
                IsDelete = false,
                CreatedTime = DateTime.Now,
                ModifiedTime = DateTime.Now
            };
        }

        /// <summary>
        /// 產生 QR Code 內容
        /// </summary>
        private string GenerateQRCodeContent(TblSchedule schedule)
        {
            return $"SCHEDULE_{schedule.Id}_{schedule.ScheduleDate.Replace("/", "")}_{schedule.StartTime.Replace(":", "")}";
        }


        /// <summary>
        /// 取得課程模式名稱
        /// </summary>
        private string GetCourseModeName(int courseMode)
        {
            return courseMode switch
            {
                (int)CourseModeType.OnSite => "現場",
                (int)CourseModeType.Online => "視訊",
                _ => "未知"
            };
        }

        /// <summary>
        /// 取得排課模式名稱
        /// </summary>
        private string GetScheduleModeName(int scheduleMode)
        {
            return scheduleMode switch
            {
                (int)ScheduleModeType.Weekly => "每週固定",
                (int)ScheduleModeType.BiWeekly => "每兩週固定",
                (int)ScheduleModeType.OneTime => "單次課程",
                _ => "未知"
            };
        }

        /// <summary>
        /// 取得課程狀態名稱
        /// </summary>
        private string GetStatusName(int status)
        {
            return status switch
            {
                (int)ScheduleStatusType.Normal => "正常",
                (int)ScheduleStatusType.Cancelled => "取消",
                (int)ScheduleStatusType.Postponed => "延期",
                _ => "未知"
            };
        }

        /// <summary>
        /// 取得出席狀態名稱
        /// </summary>
        private string GetAttendanceStatusName(int attendanceStatus)
        {
            return attendanceStatus switch
            {
                (int)AttendanceStatusType.Absent => "缺席/曠課",
                (int)AttendanceStatusType.Present => "出席",
                (int)AttendanceStatusType.Leave => "請假",
                (int)AttendanceStatusType.Late => "遲到",
                (int)AttendanceStatusType.EarlyLeave => "早退",
                _ => "未知"
            };
        }

        /// <summary>
        /// 取得手動操作名稱
        /// </summary>
        private string GetManualOperationName(int manualOperation)
        {
            return manualOperation switch
            {
                (int)ManualOperationType.Auto => "自動",
                (int)ManualOperationType.ManualAbsent => "手動曠課",
                (int)ManualOperationType.ManualLeave => "手動請假",
                (int)ManualOperationType.ManualCheckIn => "手動簽到",
                _ => "未知"
            };
        }

        /// <summary>
        /// 同步更新門禁權限的時間範圍
        /// </summary>
        private async Task UpdateStudentPermissionTimeRangeAsync(int studentPermissionId, ILogger log)
        {
            try
            {
                // 1. 取得門禁權限實體
                var studentPermission = await ctx.TblStudentPermission
                    .Where(x => x.Id == studentPermissionId && x.IsDelete == false)
                    .FirstOrDefaultAsync();

                if (studentPermission == null)
                {
                    log.LogWarning($"StudentPermission (Id:{studentPermissionId}) not found");
                    return;
                }

                // 2. 取得所有相關的課表
                var relatedSchedules = await ctx.TblSchedule
                    .Where(x => x.StudentPermissionId == studentPermissionId && x.IsDelete == false)
                    .OrderBy(x => x.ScheduleDate)
                    .ThenBy(x => x.StartTime)
                    .ToListAsync();

                if (!relatedSchedules.Any())
                {
                    log.LogWarning($"No active schedules found for StudentPermissionId: {studentPermissionId}");
                    return;
                }

                // 3. 計算時間範圍
                var dates = relatedSchedules.Select(x => DateTime.ParseExact(x.ScheduleDate, "yyyy/MM/dd", null)).ToList();
                var startTimes = relatedSchedules.Select(x => TimeSpan.Parse(x.StartTime)).ToList();
                var endTimes = relatedSchedules.Select(x => TimeSpan.Parse(x.EndTime)).ToList();

                DateTime minDate = dates.Min();
                DateTime maxDate = dates.Max();
                TimeSpan minStartTime = startTimes.Min();
                TimeSpan maxEndTime = endTimes.Max();

                // 4. 計算涉及的星期幾
                var daysOfWeek = relatedSchedules
                    .Select(x =>
                    {
                        var date = DateTime.ParseExact(x.ScheduleDate, "yyyy/MM/dd", null);
                        int day = (int)date.DayOfWeek;
                        return day == 0 ? 7 : day; // 星期日調整為7
                    })
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();

                // 5. 更新門禁權限
                studentPermission.DateFrom = minDate.ToString("yyyy/MM/dd");
                studentPermission.DateTo = maxDate.ToString("yyyy/MM/dd");
                studentPermission.TimeFrom = minStartTime.ToString(@"hh\:mm");
                studentPermission.TimeTo = maxEndTime.ToString(@"hh\:mm");
                studentPermission.Days = string.Join(",", daysOfWeek);

                // 6. 存檔
                await ctx.SaveChangesAsync();
                log.LogInformation($"Updated StudentPermission time range: DateFrom={studentPermission.DateFrom}, DateTo={studentPermission.DateTo}, TimeFrom={studentPermission.TimeFrom}, TimeTo={studentPermission.TimeTo}, Days={studentPermission.Days}");
            }
            catch (Exception ex)
            {
                log.LogError(ex, $"Error updating StudentPermission time range for StudentPermissionId: {studentPermissionId}");
            }
        }

        /// <summary>
        /// 刪除老師的相關門禁權限和課表
        /// </summary>
        private async Task DeleteTeacherPermissionAsync(TblStudentPermission studentPermission, string operatorUsername)
        {
            try
            {
                // 1. 查詢老師的所有門禁權限
                var teacherPermissions = await ctx.TblStudentPermission
                    .Include(x => x.Schedules)
                    .Where(x => x.UserId == studentPermission.TeacherId)
                    .Where(x => x.IsDelete == false)
                    .Where(x => x.Type == studentPermission.Type)
                    .Where(x => x.CourseId == studentPermission.CourseId)
                    .Where(x => x.DateFrom == studentPermission.DateFrom)
                    .Where(x => x.DateTo == studentPermission.DateTo)
                    .Where(x => x.TimeFrom == studentPermission.TimeFrom)
                    .Where(x => x.TimeTo == studentPermission.TimeTo)
                    .Where(x => x.Days == studentPermission.Days)
                    .ToListAsync();

                if (!teacherPermissions.Any())
                {
                    log.LogInformation($"No matching teacher permissions found for TeacherId:{studentPermission.TeacherId}");
                    return;
                }

                // 2. 檢查是否還有其他學生使用相同時段的課程（同一老師、同一課程、同一時段）
                var otherStudentsWithSameSchedule = await ctx.TblStudentPermission
                    .Where(x => x.TeacherId == studentPermission.TeacherId)
                    .Where(x => x.IsDelete == false)
                    .Where(x => x.Id != studentPermission.Id) // 排除當前被刪除的學生
                    .Where(x => x.Type == studentPermission.Type)
                    .Where(x => x.CourseId == studentPermission.CourseId)
                    .Where(x => x.DateFrom == studentPermission.DateFrom)
                    .Where(x => x.DateTo == studentPermission.DateTo)
                    .Where(x => x.TimeFrom == studentPermission.TimeFrom)
                    .Where(x => x.TimeTo == studentPermission.TimeTo)
                    .Where(x => x.Days == studentPermission.Days)
                    .AnyAsync();

                // 3. 如果還有其他學生，不刪除老師的門禁
                if (otherStudentsWithSameSchedule)
                {
                    log.LogInformation($"Other students still have the same schedule, keeping teacher permission for TeacherId:{studentPermission.TeacherId}");
                    return;
                }

                // 4. 如果沒有其他學生了，刪除老師的門禁權限和課表
                foreach (var teacherPermission in teacherPermissions)
                {
                    // 刪除老師的課表
                    foreach (var schedule in teacherPermission.Schedules.Where(s => !s.IsDelete))
                    {
                        schedule.IsDelete = true;
                        schedule.ModifiedTime = DateTime.Now;
                    }

                    // 刪除老師的門禁權限
                    teacherPermission.IsDelete = true;

                    log.LogInformation($"Deleted teacher permission and schedules for TeacherId:{studentPermission.TeacherId}, PermissionId:{teacherPermission.Id}");
                }

                await ctx.SaveChangesAsync();
                auditLog.WriteAuditLog(AuditActType.Modify, $"Delete teacher permission for TeacherId:{studentPermission.TeacherId}", operatorUsername);
            }
            catch (Exception ex)
            {
                log.LogError(ex, $"Error deleting teacher permission for TeacherId:{studentPermission.TeacherId}");
            }
        }

        /// <summary>
        /// 根據課表建立對應的 StudentPermission
        /// </summary>
        private async Task CreateStudentPermissionFromSchedules(List<TblSchedule> schedules, List<TblSchedule> teacherSchedulesToUpdate, string operatorUsername)
        {
            try
            {
                if (!schedules.Any()) return;

                // 按 StudentPermissionId 分組處理
                var groupedSchedules = schedules
                    .GroupBy(s => s.StudentPermissionId)
                    .ToList();

                foreach (var group in groupedSchedules)
                {
                    var scheduleList = group.OrderBy(s => s.ScheduleDate).ThenBy(s => s.StartTime).ToList();
                    var firstSchedule = scheduleList.First();

                    // 取得原始的 StudentPermission 資訊
                    var originalPermission = await ctx.TblStudentPermission
                        .Include(x => x.PermissionGroups)
                        .Include(x => x.User)
                        .Include(x => x.Course)
                        .Where(x => x.Id == group.Key)
                        .FirstOrDefaultAsync();

                    if (originalPermission == null) continue;

                    // 計算新的時間範圍
                    var dates = scheduleList.Select(s => DateTime.ParseExact(s.ScheduleDate, "yyyy/MM/dd", null)).ToList();
                    var startTimes = scheduleList.Select(s => TimeSpan.Parse(s.StartTime)).ToList();
                    var endTimes = scheduleList.Select(s => TimeSpan.Parse(s.EndTime)).ToList();

                    DateTime minDate = dates.Min();
                    DateTime maxDate = dates.Max();
                    TimeSpan minStartTime = startTimes.Min();
                    TimeSpan maxEndTime = endTimes.Max();

                    // 計算涉及的星期幾
                    var daysOfWeek = dates
                        .Select(date =>
                        {
                            int day = (int)date.DayOfWeek;
                            return day == 0 ? 7 : day; // 星期日調整為7
                        })
                        .Distinct()
                        .OrderBy(x => x)
                        .ToList();

                    // 檢查是否已存在相同的 StudentPermission
                    var existingPermission = await ctx.TblStudentPermission
                        .Include(x => x.PermissionGroups)
                        .Where(x => x.UserId == originalPermission.UserId)
                        .Where(x => x.IsDelete == false)
                        .Where(x => x.Type == originalPermission.Type)
                        .Where(x => x.CourseId == originalPermission.CourseId)
                        .Where(x => x.TeacherId == originalPermission.TeacherId)
                        .Where(x => x.DateFrom == minDate.ToString("yyyy/MM/dd"))
                        .Where(x => x.DateTo == maxDate.ToString("yyyy/MM/dd"))
                        .Where(x => x.TimeFrom == minStartTime.ToString(@"hh\:mm"))
                        .Where(x => x.TimeTo == maxEndTime.ToString(@"hh\:mm"))
                        .Where(x => x.Days == string.Join(",", daysOfWeek))
                        .FirstOrDefaultAsync();

                    // 課表要綁定的門禁權限：已存在相同時段就沿用，否則新建
                    // 注意：沿用既有權限時也必須把課表改綁過去，否則課表會留在舊時段的權限上，
                    // 排程派發依權限時段開門，會造成「課表時間有課卻沒派發、舊時段反而開門」
                    TblStudentPermission targetPermission;
                    bool isNewPermission;

                    if (existingPermission != null)
                    {
                        targetPermission = existingPermission;
                        isNewPermission = false;
                        log.LogInformation($"StudentPermission already exists for UserId:{originalPermission.UserId}, reuse PermissionId:{existingPermission.Id}");
                    }
                    else
                    {
                        // 建立新的 StudentPermission
                        var newPermission = new TblStudentPermission
                        {
                            UserId = originalPermission.UserId,
                            CourseId = originalPermission.CourseId,
                            TeacherId = originalPermission.TeacherId,
                            Type = originalPermission.Type,
                            DateFrom = minDate.ToString("yyyy/MM/dd"),
                            DateTo = maxDate.ToString("yyyy/MM/dd"),
                            TimeFrom = minStartTime.ToString(@"hh\:mm"),
                            TimeTo = maxEndTime.ToString(@"hh\:mm"),
                            Days = string.Join(",", daysOfWeek),
                            PermissionLevel = originalPermission.PermissionLevel,
                            RecordId = originalPermission.Id,
                            IsEnable = true,
                            IsDelete = false,
                        };

                        // 複製權限群組
                        var permissionGroupIds = originalPermission.PermissionGroups.Select(pg => pg.Id).ToList();
                        var permissionGroups = await ctx.TblPermissionGroup
                            .Where(x => permissionGroupIds.Contains(x.Id))
                            .ToListAsync();

                        newPermission.PermissionGroups = permissionGroups;

                        // 取得使用者並新增權限
                        var user = await ctx.TblUsers
                            .Include(x => x.StudentPermissions)
                            .Where(x => x.Id == originalPermission.UserId)
                            .FirstOrDefaultAsync();

                        if (user == null) continue;

                        user.StudentPermissions.Add(newPermission);
                        await ctx.SaveChangesAsync();

                        log.LogInformation($"Created new StudentPermission for UserId:{originalPermission.UserId}, " +
                            $"DateRange:{newPermission.DateFrom}-{newPermission.DateTo}, " +
                            $"TimeRange:{newPermission.TimeFrom}-{newPermission.TimeTo}, " +
                            $"Days:{newPermission.Days}");

                        targetPermission = newPermission;
                        isNewPermission = true;
                    }

                    // 更新課表的 StudentPermissionId（新建或沿用都要改綁）
                    foreach (var schedule in scheduleList)
                    {
                        schedule.StudentPermissionId = targetPermission.Id;
                    }
                    await ctx.SaveChangesAsync();

                    // 如果有老師且為上課類型，老師課表也改綁到對應時段的老師權限（沒有就建立）
                    if (originalPermission.TeacherId > 0 && originalPermission.Type == 1)
                    {
                        // 找出對應的老師權限：按時間+類型+TeacherId=0+PermissionLevel=1
                        var teacherPermission = await ctx.TblStudentPermission
                            .Where(x => x.UserId == originalPermission.TeacherId)
                            .Where(x => x.IsDelete == false)
                            .Where(x => x.Type == originalPermission.Type)
                            .Where(x => x.DateFrom == originalPermission.DateFrom)
                            .Where(x => x.DateTo == originalPermission.DateTo)
                            .Where(x => x.TimeFrom == originalPermission.TimeFrom)
                            .Where(x => x.TimeTo == originalPermission.TimeTo)
                            .Where(x => x.Days == originalPermission.Days)
                            .Where(x => x.TeacherId == 0)
                            .Where(x => x.PermissionLevel == 1)
                            .FirstOrDefaultAsync();

                        if (teacherPermission != null)
                        {
                            // 篩選出這個老師權限對應的課表
                            var teacherSchedulesForThisTeacher = teacherSchedulesToUpdate
                                .Where(ts => ts.StudentPermissionId == teacherPermission.Id)
                                .ToList();

                            await CreateTeacherPermissionFromStudentPermission(targetPermission, teacherSchedulesForThisTeacher, operatorUsername);

                            // 老師原時段權限若已沒有任何課表，一併軟刪除（團體課仍有其他學生的老師課表時會保留）
                            await SoftDeleteEmptyTeacherPermissionAsync(teacherPermission, operatorUsername);
                        }
                    }

                    // 原本的學生權限若課表都已移走、且沒有繳費與簽到，軟刪除，避免留下沒有課的空權限
                    if (originalPermission.Id != targetPermission.Id)
                        await SoftDeleteEmptyStudentPermissionAsync(originalPermission, operatorUsername);

                    auditLog.WriteAuditLog(isNewPermission ? AuditActType.Create : AuditActType.Modify,
                        $"{(isNewPermission ? "Created" : "Rebound to existing")} StudentPermission from schedule update. UserId:{originalPermission.UserId}, " +
                        $"PermissionId:{targetPermission.Id}", operatorUsername);
                }
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Error creating StudentPermission from schedules");
                throw;
            }
        }

        /// <summary>
        /// 調課後原學生權限已沒有任何課表、繳費、簽到時軟刪除（IsDelete=1，其他欄位與 RecordId 保留）。
        /// 有繳費或簽到的權限仍保留，以免繳費與簽到紀錄失去所屬權限。
        /// </summary>
        private async Task SoftDeleteEmptyStudentPermissionAsync(TblStudentPermission permission, string operatorUsername)
        {
            if (permission.IsDelete) return;

            bool hasSchedule = await ctx.TblSchedule.AnyAsync(s => s.StudentPermissionId == permission.Id && !s.IsDelete);
            bool hasFee = await ctx.TblStudentPermissionFee.AnyAsync(f => f.StudentPermissionId == permission.Id && !f.IsDelete);
            bool hasAttendance = await ctx.TblAttendance.AnyAsync(a => a.StudentPermissionId == permission.Id && !a.IsDelete);
            if (hasSchedule || hasFee || hasAttendance)
            {
                log.LogInformation($"Keep original StudentPermission {permission.Id} after rebind. Schedule:{hasSchedule}, Fee:{hasFee}, Attendance:{hasAttendance}");
                return;
            }

            permission.IsDelete = true;
            await ctx.SaveChangesAsync();
            log.LogInformation($"Soft deleted empty StudentPermission {permission.Id} after rebind. UserId:{permission.UserId}");
            auditLog.WriteAuditLog(AuditActType.Modify, $"調課後原門禁權限已無課表，自動軟刪除. StudentPermissionId: {permission.Id}", operatorUsername);
        }

        /// <summary>
        /// 調課後老師原時段權限已沒有任何課表時軟刪除。
        /// 同時段還有其他學生（團體課）的老師課表時，課表數不為 0，會保留。
        /// </summary>
        private async Task SoftDeleteEmptyTeacherPermissionAsync(TblStudentPermission teacherPermission, string operatorUsername)
        {
            if (teacherPermission.IsDelete) return;

            bool hasSchedule = await ctx.TblSchedule.AnyAsync(s => s.StudentPermissionId == teacherPermission.Id && !s.IsDelete);
            if (hasSchedule) return;

            teacherPermission.IsDelete = true;
            await ctx.SaveChangesAsync();
            log.LogInformation($"Soft deleted empty teacher permission {teacherPermission.Id} after rebind. TeacherId:{teacherPermission.UserId}");
            auditLog.WriteAuditLog(AuditActType.Modify, $"調課後老師原門禁權限已無課表，自動軟刪除. PermissionId: {teacherPermission.Id}", operatorUsername);
        }

        /// <summary>
        /// 根據學生權限為老師建立對應權限，並重新綁定老師課表的 StudentPermissionId
        /// </summary>
        private async Task CreateTeacherPermissionFromStudentPermission(TblStudentPermission studentPermission, List<TblSchedule> teacherSchedulesToUpdate, string operatorUsername)
        {
            try
            {
                // 取得老師資訊
                var teacher = await ctx.TblUsers
                    .Include(x => x.StudentPermissions)
                    .ThenInclude(x => x.PermissionGroups)
                    .Where(x => x.Id == studentPermission.TeacherId && x.IsDelete == false)
                    .FirstOrDefaultAsync();

                if (teacher == null)
                {
                    log.LogWarning($"Teacher (Id:{studentPermission.TeacherId}) not found");
                    return;
                }

                // 檢查是否已有相同時段的門禁權限
                var existingPermission = teacher.StudentPermissions
                    .Where(x => x.IsDelete == false)
                    .Where(x => x.Type == studentPermission.Type)
                    .Where(x => x.CourseId == studentPermission.CourseId)
                    .Where(x => x.DateFrom == studentPermission.DateFrom)
                    .Where(x => x.DateTo == studentPermission.DateTo)
                    .Where(x => x.TimeFrom == studentPermission.TimeFrom)
                    .Where(x => x.TimeTo == studentPermission.TimeTo)
                    .Where(x => x.Days == studentPermission.Days)
                    .FirstOrDefault();

                if (existingPermission != null)
                {
                    // 已有相同時段的老師權限：沿用，但老師課表仍要改綁過去
                    log.LogInformation($"Teacher permission already exists for TeacherId:{studentPermission.TeacherId}, reuse PermissionId:{existingPermission.Id}");

                    if (teacherSchedulesToUpdate.Any())
                    {
                        foreach (var teacherSchedule in teacherSchedulesToUpdate)
                        {
                            teacherSchedule.StudentPermissionId = existingPermission.Id;
                        }

                        await ctx.SaveChangesAsync();
                        log.LogInformation($"Rebinded {teacherSchedulesToUpdate.Count} teacher schedules to existing permission. TeacherId:{studentPermission.TeacherId}, PermissionId:{existingPermission.Id}");
                    }
                    return;
                }

                // 建立新的老師門禁權限
                var teacherPermission = new TblStudentPermission
                {
                    CourseId = studentPermission.CourseId,
                    TeacherId = 0, // 老師自己的權限不需要 TeacherId
                    Type = studentPermission.Type,
                    DateFrom = studentPermission.DateFrom,
                    DateTo = studentPermission.DateTo,
                    TimeFrom = studentPermission.TimeFrom,
                    TimeTo = studentPermission.TimeTo,
                    Days = studentPermission.Days,
                    PermissionLevel = 1,
                    RecordId = studentPermission.RecordId,
                    IsEnable = true,
                    IsDelete = false,
                };

                // 複製權限群組
                var permissionGroupIds = studentPermission.PermissionGroups.Select(pg => pg.Id).ToList();
                var permissionGroups = await ctx.TblPermissionGroup
                    .Where(x => permissionGroupIds.Contains(x.Id))
                    .ToListAsync();

                teacherPermission.PermissionGroups = permissionGroups;
                teacher.StudentPermissions.Add(teacherPermission);

                await ctx.SaveChangesAsync();

                log.LogInformation($"Created teacher permission for TeacherId:{studentPermission.TeacherId}, PermissionId:{teacherPermission.Id}");

                // 重新綁定老師課表的 StudentPermissionId 到新建立的老師權限
                if (teacherSchedulesToUpdate.Any())
                {
                    foreach (var teacherSchedule in teacherSchedulesToUpdate)
                    {
                        teacherSchedule.StudentPermissionId = teacherPermission.Id;
                    }

                    await ctx.SaveChangesAsync();
                    log.LogInformation($"Rebinded {teacherSchedulesToUpdate.Count} teacher schedules to new permission. TeacherId:{studentPermission.TeacherId}, PermissionId:{teacherPermission.Id}");
                }

                auditLog.WriteAuditLog(AuditActType.Create, $"Created teacher permission from student schedule update. TeacherId:{studentPermission.TeacherId}", operatorUsername);
            }
            catch (Exception ex)
            {
                log.LogError(ex, $"Error creating teacher permission for TeacherId:{studentPermission.TeacherId}");
            }
        }

        #endregion
    }
}