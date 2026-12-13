export interface M_IUsers {
  userId: number;
  username: string;
  displayName: string;
  email: string;
  password?: string | null;
  phone: string | null;
  roleId: number;
  roleName?: string;
  accessTime?: string;
  accessDays?: string;
  groupNames: string[];
  groupIds: number[];
  datefrom: string;
  dateto: string;
  timefrom: string;
  timeto: string;
  days: string;
  type: number;
  address: string;
  idcard: string;
  parentId?: number | null;
  parentUsername?: string| null;
  contactPerson: string| null,
  contactPhone: string| null,
  relationshipTitle: string| null,
  splitRatio?: number | null;
  // 契約用欄位
  birthday?: string | null;
  gender?: string;
  guardianName?: string;
  guardianRelationship?: string;
  guardianPhone?: string;
  guardianAddress?: string;
  guardianEmail?: string;
}

export interface M_IUsersContent {
  totalItems: number;
  totalPages: number;
  pageSize: number;
  pageItems: M_IUsers[];
}
