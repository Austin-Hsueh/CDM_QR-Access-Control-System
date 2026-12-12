/** 契約用的學生資料欄位（後端：未傳 = 不更新，"" = 清空） */
export interface M_IContractUserFields {
  birthday?: string;          // yyyy-MM-dd
  gender?: string;
  guardianName?: string;
  guardianRelationship?: string;
  guardianPhone?: string;
  guardianAddress?: string;
  guardianEmail?: string;
}

export interface M_ICreateRuleForm extends M_IContractUserFields {
  username: string;
  displayName: string;
  email: string;
  phone: string;
  password: string;
  roleid: number;
  type:number;
  address: string;
  idcard: string;
  contactPerson:string;
  contactPhone:string;
  relationshipTitle:string;
  splitRatio?: number;

}

export interface M_IUpdateRuleForm extends M_IContractUserFields {
  userId: number;
  username: string;
  displayName: string;
  email: string;
  phone: string;
  password: string;
  roleid: number;
  type:number;
  address: string;
  idcard: string;
  contactPerson:string;
  contactPhone:string;
  relationshipTitle:string;
  splitRatio?: number;
}

export interface M_IDeleteRuleForm {
  userId: number;
  username: string;
  displayName: string;
  email: string;
  phone: string;
  password: string;
  roleid: number;
  IsDelete: boolean;
}

export interface M_IAddChildRuleForm {
  parentId: number;
  childId: number;
  username: string;
}