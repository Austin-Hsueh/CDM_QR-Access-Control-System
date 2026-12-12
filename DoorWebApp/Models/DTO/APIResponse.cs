namespace DoorWebApp.Models.DTO
{
    public enum APIResultCode
    {
        success = 1,
        unknow_error = 0,
        missing_parameter = 2,
        delete_forbidden = 3,
        invalid_parameter = 4,
        csv_gen_fail = 5,
        file_not_found = 6,
        item_is_being_used = 7,


        authentication_failed = 100,
        user_not_found = 101,
        duplicate_user_id = 102,
        invalid_user_roles = 103,
        reached_logon_attempts = 104,
        already_login = 105,
        account_suspend = 106,
        ldap_error = 107,
        user_has_been_deleted = 108,

        role_not_found = 301,
        duplicate_role_name = 302,
        role_delete_is_not_allowed = 303,
        duplicate_method_name = 304,

        username_not_found = 401,
        duplicate_username = 402,
        username_is_required = 403,
        display_name_is_required = 404,
        email_is_required = 404,
        roleid_is_required = 405,
        password_is_required = 406, 
        duplicate_password = 407, 
        phone_is_required = 408,
        idcard_is_required = 409,
        address_is_required = 410,

        factory_not_found  = 501,
        factory_has_been_deleted = 502,


        period_not_found = 601,
        period_has_been_deleted = 602,
        period_name_conflict = 603,
        period_duratiuon_conflict = 604,
        duplicate_period_name = 605,


        project_not_found = 611,
        project_has_been_deleted = 612,
        project_conflict = 613,
        kaizen_item_not_found = 614,
        topPNInfo_not_fount = 615,
        duplicate_kaizen_item = 617,



        courseName_is_required = 701,
        duplicate_Coursename = 702,
        Course_not_found = 703,

        out_of_time_range = 801,

        db_operate_failed = 999,

        attendanceDate_is_required = 1001,
        duplicate_attendanceDate = 1002,
        attend_not_found = 1003,

        courseTypeName_is_required = 1101,
        duplicate_CourseTypename = 1102,
        CourseType_not_found = 1103,

        classroom_not_found = 1201,
        classroom_name_is_required = 1202,
        duplicate_classroom_name = 1203,

        // 課表相關錯誤代碼
        schedule_not_found = 1301,
        schedule_time_conflict = 1302,
        invalid_schedule_mode = 1303,
        invalid_course_mode = 1304,
        parameter_error = 1305,
        data_not_found = 1306,

        // 契約相關錯誤代碼
        contract_not_found = 1401,
        contract_data_incomplete = 1402,
        contract_state_invalid = 1403,
        contract_code_invalid = 1405,
        contract_forbidden = 1406,

        duplicate_data = 2000
    }


    public class APIResponse
    {
        public APIResultCode result { set; get; }
        
        public string msgI18n { get => result.ToString();  }

        public string msg { set; get; }
    }

    public class APIResponse<T> : APIResponse
    {
        public T content { set; get; }
    }
}
