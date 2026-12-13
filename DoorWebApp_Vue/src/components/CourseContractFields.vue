<!-- eslint-disable vue/no-mutating-props -- form 是父層 el-form 的 reactive 表單，刻意共用以套用父層驗證規則 -->
<template>
  <!-- 課程的契約設定（附件一：方案、每堂時間、單堂價、班別與人數上限） -->
  <el-divider content-position="left">契約設定</el-divider>
  <el-row>
    <el-col :span="12">
      <el-form-item label="班別" prop="category" label-width="100px">
        <el-select style="width:75%" v-model="form.category" clearable placeholder="未設定＝個別班">
          <el-option label="個別班" value="個別班" />
          <el-option label="團體班" value="團體班" />
        </el-select>
      </el-form-item>
    </el-col>
    <el-col :span="12">
      <el-form-item label="方案類型" prop="planType" label-width="100px">
        <el-select style="width:75%" v-model="form.planType" placeholder="未設定">
          <el-option label="未設定" :value="0" />
          <el-option label="五週次四堂" :value="1" />
          <el-option label="60天四堂" :value="2" />
          <el-option label="單堂" :value="3" />
        </el-select>
      </el-form-item>
    </el-col>
  </el-row>
  <el-row>
    <el-col :span="12">
      <el-form-item label="每堂分鐘" prop="minutesPerLesson" label-width="100px">
        <el-input-number style="width:75%" v-model="form.minutesPerLesson" :min="1" :controls="false" placeholder="一般50、幼兒25" />
      </el-form-item>
    </el-col>
    <el-col :span="12">
      <el-form-item label="單堂價" prop="singleLessonPrice" label-width="100px">
        <el-input-number style="width:75%" v-model="form.singleLessonPrice" :min="0" :controls="false" placeholder="退費計算用" />
      </el-form-item>
    </el-col>
  </el-row>
  <el-row>
    <el-col :span="12">
      <el-form-item label="人數上限" prop="maxStudents" label-width="100px">
        <el-input-number style="width:75%" v-model="form.maxStudents" :min="1" :controls="false" placeholder="個別課為1" />
      </el-form-item>
    </el-col>
  </el-row>
</template>

<script setup lang="ts">
import type { M_ICourseOptions } from "@/models/M_ICourseOptions";

defineProps<{ form: M_ICourseOptions }>();
</script>
