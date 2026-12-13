<template>
  <el-dialog :model-value="modelValue" @update:model-value="emit('update:modelValue', $event)"
             :title="`補習服務契約：${displayName}`" width="900px" top="4vh" @open="load">
    <div v-loading="loading">
      <div class="mb-2">
        <el-tag v-if="isMinor" type="warning">未成年：由法定代理人簽署</el-tag>
        <el-tag v-else type="info">成年：由學生本人簽署</el-tag>
      </div>

      <!-- 既有契約 -->
      <h4 class="section-title">契約紀錄</h4>
      <el-table :data="contracts" border size="small" empty-text="尚無契約">
        <el-table-column label="狀態" width="100">
          <template #default="{ row }">
            <el-tag :type="statusTag(row.status)" size="small">{{ row.statusName }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="送出審閱" min-width="120">
          <template #default="{ row }">{{ fmt(row.providedTime) }}</template>
        </el-table-column>
        <el-table-column label="審閱期滿" min-width="120">
          <template #default="{ row }">
            {{ fmt(row.reviewEndTime) }}
            <el-tag v-if="row.earlyStart" size="small" type="warning">已記錄提前開始</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="簽署" min-width="140">
          <template #default="{ row }">
            <span v-if="row.signedTime">{{ row.signerName }}（{{ row.signerRoleName }}）<br>{{ fmt(row.signedTime) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="成立" min-width="110">
          <template #default="{ row }">{{ fmt(row.confirmedTime) }}</template>
        </el-table-column>
        <el-table-column label="操作" width="230" align="center">
          <template #default="{ row }">
            <el-button size="small" @click="download(row.contractId)">下載</el-button>
            <el-button v-if="row.status === 1 && !row.reviewCompleted && !row.earlyStart" size="small" type="warning" @click="recordEarlyStart(row.contractId)">提前開始</el-button>
            <el-button v-if="row.status === 2" size="small" type="success" @click="confirm(row.contractId)">確認成立</el-button>
            <el-button v-if="row.status === 1 || row.status === 2" size="small" type="danger" @click="voidContract(row.contractId)">作廢</el-button>
          </template>
        </el-table-column>
      </el-table>

      <!-- 產生新契約 -->
      <template v-if="!hasActiveContract">
        <h4 class="section-title">產生契約</h4>
        <el-form label-width="90px">
          <el-form-item label="繳費期別">
            <el-select v-model="form.studentPermissionFeeId" placeholder="選擇本次契約對應的期別（附件一當期資料）" style="width: 100%" @change="onFeeChange">
              <el-option v-for="f in fees" :key="f.studentPermissionFeeId" :value="f.studentPermissionFeeId"
                         :label="`${f.courseName}｜${f.teacherName ?? ''}｜${Number(f.hours)}堂 $${f.totalAmount}｜${f.paid ? '已繳費' : '未繳費'}｜建立 ${fmtDate(f.createdTime)}`" />
            </el-select>
          </el-form-item>
          <el-form-item label="首堂日">
            <el-date-picker v-model="form.firstLessonDate" type="date" value-format="YYYY-MM-DD" placeholder="未填則取今天之後的第一堂" @change="preview = null" />
          </el-form-item>
          <el-form-item label="排課方式">
            <el-radio-group v-model="form.slotMode" @change="preview = null">
              <el-radio :label="1">固定時段</el-radio>
              <el-radio :label="2">彈性約課</el-radio>
            </el-radio-group>
            <span v-if="form.slotMode === null" class="slot-hint">未選擇時依課程方案帶入（60天方案為彈性約課，其餘為固定時段）</span>
          </el-form-item>
          <el-form-item>
            <el-button :disabled="!form.studentPermissionFeeId" @click="doPreview">預覽</el-button>
            <el-button type="primary" :disabled="!preview || preview.missing.length > 0" @click="send">送出審閱</el-button>
          </el-form-item>
        </el-form>

        <template v-if="preview">
          <el-alert v-if="preview.missing.length" type="error" :closable="false" show-icon class="mb-2"
                    title="以下資料不完整，補齊後才能送出審閱">
            <div>{{ preview.missing.join('、') }}</div>
          </el-alert>
          <el-alert v-else type="success" :closable="false" show-icon class="mb-2"
                    :title="`資料完整。送出後即可簽署（契約記載審閱期 5 天），驗證碼與副本寄至 ${preview.signerEmail}`" />
          <iframe class="preview-frame" :srcdoc="preview.html" title="契約預覽"></iframe>
        </template>
      </template>
      <el-alert v-else type="info" :closable="false" class="mt-2"
                title="這位學生已有審閱中或待確認的契約；如需重新產生，請先作廢。" />
    </div>
  </el-dialog>
</template>

<script setup lang="ts">
import { computed, reactive, ref } from "vue";
import { ElMessage, ElMessageBox } from "element-plus";
import API from "@/apis/TPSAPI";
import { downloadBlob } from "@/plugins/downloadUtils";

const props = defineProps<{ modelValue: boolean; userId: number; displayName: string }>();
const emit = defineEmits<{ (e: "update:modelValue", v: boolean): void; (e: "changed"): void }>();

const loading = ref(false);
const isMinor = ref(false);
const fees = ref<any[]>([]);
const contracts = ref<any[]>([]);
const preview = ref<{ html: string; missing: string[]; signerEmail: string } | null>(null);
const form = reactive<{ studentPermissionFeeId: number | null; firstLessonDate: string; slotMode: number | null }>({ studentPermissionFeeId: null, firstLessonDate: "", slotMode: null });

/** 換期別時排課方式回到「依課程方案」，預覽後帶入該期預設值 */
function onFeeChange() {
  form.slotMode = null;
  preview.value = null;
}

const hasActiveContract = computed(() => contracts.value.some(c => c.status === 1 || c.status === 2));

const fmt = (t?: string | null) => (t ? t.replace("T", " ").slice(0, 16).replace(/-/g, "/") : "");
const fmtDate = (t?: string | null) => (t ? t.slice(0, 10).replace(/-/g, "/") : "");
const statusTag = (s: number) => ({ 1: "warning", 2: "primary", 3: "success", 9: "info" } as Record<number, string>)[s] ?? "info";

async function load() {
  preview.value = null;
  form.studentPermissionFeeId = null;
  form.firstLessonDate = "";
  form.slotMode = null;
  loading.value = true;
  try {
    const res = await API.getStudentContracts(props.userId);
    if (res.data.result !== 1) throw new Error(res.data.msg);
    isMinor.value = res.data.content.isMinor;
    fees.value = res.data.content.fees;
    contracts.value = res.data.content.contracts;
  } catch (e) {
    ElMessage.error((e as Error).message);
  } finally {
    loading.value = false;
  }
}

async function doPreview() {
  if (!form.studentPermissionFeeId) return;
  loading.value = true;
  try {
    const res = await API.previewContract({ userId: props.userId, studentPermissionFeeId: form.studentPermissionFeeId, firstLessonDate: form.firstLessonDate || undefined, slotMode: form.slotMode ?? undefined });
    if (res.data.result !== 1) throw new Error(res.data.msg);
    preview.value = res.data.content;
    form.slotMode = res.data.content.slotMode;
  } catch (e) {
    ElMessage.error((e as Error).message);
  } finally {
    loading.value = false;
  }
}

async function send() {
  if (!form.studentPermissionFeeId) return;
  try {
    await ElMessageBox.confirm("送出後契約內容即固定，並以 Email 通知簽署人；簽署人可立即簽署，契約記載 5 天審閱期間。確定送出？", "送出審閱", { type: "warning" });
  } catch { return; }
  await run(() => API.sendContract({ userId: props.userId, studentPermissionFeeId: form.studentPermissionFeeId!, firstLessonDate: form.firstLessonDate || undefined, slotMode: form.slotMode ?? undefined }), "已送出審閱");
}

async function recordEarlyStart(contractId: number) {
  let note = "";
  try {
    const r = await ElMessageBox.prompt("學生主動要求在審閱期內提前開始上課時，請記錄提出時間、原始要求與樂光的說明內容（第二條第六款），會寫入契約完成紀錄。選填，不影響學生是否可簽署。",
      "記錄提前開始需求", { inputType: "textarea", inputValidator: v => !!v?.trim() || "請填寫紀錄" });
    note = r.value;
  } catch { return; }
  await run(() => API.recordContractEarlyStart(contractId, note), "已記錄");
}

async function confirm(contractId: number) {
  try {
    await ElMessageBox.confirm("確認契約成立後，將寄送正式副本給簽署人。確定？", "確認成立", { type: "warning" });
  } catch { return; }
  await run(() => API.confirmContract(contractId), "契約已成立");
}

async function voidContract(contractId: number) {
  let note = "";
  try {
    const r = await ElMessageBox.prompt("請填寫作廢原因", "作廢契約", { inputValidator: v => !!v?.trim() || "請填寫原因" });
    note = r.value;
  } catch { return; }
  await run(() => API.voidContract(contractId, note), "已作廢");
}

async function run(call: () => Promise<any>, okMessage: string) {
  loading.value = true;
  try {
    const res = await call();
    if (res.data.result !== 1) {
      const detail = Array.isArray(res.data.content) ? `：${res.data.content.join("、")}` : "";
      throw new Error(`${res.data.msg}${detail}`);
    }
    // msg 不是 success 時是後端的提醒（例如 Email 寄送失敗）
    if (res.data.msg && res.data.msg !== "success") ElMessage.warning(res.data.msg);
    else ElMessage.success(okMessage);
    emit("changed");
    await load();
  } catch (e) {
    ElMessage.error((e as Error).message);
  } finally {
    loading.value = false;
  }
}

async function download(contractId: number) {
  try {
    const res = await API.downloadContractAdmin(contractId);
    downloadBlob(res, `補習服務契約_${props.displayName}.pdf`);
  } catch {
    ElMessage.error("下載失敗");
  }
}
</script>

<style scoped>
.section-title { margin: 16px 0 8px; font-size: 15px; font-weight: 600; text-align: left; }
.preview-frame { width: 100%; height: 60vh; border: 1px solid #dcdfe6; border-radius: 4px; }
.slot-hint { margin-left: 12px; color: #909399; font-size: 12px; }
</style>
