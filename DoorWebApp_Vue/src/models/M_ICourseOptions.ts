import { M_ICourseTypeOptions }  from '@/models/M_ICourseTypeOptions'
export interface M_ICourseOptions extends Pick<M_ICourseTypeOptions, 'courseTypeId'> {
  courseId?: number;
  courseName: string;
  courseTypeName?: string;
  IsDelete?: boolean;
  category?: string;
  sortOrder?: number;
  feeCode?: string;
  amount?: number;
  materialFee?: number;
  hours?: number;
  splitRatio?: number;
  openCourseAmount?: number;
  remark?: string;
  // 契約設定
  planType?: number;          // 0 未設定 1 五週次四堂 2 60天四堂 3 單堂
  minutesPerLesson?: number;  // 每堂分鐘數
  singleLessonPrice?: number; // 單堂價（退費計算用）
  maxStudents?: number;       // 人數上限
}
