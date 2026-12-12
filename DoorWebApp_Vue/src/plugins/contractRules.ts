import type { FormItemRule } from "element-plus";

/** 成年年齡（民法 2023 年起為 18 歲），與後端 ContractRenderer.AdultAge 一致 */
export const ADULT_AGE = 18;

/** 依出生年月日 (yyyy-MM-dd) 判斷今天是否未成年；未填生日視為無法判斷 (false) */
export function isMinorByBirthday(birthday?: string | null): boolean {
  if (!birthday) return false;
  const m = birthday.match(/^(\d{4})-(\d{2})-(\d{2})$/);
  if (!m) return false;
  const today = new Date();
  let age = today.getFullYear() - Number(m[1]);
  const beforeBirthday = today.getMonth() + 1 < Number(m[2]) || (today.getMonth() + 1 === Number(m[2]) && today.getDate() < Number(m[3]));
  if (beforeBirthday) age--;
  return age < ADULT_AGE;
}

/** 學生帳號的契約欄位驗證：地址、生日必填；未成年時法定代理人姓名、關係、電話、Email 必填 */
export function contractFieldRules(getForm: () => { birthday?: string }): Record<string, FormItemRule[]> {
  const requiredWhenMinor = (label: string): FormItemRule[] => [{
    validator: (_rule, value, callback) =>
      isMinorByBirthday(getForm().birthday) && !String(value ?? "").trim() ? callback(new Error(`未成年學生必填${label}`)) : callback(),
    trigger: "blur",
  }];
  return {
    address: [{ required: true, message: "請填寫通訊地址", trigger: "blur" }],
    birthday: [{ required: true, message: "請填寫出生年月日", trigger: "change" }],
    guardianName: requiredWhenMinor("法定代理人姓名"),
    guardianRelationship: requiredWhenMinor("與學生關係"),
    guardianPhone: requiredWhenMinor("法定代理人電話"),
    guardianEmail: requiredWhenMinor("法定代理人 Email"),
  };
}
