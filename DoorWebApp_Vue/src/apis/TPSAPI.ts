import IReqRoleInfoDTO from "@/models/dto/IReqRoleInfoDTO";
import IReqUserRoleDTO from "@/models/dto/IReqUserRoleDTO";
import IResUserInfoDTO from "@/models/dto/IResUserInfoDTO";
import { IBaseAPIResponse } from "@/models/IBaseAPIResponse";
import IAPIResponse from "@/models/IAPIResponse";
import { M_IResDailyScheduleStatus, M_ICheckInAllResult, M_ICloseAccountDetail, M_ISaveCloseAccountRequest, M_IReqCreateAttendance, M_IReqUpdateAttendance, M_IResAttendance, M_IResStudentAttendance, M_IReqCreatePayment, M_IReqUpdatePayment, M_IReqRebindPayment, M_IReqCreateStudentPermissionFee, M_IResCreateStudentPermissionFee, M_IReqUpdateStudentPermissionFee, M_ICloseAccountRecord, M_IResStudentPaymentByStudent, M_IReqCreateRefund, M_IStudentRefundSummary, M_IStudentRefundDetail, M_IMyCourse } from "@/models/M_ICloseAccount";
import { useRouter } from "vue-router";
import axios, { AxiosInstance, AxiosRequestConfig } from "axios";
import IReqLoginDTO from "@/models/dto/IReqLoginDTO";
import IResUserAuthInfoDTO from "@/models/dto/IResUserAuthInfoDTO";
import IResUserLoginDTO from "@/models/dto/IResUserLoginDTO";
import IResManufMethodDTO from "@/models/dto/IResManufMethodDTO";
import IReqManufMethodDTO from "@/models/dto/IReqManufMethodDTO";
import IReqManufMethodProjectListDTO from "../models/dto/IReqReportManufKaizenListSearchCriteriaDTO";
import IResRoleInfoDTO from "@/models/dto/IResRoleInfoDTO";
import IReqProjectSearchCriteriaDTO from "@/models/dto/IReqProjectSearchCriteriaDTO";
import IResProjectInfoDTO from "@/models/dto/IResProjectInfoDTO";
import IReqProjectInfoDTO from "@/models/dto/IReqProjectInfoDTO";
import IResProjectDetailDTO from "@/models/dto/IResProjectDetailDTO";
import IResSiteInfoDTO from "@/models/dto/IResSiteInfoDTO";
import IReqSiteInfoDTO from "@/models/dto/IReqSiteInfoDTO";
import IReqPNInfoSearchCriteriaDTO from "@/models/dto/IReqPNInfoSearchCriteriaDTO";
import IResPNInfo2DTO from "@/models/dto/IResPNInfo2DTO";
import IReqKaizenItemDTO from "@/models/dto/IReqKaizenItemDTO";
import IReqKaizenItemSearchCriteriaDTO from "@/models/dto/IReqKaizenItemSearchCriteriaDTO";
import IPagingDTO from "@/models/dto/IPagingDTO";
import IResKaizenItemDTO from "@/models/dto/IResKaizenItemDTO";
import IReqTableColDisplayDTO from "@/models/dto/IReqTableColDisplayDTO";
import IReqPeriodSearchCriteriaDTO from "@/models/dto/IReqPeriodSearchCriteriaDTO";
import IResPeriodInfoDTO from "@/models/dto/IResPeriodInfoDTO";
import IReqPeriodInfoDTO from "@/models/dto/IReqPeriodInfoDTO";
import IResPeriodDetailDTO from "@/models/dto/IResPeriodDetailDTO";
import IReqValidatePeriodNumDTO from "@/models/dto/IReqValidatePeriodNumDTO";
import IReqValidatePeriodDurationDTO from "@/models/dto/IReqValidatePeriodDurationDTO";
import IReqReportManufKaizenListSearchCriteriaDTO from "../models/dto/IReqReportManufKaizenListSearchCriteriaDTO";
import IResKaizenItemsWithManufMethodDTO from "@/models/dto/IResKaizenItemsWithManufMethodDTO";
import IReqTopPNInfoSearchDTO from "@/models/dto/IReqTopPNInfoSearchDTO";
import IResTopPNInfoTableViewModelDTO from "@/models/dto/IResTopPNInfoTableViewModelDTO";
import IResTopPNInfoDetailDTO from "@/models/dto/IResTopPNInfoDetailDTO";
import IReqTopPNInfoDTO from "@/models/dto/IReqTopPNInfoDTO";
import IReqReportPerformanceSearchCriteriaDTO from "@/models/dto/IReqReportPerformanceSearchCriteriaDTO";
import IResTPSPerformanceDataViewDTO from "@/models/dto/IResTPSPerformanceDataViewDTO";
import { useUserInfoStore } from "@/stores/UserInfoStore";


import {M_IUsers, M_IUsersContent} from "@/models/M_IUser";
import M_IUserinfo from "@/models/M_IUseinfo";
import {M_IAddChildRuleForm, M_ICreateRuleForm, M_IUpdateRuleForm} from "@/models/M_IRuleForm";
import M_ITempQRcode from "@/models/M_ITempQRcode";
import {M_IUsersOptions} from "@/models/M_IUsersOptions";
import {M_IsettingAccessRuleForm} from "@/models/M_IsettingAccessRuleForm";
import {M_IUsersDoor} from "@/models/M_IUsersDoor";
import {M_IUserList_MTI, M_IUsersContent_MTI} from "@/models/M_IUserList_MTI";
// import SearchPaginationRequest from "@/models/M_ISearchPaginationRequest";
import SearchPaginationRequest from "@/models/M_ISearchPaginationRequest";
import { M_ICourseOptions } from "@/models/M_ICourseOptions";
import { M_ICourseTypeOptions } from "@/models/M_ICourseTypeOptions";
import { M_ITeachersOptions } from "@/models/M_ITeachersOptions";
import { M_IClassRoomOptions } from "@/models/M_IClassRoomOptions";


class APIService {
  public axiosInstance: AxiosInstance;

  constructor() {
    //console.log("APIService constructor");
    const router = useRouter();
    //const userInfoStore = useUserInfoStore();

    this.axiosInstance = axios.create({
      // baseURL: "http://system.clair-de-musique-tw.com/api",
      // baseURL: "http://localhost:8080/api",
      // baseURL: "http://localhost:80/api",
      baseURL: "/api",
    });

    this.axiosInstance.interceptors.request.use((config) => {
      //const token = localStorage.getItem("accessToken");
      const token = useUserInfoStore().token;
      config.headers = {
        "Content-type": "application/json",
        Authorization: `Bearer ${token}`,
      };
      return config;
    });

    this.axiosInstance.interceptors.response.use(
      (response) => {
        // console.log(`response.status:${response.status}`);
        return response;
      },
      (error) => {
        // console.log(`response.status:${error.response.status}`);
        if (error.response.status === 401 || error.response.status === 403) {
          // console.log("redirect to login page");
          router.replace({ name: "Login" });
        }
      }
    );
  }

  private async axiosCall<T>(config: AxiosRequestConfig) {
    try {
      const data = await this.axiosInstance.request<T>(config);
      return [null, data];
    } catch (error) {
      return [error];
    }
  }

  //#region UserController : 使用者相關
  /** 使用者登入 */
  login(secret: IReqLoginDTO) {
    return this.axiosInstance.post<IAPIResponse<IResUserLoginDTO>>("v1/User/login", secret);
  }

  /** 取得使用者基本資訊(使用Bearer Token(JWT)區分使用者) */
  refreshToken() {
    return this.axiosInstance.get<IAPIResponse<IResUserAuthInfoDTO>>("v1/User/RefreshToken");
  }

  /** 取得使用者清單(含角色資訊) */
  getAllUsersWithRoles() {
    return this.axiosInstance.get<IAPIResponse<IResUserInfoDTO[]>>("v1/Users");
  }

  /** 更新單一名使用者的角色 */
  updateUserRoles(userId: number, userRoleDTO: IReqUserRoleDTO) {
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/User/Role/${userId}`, userRoleDTO);
  }

  /** 取得使用者權限清單  */
  getPermissionList(userId: number) {
    return this.axiosInstance.get<IAPIResponse<number[]>>(`v1/User/Permission/${userId}`);
  }

  /** 使用者登出 */
  logout() {
    //return this.axiosInstance.post<IBaseAPIResponse>("v1/User/signout");
  }
  //#endregion

  //#region RoleController : 角色相關
  /** 取得角色清單(含權限資訊) */
  getAllRolesWithPermissions() {
    return this.axiosInstance.get<IAPIResponse<IResRoleInfoDTO[]>>("v1/Roles");
  }

  /** 新增角色 */
  createRole(roleDTO: IReqRoleInfoDTO) {
    return this.axiosInstance.post<IBaseAPIResponse>("v1/Role", roleDTO);
  }

  /** 更新角色  */
  updateRole(roleId: number, roleDTO: IReqRoleInfoDTO) {
    return this.axiosInstance.put<IBaseAPIResponse>(`v1/Role/${roleId}`, roleDTO);
  }

  /** 刪除角色 */
  deleteRole(roleId: number) {
    return this.axiosInstance.delete<IBaseAPIResponse>(`v1/Role/${roleId}`);
  }
  //#endregion

  //#region ManufMethodController : 工藝類別相關
  /** 取得所有工藝類別 */
  getManufMethods() {
    return this.axiosInstance.get<IAPIResponse<IResManufMethodDTO[]>>("v1/ManufMethods");
  }

  /** 取得單一工藝類別(by Id) */
  getManufMethod(Id: number) {
    return this.axiosInstance.get<IAPIResponse<IResManufMethodDTO>>(`v1/ManufMethod/${Id}`);
  }

  /** 新增一個工藝類別 */
  addManufMethod(newManufMethod: IReqManufMethodDTO) {
    return this.axiosInstance.post<IAPIResponse<IResManufMethodDTO>>(`v1/ManufMethod`, newManufMethod);
  }

  /** 修改一個工藝類別 */
  modifyManufMethod(Id: number, modifiedManufMethod: IReqManufMethodDTO) {
    return this.axiosInstance.put<IAPIResponse<IResManufMethodDTO>>(`v1/ManufMethod/${Id}`, modifiedManufMethod);
  }

  /** 刪除一個工藝類別 */
  deleteManufMethod(Id: number) {
    return this.axiosInstance.delete<IAPIResponse<string[]>>(`v1/ManufMethod/${Id}`);
  }
  //#endregion

  //#region SiteController : 廠區相關
  /** 取得所有廠區清單 */
  getAllSites() {
    return this.axiosInstance.get<IAPIResponse<IResSiteInfoDTO[]>>("v1/Sites");
  }

  /** 取得可供選擇建檔的廠區清單 */
  getSiteOptions() {
    return this.axiosInstance.get<IAPIResponse<string[]>>("v1/Site/Options");
  }

  /** 取得單一廠區(by SiteId) */
  getSiteById(siteId: number) {
    return this.axiosInstance.get<IAPIResponse<IResSiteInfoDTO>>(`v1/Site/${siteId}`);
  }

  /** 新增一個廠區(含工廠資訊) */
  addSite(newSite: IReqSiteInfoDTO) {
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/Site`, newSite);
  }

  /** 修改一個廠區(連同工廠資訊) */
  modifySite(siteId: number, modifiedSite: IReqSiteInfoDTO) {
    return this.axiosInstance.put<IBaseAPIResponse>(`v1/Site/${siteId}`, modifiedSite);
  }

  /** 刪除一個廠區 */
  deleteSite(siteId: number) {
    return this.axiosInstance.delete<IBaseAPIResponse>(`v1/Site/${siteId}`);
  }
  //#endregion

  //#region PeriodController : 專案期數維護
  /** 搜尋期數 */
  searchPeriod(criteria: IReqPeriodSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<IResPeriodInfoDTO[]>>(`v1/Period/Search`, criteria);
  }

  /** 取得期數細項內容(by Id) */
  getPeriodDetailById(periodId: number) {
    return this.axiosInstance.get<IAPIResponse<IResPeriodDetailDTO>>(`v1/Period/${periodId}`);
  }

  /** 取得期數簡易內容(by PeriodNum) */
  getPeriodInfoByNum(periodNum: number) {
    return this.axiosInstance.get<IAPIResponse<IResPeriodInfoDTO>>(`v1/Period/Num/${periodNum}`);
  }


  /** 取得尚未過期的專案期數(於新增專案代碼可供選擇的期數) */
  getAvailablePeriodItems() {
    return this.axiosInstance.get<IAPIResponse<IResPeriodInfoDTO[]>>(`v1/Period/Available`);
  }
  /** 建立期數 */
  createPeriod(newPeriod: IReqPeriodInfoDTO) {
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/Period`, newPeriod);
  }

  /** 更新期數內的部分資訊 */
  updatePeriod(PeriodId: number, PeriodInfo: IReqPeriodInfoDTO) {
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/Period/${PeriodId}`, PeriodInfo);
  }

  /** 刪除期數 */
  deletePeriod(PeriodId: number) {
    return this.axiosInstance.delete<IAPIResponse<string[]>>(`v1/Period/${PeriodId}`);
  }

  //#endregion

  //#region ProjectController : 專案代碼維護
  // 搜尋專案
  searchProject(criteria: IReqProjectSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<IResProjectInfoDTO[]>>(`v1/Project/Search`, criteria);
  }

  /** 取得專案細項內容(by Id) */
  getProjectById(projectId: number) {
    return this.axiosInstance.get<IAPIResponse<IResProjectDetailDTO>>(`v1/Project/${projectId}`);
  }

  /** 建立專案 */
  createProject(newProject: IReqProjectInfoDTO) {
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/Project`, newProject);
  }

  /** 更新專案內的部分資訊 */
  updateProject(projectId: number, projectInfo: IReqProjectInfoDTO) {
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/Project/${projectId}`, projectInfo);
  }

  /** 刪除專案 */
  deleteProject(projectId: number) {
    return this.axiosInstance.delete<IAPIResponse<string[]>>(`v1/Project/${projectId}`);
  }
  // #endregion

  //#region KaizenController : 改善事項相關
  /** 新增改善事項 */
  createKaizenItem(newKaizenItem: IReqKaizenItemDTO) {
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/Kaizen`, newKaizenItem);
  }

  /** 取得一筆改善事項(by Id) */
  getKaizenItemById(kaizenId: number) {
    //先將回傳的結果設定成與searchKaizenItem一致，保留往後有需求變更的狀況
    return this.axiosInstance.get<IAPIResponse<IResKaizenItemDTO>>(`v1/Kaizen/${kaizenId}`); 
  }

  /** 更新改善事項 */
  patchKaizenItem(kaizenId:number, kaizenItem:IReqKaizenItemDTO) {
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/Kaizen/${kaizenId}`, kaizenItem);
  }

  /** 搜尋改善事項(一般搜尋) */
  searchKaizenItem(criteria: IReqKaizenItemSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<IPagingDTO<IResKaizenItemDTO>>>("v1/Kaizen/Search", criteria);
  }

  /** 匯出改善事項搜尋結果(一般搜尋) */
  exportKaizenItemsBySearchCriteria(criteria: IReqKaizenItemSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<string>>("v1/Kaizen/Export/Search", criteria)
  }


  /** 搜尋改善事項(依工藝類別與期數) */
  searchKaizenItemByManufMethods(criteria: IReqReportManufKaizenListSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<IPagingDTO<IResKaizenItemsWithManufMethodDTO>>>("v1/Kaizen/Search/ManufMethod", criteria);
  }

  /** 匯出改善事項搜尋結果(依工藝類別與期數) */
  exportKaizenItemsByManufMethods(criteria: IReqReportManufKaizenListSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<string>>("v1/Kaizen/Export/ManufMethod", criteria)
  }


  // #endregion

  //#region PNController : 成品料號維護
  /** 搜尋成品料號相關改善資訊 */
  searchTopPNInfo(criteria: IReqTopPNInfoSearchDTO) {
    return this.axiosInstance.post<IAPIResponse<IPagingDTO<IResTopPNInfoTableViewModelDTO>>>(`v1/PNInfos/Search`, criteria);
  }

  /** 取得成品料號改善資訊細部項目(by Id) */
  getTopPNInfoDetailById(topPNInfoId: number){
    return this.axiosInstance.get<IAPIResponse<IResTopPNInfoDetailDTO>>(`v1/PNInfo/${topPNInfoId}`);
  }

  /** 更新面積改善、Vender L/T, 產品L/T, PPH等資訊 */
  patchTopPNInfo(topPNInfoId: number, newTopPNInfo: IReqTopPNInfoDTO) {
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/PNInfo/${topPNInfoId}`, newTopPNInfo);
  }

  //#endregion

  //#region ReportController: 報表相關
  /** 搜尋TSP改善效益追蹤表 */
  searchTPSPerformanceReport(criteria: IReqReportPerformanceSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<IPagingDTO<IResTPSPerformanceDataViewDTO>>>(`v1/Report/TPSPerformance/Search`, criteria)
  }

  /** 匯出改善效益追蹤表 */
  exportTPSPerformanceReport(criteria: IReqReportPerformanceSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<string>>("v1/Report/TPSPerformance/Export", criteria)
  }

  //#endregion

  //#region SBERPController : 向門禁的ERP查詢資料
  /** 依給定的關鍵字搜尋料號，並回傳指定數量的結果供使用者選擇，
   *  v2版本於回傳資料中除了基本的PN資訊外，同時也將一併傳回所有可選的WorkNum與其相關的routing資訊
   */
  searchPartInfoV2(searchCriteria: IReqPNInfoSearchCriteriaDTO) {
    return this.axiosInstance.post<IAPIResponse<IResPNInfo2DTO[]>>(`v2/SBERP/PNInfo/Search`, searchCriteria);
  }
  //#endregion

  //#region PreferenceController : 使用者偏好設置相關
  /** 取得Table欄位顯示偏好設置 */
  getTableDisplayPreference(tableType: string) {
    return this.axiosInstance.get<IAPIResponse<boolean[]>>(`v1/Preference/TblDisplay/${tableType}`);
  }

  /** 更新Table欄位顯示偏好設置 */
  patchTableDisplayPreference(tableType: string, prefDTO: IReqTableColDisplayDTO) {
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/Preference/TblDisplay/${tableType}`, prefDTO);
  }
  //#endregion

  //#region ValidateController : 表單輸入驗證相關(實驗中)
  /** 檢查專案期數是否有重複 */
  validatePeriodNum(inputPeriodNum: number, excludeItemId?: number) {
    const input: IReqValidatePeriodNumDTO = {
      periodNum: inputPeriodNum,
      excludeItemId: excludeItemId
    }
    return this.axiosInstance.post<IAPIResponse<number>>(`v1/Validate/Period/Num`, input);
  }

  /** 檢查專案期數起訖月份是否有重疊 */
  validatePeriodDuration(inputMonth1: Date, inputMonth2: Date,  excludeItemId?: number) {

    const input: IReqValidatePeriodDurationDTO = {
      startMon:  inputMonth1 > inputMonth2 ? inputMonth2 : inputMonth1,
      endMon: inputMonth1 < inputMonth2 ? inputMonth2 : inputMonth1,
      excludeItemId: excludeItemId
    }
    return this.axiosInstance.post<IAPIResponse<number>>(`v1/Validate/Period/Duration`, input);  }
  //#endregion

  //#region DownloadController : 下載
  /** 下載報表 */
  downloadReportFile(filename: string) {
    return this.axiosInstance.get(`v1/Download/Report/${filename}`, { responseType: "blob" });
  }
  //#endregion
  
  //#region Music 使用者相關
  /** 取得使用者清單 */
  // getAllUsers(){
  //   return this.axiosInstance.get<IAPIResponse<M_IUsersContent>>("v1/Users");
  // }

  /** 取得使用者清單-後端分頁 */
  getAllUsers(data: SearchPaginationRequest){
    return this.axiosInstance.post<IAPIResponse<M_IUsersContent>>("v1/Users", data);
  }

  getAllTeachersV2(data: SearchPaginationRequest){
    return this.axiosInstance.post<IAPIResponse<M_IUsersContent>>("v2/Teachers", data);
  }
  
  getAllStudentsV2(data: SearchPaginationRequest){
    return this.axiosInstance.post<IAPIResponse<M_IUsersContent>>("v2/Students", data);
  }

  /** 取得單一使用者清單 */
  getOnerUser(id: number){
    return this.axiosInstance.post<IAPIResponse<M_IUsers>>(`v1/User/${id}`);
  }

  /** 更新使用者資訊 */
  updateUsers(cmd: M_IUpdateRuleForm){
    // return this.axiosInstance.patch<IBaseAPIResponse>("v1/UpdateUser", cmd);
    return this.axiosInstance.patch<IBaseAPIResponse>("v2/UpdateUser", cmd);
  }
  
  
  getUserPermission(){    
    return this.axiosInstance.get<IAPIResponse<M_IUserinfo>>("v1/User/Permission");
  }

  getRoleid(){    
    return this.axiosInstance.get<IAPIResponse<any>>("v1/User/Roleid");
  }

  addUser(data: M_ICreateRuleForm){
    // return this.axiosInstance.post<IAPIResponse<number>>("v1/User", data);
    return this.axiosInstance.post<IAPIResponse<number>>("v2/User", data);
  }

  getUsersOptions(){
    return this.axiosInstance.get<IAPIResponse<M_IUsersOptions[]>>("v1/UsersOptions");
  }

  getUsersDoor(doorid: number){
    return this.axiosInstance.get<IAPIResponse<M_IUsersDoor>>(`v1/Users/Door/${doorid}`);
  }

  getNewPassword(data:any){
    return this.axiosInstance.post<IAPIResponse<any>>("v1/User/resetPassword", data);
  }

  getTeachersOptions(){
    return this.axiosInstance.get<IAPIResponse<M_ITeachersOptions[]>>("v1/Teachers");
  }

  addChild(data: M_IAddChildRuleForm){
    return this.axiosInstance.post<IAPIResponse<number>>("v1/User/AddChild", data);
  }
  //#endregion

  //#region Music QRcode相關
  /** 取得臨時QRcode */
  getTempDoorCode(){
    return this.axiosInstance.get<IAPIResponse<M_ITempQRcode>>("v1/User/TempDoorSetting");
  }

  /** 設定臨時QRcode */
  setTempDoorCode(cmd: any){
    return this.axiosInstance.patch<IBaseAPIResponse>("v1/User/TempDoorSetting", cmd);
  }

  /** 取得臨時QRcode */
  getTempDoorCode54(){
    return this.axiosInstance.get<IAPIResponse<M_ITempQRcode>>("v1/User/TempDoorSetting54");
  }

  /** 設定臨時QRcode */
  setTempDoorCode54(cmd: any){
    return this.axiosInstance.patch<IBaseAPIResponse>("v1/User/TempDoorSetting54", cmd);
  }

  /** 取得臨時QRcode */
  getUserSettingPermission(userid: number, _t?: number){
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/User/PermissionSetting/${userid}`, { params: { _t } });
  }

  /** 設定使用者門禁設定 */
  setPermission(cmd: M_IsettingAccessRuleForm){
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/User/Permission`, cmd);
  }
  //#endregion

  //#region Music 多時段相關
  /** 取得門禁使用者清單-多時段 */
  // getStudentPermissions(){
  //   return this.axiosInstance.get<IAPIResponse<M_IUsersContent_MTI>>("v1/StudentPermissions");
  // }

  /** 取得門禁使用者清單-多時段-後端分頁 */
  getStudentPermissions(data: SearchPaginationRequest){
    return this.axiosInstance.post<IAPIResponse<M_IUsersContent_MTI>>("v1/StudentPermissions", data);
  }
  

  /** 新增使用者門禁設定-多時段 */
  setStudentPermission(cmd: M_IsettingAccessRuleForm){
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/StudentPermission`, cmd);
  }

  /** 設定使用者門禁設定-多時段 */
  patchStudentPermission(cmd: M_IsettingAccessRuleForm){
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/StudentPermission`, cmd);
  }
  //#endregion

  //#region Music 課程相關
  /** 取得所有課程 */
  getCourse(){
    // return this.axiosInstance.get<IAPIResponse<any>>(`v1/Courses`);
    return this.axiosInstance.get<IAPIResponse<any>>(`v2/Courses`);
  }
  
  /** 取得所有分類 */
  getCourseType(){
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/CourseTypes`);
  }
  
  /** 取得分類下的課程 */
  getCourseTypeCourses(CourseTypeId?: number){
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/CourseType/Courses/${CourseTypeId}`);
  } 


  /** 新增課程 */
  addCourse(cmd: M_ICourseOptions){
    return this.axiosInstance.post<IBaseAPIResponse>(`v2/Course`, cmd);
  }

  /** 新增分類 */
  addCourseType(cmd: M_ICourseTypeOptions){
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/CourseType`, cmd);
  }

  /** 更新課程 */
  updateCourse(cmd: M_ICourseOptions){
    // return this.axiosInstance.patch<IBaseAPIResponse>(`v1/UpdateCourse`, cmd);
    return this.axiosInstance.patch<IBaseAPIResponse>(`v2/UpdateCourse`, cmd);
  }

  /** 更新分類 */
  updateCourseType(cmd: M_ICourseTypeOptions){
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/UpdateCourseType`, cmd);
  }
  //#endregion

  //#region Music 簽到相關
  //簽到記錄的建立、查詢、批量簽到
  /** 取得 {StudentPermissionId} 簽到記錄 */
  getAttends(StudentPermissionId: number){
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/Attends/${StudentPermissionId}`);
  }

  /** 更新簽到記錄 */
  updateAttendance(request: M_IReqUpdateAttendance){
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/UpdateAttend`, request);
  }

  /** 建立簽到記錄 */
  createAttendance(request: M_IReqCreateAttendance) {
    return this.axiosInstance.post<IAPIResponse<M_IResAttendance>>(`v1/Attend`, request);
  }

  /** 取得登入者本人(含子帳號)的課程清單，供簽到表課程選擇器使用 */
  getMyCourses() {
    return this.axiosInstance.get<IAPIResponse<M_IMyCourse[]>>(`v1/StudentAttendance/MyCourses`);
  }

  /** 取得學生簽到記錄摘要 */
  getStudentAttendance(studentPermissionId: number) {
    return this.axiosInstance.get<IAPIResponse<M_IResStudentAttendance>>(`v1/StudentAttendance/${studentPermissionId}`);
  }

  /** 取得學生簽到詳細記錄 */
  getStudentAttendanceDetail(studentPermissionFeeId: number) {
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/StudentAttendance/Detail/${studentPermissionFeeId}`);
  }

  /** 修改指定簽到記錄的費用資訊 */
  updateAttendanceFee(request: { attendanceId: number; hours?: number; amount?: number; adjustmentAmount?: number }) {
    return this.axiosInstance.patch<IAPIResponse<any>>(`v1/StudentAttendance/AttendanceFee`, request);
  }

  /** 批量簽到指定日期的所有未簽到課程 */
  checkInAllForDate(date: string) {
    return this.axiosInstance.post<IAPIResponse<M_ICheckInAllResult>>(`v1/CloseAccount/CheckInAll/${date}`);
  }

  /** 取得指定日期簽到狀態 */
  getCloseAccountDailyStatus(date: string) {
    return this.axiosInstance.get<IAPIResponse<M_IResDailyScheduleStatus>>(`v1/CloseAccount/DailyStatus/${date}`);
  }
  //#endregion

  //#region Music 教室相關
  /** 取得所有教室 */
  getClassrooms(){
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/Classrooms`);
  }

  /** 新增教室 */
  addClassroom(cmd: M_IClassRoomOptions){
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/Classroom`, cmd);
  }

  /** 更新教室 */
  updateClassroom(cmd: M_IClassRoomOptions){
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/UpdateClassroom`, cmd);
  }

  /** 取得指定日期的所有課程 */
  getCoursesByDate(cmd: any){
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/Schedules`, cmd);
  }

  /** 新增課程排程 */
  createCourseSchedule(cmd: any){
    return this.axiosInstance.post<IBaseAPIResponse>(`v1/StudentPermission`, cmd);
  }

  /** 更新課程排程 */
  updateCourseSchedule(cmd: any){
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/Schedule`, cmd);
  }

  /** 刪除課程排程 */
  deleteCourseSchedule(cmd: any){
    return this.axiosInstance.patch<IBaseAPIResponse>(`v1/Schedule`, cmd);
  }

  //#endregion

  //#region Music 繳費相關
  //繳費記錄的建立、更新、查詢
  /** 建立繳費記錄 */
  createPayment(request: M_IReqCreatePayment) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/StudentPayment`, request);
  }

  /** 更新繳費記錄 */
  updatePayment(request: M_IReqUpdatePayment) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/StudentPayment`, request);
  }

  /** 建立學生權限費用記錄 */
  createStudentPermissionFee(request: M_IReqCreateStudentPermissionFee) {
    return this.axiosInstance.post<IAPIResponse<M_IResCreateStudentPermissionFee>>(`v1/StudentAttendance`, request);
  }

  /** 編輯或刪除學生權限費用記錄 */
  updateStudentPermissionFee(request: M_IReqUpdateStudentPermissionFee) {
    return this.axiosInstance.patch<IBaseAPIResponse>(`v2/StudentAttendance`, request);
  }

  /** 查詢學生所有繳費記錄 */
  getStudentPaymentByStudent(studentId: number) {
    return this.axiosInstance.get<IAPIResponse<M_IResStudentPaymentByStudent>>(`v1/StudentPayment/ByStudent/${studentId}`);
  }

  /** 換綁繳費記錄到其他費用 */
  rebindPayment(request: M_IReqRebindPayment) {
    return this.axiosInstance.put<IBaseAPIResponse>(`v1/StudentPayment/Rebind`, request);
  }

  /** 建立或更新退款記錄 */
  createRefund(request: M_IReqCreateRefund) {
    return this.axiosInstance.post<IAPIResponse<M_IStudentRefundSummary>>(`v1/StudentRefund`, request);
  }

  /** 取得學生退款資訊 */
  getStudentRefundDetail(studentPermissionFeeId: number) {
    return this.axiosInstance.get<IAPIResponse<M_IStudentRefundDetail>>(`v1/StudentRefund/${studentPermissionFeeId}`);
  }
  //#endregion

  //#region Music 關帳相關
  //關帳明細、關帳記錄的查詢與儲存
  /** 取得指定日期的關帳明細資料 */
  getCloseAccountDetail(date: string) {
    return this.axiosInstance.get<IAPIResponse<M_ICloseAccountDetail>>(`v1/CloseAccount/Detail/${date}`);
  }

  /** 儲存關帳記錄（新增或更新） */
  saveCloseAccount(request: M_ISaveCloseAccountRequest) {
    return this.axiosInstance.post<IAPIResponse<M_ICloseAccountDetail>>(`v1/CloseAccount`, request);
  }

  /** 查詢關帳記錄 */
  getCloseAccounts(startDate?: string, endDate?: string) {
    const params: any = {};
    if (startDate) params.startDate = startDate;
    if (endDate) params.endDate = endDate;
    return this.axiosInstance.get<IAPIResponse<M_ICloseAccountRecord[]>>(`v1/CloseAccount`, { params });
  }
  //#endregion

  //#region Music 報表相關
  //各類 PDF 報表下載
  /** 營業日總表 PDF */
  getDailyReportPDF(date: string) {
    return this.axiosInstance.get(`v1/CloseAccount/DailyReport/${date}`, { responseType: 'blob' });
  }

  /** 上課拆帳明細表 PDF */
  getSalaryReportPDF(startDate: string, endDate: string, teacherId: number, includePaid = true) {
    const params: any = {
      startDate,
      endDate,
      teacherId,
      includePaid
    };
    return this.axiosInstance.get(`pdf/v1/SalaryReport`, { params, responseType: 'blob' });
  }

  /** 公司獲利彙總表 PDF */
  getCompanyProfitSummaryPDF(startDate: string, endDate: string, teacherId: number, includePaid = true) {
    const params: any = {
      startDate,
      endDate,
      teacherId,
      includePaid
    };
    return this.axiosInstance.get(`pdf/v1/CompanyProfitSummary`, { params, responseType: 'blob' });
  }
  //#endregion

  //#region 補習服務契約
  /** [管理者] 學生的繳費期別與契約清單 */
  getStudentContracts(userId: number) {
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/Contract/Student/${userId}`);
  }

  /** [管理者] 預覽契約（不寫入），回傳缺少的必要資料 */
  previewContract(cmd: { userId: number; studentPermissionFeeId: number; firstLessonDate?: string; slotMode?: number }) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/Contract/Preview`, cmd);
  }

  /** [管理者] 送出審閱（slotMode：1=固定時段、2=彈性約課，未填依課程方案） */
  sendContract(cmd: { userId: number; studentPermissionFeeId: number; firstLessonDate?: string; slotMode?: number }) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/Contract/Send`, cmd);
  }

  /** [管理者] 記錄學生主動要求提前開始（記錄後可提前簽署） */
  recordContractEarlyStart(contractId: number, note: string) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/Contract/${contractId}/EarlyStart`, { note });
  }

  /** [管理者] 確認成立並寄送副本 */
  confirmContract(contractId: number) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/Contract/${contractId}/Confirm`, {});
  }

  /** [管理者] 作廢尚未成立的契約 */
  voidContract(contractId: number, note: string) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/Contract/${contractId}/Void`, { note });
  }

  /** [管理者] 審閱中與待確認的契約 */
  getOpenContracts() {
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/Contracts/Open`);
  }

  /** [管理者] 下載契約文件 */
  downloadContractAdmin(contractId: number) {
    return this.axiosInstance.get(`v1/Contract/${contractId}/Document`, { responseType: 'blob' });
  }

  /** [學生] 我的契約清單（含母帳號底下的孩子） */
  getMyContracts() {
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/MyContracts`);
  }

  /** [學生] 契約內容與簽署資訊 */
  getMyContract(contractId: number) {
    return this.axiosInstance.get<IAPIResponse<any>>(`v1/MyContract/${contractId}`);
  }

  /** [學生] 寄送簽署驗證碼 */
  sendContractCode(contractId: number, signerRole: number) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/MyContract/${contractId}/SendCode`, { signerRole });
  }

  /** [學生] 簽署並送出 */
  signContract(contractId: number, cmd: { signerRole: number; signerName: string; code: string; checks: string[] }) {
    return this.axiosInstance.post<IAPIResponse<any>>(`v1/MyContract/${contractId}/Sign`, cmd);
  }

  /** [學生] 下載契約文件 */
  downloadMyContract(contractId: number) {
    return this.axiosInstance.get(`v1/MyContract/${contractId}/Document`, { responseType: 'blob' });
  }
  //#endregion
  }

const API = new APIService();
export default API;
