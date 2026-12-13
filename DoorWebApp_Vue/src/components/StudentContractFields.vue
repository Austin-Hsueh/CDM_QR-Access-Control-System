<!-- eslint-disable vue/no-mutating-props -- form 是父層 el-form 的 reactive 表單，刻意共用以套用父層驗證規則 -->
<template>
  <!-- 契約需要的學生資料：放在父層 el-form 內，prop 名稱與父層表單欄位一致以套用驗證規則 -->
  <el-form-item label="通訊地址" prop="address">
    <el-input style="width:90%" v-model="form.address" />
  </el-form-item>
  <el-form-item label="出生年月日" prop="birthday">
    <el-date-picker v-model="form.birthday" type="date" value-format="YYYY-MM-DD" placeholder="判斷是否未成年" style="width:90%" />
  </el-form-item>
  <el-form-item label="性別（選填）" prop="gender">
    <el-select v-model="form.gender" clearable placeholder="不填" style="width:90%">
      <el-option label="男" value="男" />
      <el-option label="女" value="女" />
      <el-option label="其他" value="其他" />
    </el-select>
  </el-form-item>

  <el-divider content-position="left">
    法定代理人
    <el-tag v-if="minor" type="warning" size="small">未成年，必填</el-tag>
    <el-tag v-else size="small" type="info">成年免填</el-tag>
  </el-divider>
  <el-form-item label="">
    <el-button size="small" @click="copyFromContact">同緊急聯絡人</el-button>
  </el-form-item>
  <el-form-item label="姓名" prop="guardianName">
    <el-input style="width:90%" v-model="form.guardianName" />
  </el-form-item>
  <el-form-item label="與學生關係" prop="guardianRelationship">
    <el-input style="width:90%" v-model="form.guardianRelationship" placeholder="例如：父親、母親" />
  </el-form-item>
  <el-form-item label="電話" prop="guardianPhone">
    <el-input style="width:90%" v-model="form.guardianPhone" />
  </el-form-item>
  <el-form-item label="Email" prop="guardianEmail">
    <el-input style="width:90%" v-model="form.guardianEmail" placeholder="簽約驗證碼與契約副本寄送對象" />
  </el-form-item>
  <el-form-item label="地址" prop="guardianAddress">
    <el-input style="width:90%" v-model="form.guardianAddress" placeholder="空白表示同學生" />
  </el-form-item>
</template>

<script setup lang="ts">
/* eslint-disable vue/no-mutating-props -- 同上：form 為父層 reactive 表單 */
import { computed } from "vue";
import { isMinorByBirthday } from "@/plugins/contractRules";

const props = defineProps<{
  form: {
    address: string; birthday?: string; gender?: string;
    contactPerson: string; contactPhone: string; relationshipTitle: string;
    guardianName?: string; guardianRelationship?: string; guardianPhone?: string; guardianAddress?: string; guardianEmail?: string;
  };
}>();

const minor = computed(() => isMinorByBirthday(props.form.birthday));

const copyFromContact = () => {
  props.form.guardianName = props.form.contactPerson;
  props.form.guardianRelationship = props.form.relationshipTitle;
  props.form.guardianPhone = props.form.contactPhone;
};
</script>
