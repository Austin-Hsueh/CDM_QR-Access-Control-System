<template>
  <div class="content-body mt-3 d-flex flex-column justify-content-start align-content-start px-3">
    <div class="text-start mb-3">
      <span class="fs-4 fw-bold content-title">契約文件</span>
    </div>

    <div v-loading="loading">
      <!-- 清單 -->
      <template v-if="!detail">
        <el-empty v-if="!contracts.length" description="目前沒有契約文件" />
        <div v-for="c in contracts" :key="c.id" class="contract-card">
          <div class="card-top">
            <span class="title">補習服務契約｜{{ c.studentName }}</span>
            <el-tag :type="statusTag(c.summary.status)" size="small">{{ c.summary.statusName }}</el-tag>
          </div>
          <div class="meta">版本 {{ c.summary.version }}｜提供時間 {{ fmt(c.summary.providedTime) }}</div>
          <div v-if="c.summary.status === 1" class="meta">
            審閱期至 {{ fmt(c.summary.reviewEndTime) }}
            <span v-if="c.summary.canSign">，詳閱後即可簽署</span>
          </div>
          <div v-if="c.summary.signedTime" class="meta">簽署：{{ c.summary.signerName }}（{{ c.summary.signerRoleName }}）{{ fmt(c.summary.signedTime) }}</div>
          <div v-if="c.summary.confirmedTime" class="meta">成立：{{ fmt(c.summary.confirmedTime) }}</div>
          <div class="actions">
            <el-button type="primary" size="small" @click="open(c.id)">{{ c.summary.canSign ? '閱讀並簽署' : '閱讀' }}</el-button>
            <el-button size="small" @click="download(c.id, c.studentName)">下載</el-button>
          </div>
        </div>
      </template>

      <!-- 內容與簽署 -->
      <template v-else>
        <el-button link type="primary" class="mb-2" @click="back">← 返回清單</el-button>

        <el-alert v-if="summary.status === 1 && !summary.reviewCompleted" type="info" :closable="false" show-icon class="mb-2"
                  :title="`審閱期至 ${fmt(summary.reviewEndTime)}。詳閱後即可在此頁簽署，也可等審閱期滿再簽；期間可隨時下載或向樂光提問。`" />
        <el-alert v-else-if="summary.status === 2" type="success" :closable="false" show-icon class="mb-2"
                  title="已完成簽署，待樂光確認成立。成立後會寄送正式副本，也可在此頁下載。" />
        <el-alert v-else-if="summary.status === 3" type="success" :closable="false" show-icon class="mb-2"
                  :title="`契約已於 ${fmt(summary.confirmedTime)} 成立。`" />

        <!-- 操作列放在契約上方，手機一進頁面就看得到「直接捲到底」 -->
        <div class="d-flex justify-content-between align-items-center mb-1 gap-2">
          <span class="read-hint">{{ readToEnd ? '已閱讀至文末' : '請將契約捲動至最後一行' }}</span>
          <div class="d-flex gap-2">
            <el-button size="small" :disabled="readToEnd" @click="scrollToEnd">直接捲到底</el-button>
            <el-button size="small" @click="download(detail.id, detail.studentName)">下載</el-button>
          </div>
        </div>
        <!-- 契約在固定高度的區塊內捲動（Shadow DOM 隔離契約樣式） -->
        <div ref="docBox" class="doc-box mb-3" role="document" aria-label="補習服務契約" @scroll.passive="checkReadToEnd"></div>

        <!-- 簽署區：審閱中即可簽署，閱讀至文末後才開放勾選 -->
        <el-card v-if="summary.canSign" shadow="never">
          <template #header><b>附件三 登入簽署確認</b></template>
          <el-alert v-if="!readToEnd" type="warning" :closable="false" title="請先閱讀完整契約（捲動至文末）後再簽署。" class="mb-2" />
          <template v-else>
            <el-form label-position="top">
              <el-form-item label="簽署身分">
                <el-tag>{{ detail.signerRoleName }}</el-tag>
                <span v-if="detail.isMinor" class="hint">學生未成年，須由法定代理人簽署</span>
              </el-form-item>
              <el-form-item label="簽署人姓名">
                <el-input v-model="sign.signerName" maxlength="30" />
              </el-form-item>

              <el-form-item label="請逐項確認（不會預先勾選）">
                <div class="checks">
                  <el-checkbox v-for="item in checkItems" :key="item.key" v-model="sign.checks[item.key]" class="check-item">
                    <span class="check-text">{{ item.text }}</span>
                  </el-checkbox>
                </div>
              </el-form-item>

              <el-form-item :label="`身分確認：驗證碼將寄至 ${detail.signerEmail}`">
                <div class="code-row">
                  <el-input v-model="sign.code" maxlength="6" placeholder="6 位數驗證碼" style="max-width: 180px" />
                  <el-button :disabled="cooldown > 0" @click="sendCode">{{ cooldown > 0 ? `重新寄送（${cooldown}）` : '寄送驗證碼' }}</el-button>
                </div>
              </el-form-item>
            </el-form>
            <el-button type="primary" :disabled="!canSubmit" @click="submit">確認簽署並送出</el-button>
          </template>
        </el-card>
      </template>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, reactive, ref } from "vue";
import { ElMessage, ElMessageBox } from "element-plus";
import API from "@/apis/TPSAPI";
import { downloadBlob } from "@/plugins/downloadUtils";

// 附件三 A~D 確認項目（文字同契約範本）
const CHECK_TEXT: Record<string, string> = {
  CheckA: "我同意本次以電子文件及電子簽署辦理，並依第十八條在學生帳號「契約文件區」取得可下載保存的固定版本副本，Email另外寄送。我知道可聯繫樂光改紙本或停止後續採電子形式，停止不影響先前合法完成的行為。",
  CheckB1: "我已取得畫面所示完整契約、附件及當期方案，知悉所列至少五日審閱安排，可提問及選擇審閱期滿後開始；收受與同意時間依實際紀錄，不以本框表示放棄審閱權。",
  CheckB2: "我已核對學生及簽署人身分、科目、教師、堂數、每堂時間、金額、首堂日、使用截止日及固定／約課方式；這不是下一期自動購買或自動扣款授權。",
  CheckB3: "我已閱讀提前完成不累加剩餘日數、不免費保留未購買時段、請假限電話及官方LINE、前晚22時截止、逾時未到及緊急例外、兩期兩次調課、跨期補課及退費規則，了解法定權利仍予保留。",
  CheckB4: "我已取得個資告知，包括利用目的、類別、對象、地區、期間及行使權利方式；本確認不包含無關行銷、公開照片影片或其他目的外利用的概括同意。",
  CheckC: "我是所列學生之有權法定代理人，已確認完整契約及當期方案，依學生行為能力代為締約或同意其締約。依法須其他共同法定代理人同意者，已取得必要同意；緊急聯絡人身分本身不等於代理權。",
  CheckD: "我同意畫面所示版本及已確認附件，以本次身分確認及送出操作完成簽署；實際成立依第二條由樂光確認。",
};

const loading = ref(false);
const contracts = ref<any[]>([]);
const detail = ref<any | null>(null);
const docBox = ref<HTMLElement | null>(null);

// 閱讀完畢 = 契約區塊捲到最後一行（手動捲動或按「直接捲到底」）
const readToEnd = ref(false);
const cooldown = ref(0);
let cooldownTimer: number | undefined;

const sign = reactive<{ signerName: string; code: string; checks: Record<string, boolean> }>({ signerName: "", code: "", checks: {} });

const summary = computed(() => detail.value?.summary ?? {});
const checkItems = computed(() => (detail.value?.requiredChecks ?? []).map((k: string) => ({ key: k, text: CHECK_TEXT[k] ?? k })));
const canSubmit = computed(() =>
  !!sign.signerName.trim()
  && /^\d{6}$/.test(sign.code.trim())
  && checkItems.value.every((i: { key: string }) => sign.checks[i.key]));

const fmt = (t?: string | null) => (t ? t.replace("T", " ").slice(0, 16).replace(/-/g, "/") : "");
const statusTag = (s: number) => ({ 1: "warning", 2: "primary", 3: "success" } as Record<number, string>)[s] ?? "info";

async function loadList() {
  loading.value = true;
  try {
    const res = await API.getMyContracts();
    if (res.data.result !== 1) throw new Error(res.data.msg);
    contracts.value = res.data.content;
  } catch (e) {
    ElMessage.error((e as Error).message);
  } finally {
    loading.value = false;
  }
}

async function open(id: number) {
  loading.value = true;
  try {
    const res = await API.getMyContract(id);
    if (res.data.result !== 1) throw new Error(res.data.msg);
    detail.value = res.data.content;
    readToEnd.value = false;
    await nextTick();
    renderDocument(res.data.content.html);
    sign.signerName = res.data.content.defaultSignerName ?? "";
    sign.code = "";
    sign.checks = {};
  } catch (e) {
    ElMessage.error((e as Error).message);
  } finally {
    loading.value = false;
  }
}

function back() {
  detail.value = null;
  loadList();
}

// 契約是完整的 HTML 文件（含 <style>）；放進 Shadow DOM，避免契約樣式影響系統畫面，
// 範本中套在 body 的樣式改套在包住內容的 .doc 上
function renderDocument(html: string) {
  const box = docBox.value;
  if (!box) return;
  const parsed = new DOMParser().parseFromString(html, "text/html");
  const css = [...parsed.querySelectorAll("style")].map(s => s.textContent ?? "").join("\n").replace(/(^|[\s}])body\s*\{/g, "$1.doc {");
  const root = box.shadowRoot ?? box.attachShadow({ mode: "open" });
  root.innerHTML = `<style>${css}</style><div class="doc">${parsed.body.innerHTML}</div>`;
  box.scrollTop = 0;
  checkReadToEnd();
}

function checkReadToEnd() {
  const box = docBox.value;
  if (box && box.scrollTop + box.clientHeight >= box.scrollHeight - 24) readToEnd.value = true;
}

function scrollToEnd() {
  const box = docBox.value;
  if (!box) return;
  box.scrollTo({ top: box.scrollHeight, behavior: "smooth" });
  // 平滑捲動途中 scroll 事件可能不足以到底，結束後再確認一次
  window.setTimeout(checkReadToEnd, 800);
}

async function sendCode() {
  if (!detail.value) return;
  try {
    const res = await API.sendContractCode(detail.value.id, detail.value.signerRole);
    if (res.data.result !== 1) throw new Error(res.data.msg);
    ElMessage.success(`驗證碼已寄至 ${res.data.content.sentTo}，${res.data.content.expireMinutes} 分鐘內有效`);
    startCooldown(60);
  } catch (e) {
    ElMessage.error((e as Error).message);
  }
}

function startCooldown(seconds: number) {
  cooldown.value = seconds;
  window.clearInterval(cooldownTimer);
  cooldownTimer = window.setInterval(() => {
    cooldown.value--;
    if (cooldown.value <= 0) window.clearInterval(cooldownTimer);
  }, 1000);
}

async function submit() {
  if (!detail.value) return;
  try {
    await ElMessageBox.confirm("送出後即完成電子簽署，由樂光確認成立。確定送出？", "確認簽署並送出", { type: "warning" });
  } catch { return; }

  loading.value = true;
  try {
    const checks = Object.keys(sign.checks).filter(k => sign.checks[k]);
    const res = await API.signContract(detail.value.id, {
      signerRole: detail.value.signerRole,
      signerName: sign.signerName.trim(),
      code: sign.code.trim(),
      checks,
    });
    if (res.data.result !== 1) throw new Error(res.data.msg);
    ElMessage.success("已完成簽署，待樂光確認成立");
    await open(detail.value.id);
  } catch (e) {
    ElMessage.error((e as Error).message);
  } finally {
    loading.value = false;
  }
}

async function download(id: number, studentName: string) {
  try {
    const res = await API.downloadMyContract(id);
    downloadBlob(res, `補習服務契約_${studentName}.pdf`);
  } catch {
    ElMessage.error("下載失敗");
  }
}

onMounted(loadList);
onUnmounted(() => {
  window.clearInterval(cooldownTimer);
});
</script>

<style scoped>
/* 全站預設置中；契約與確認項目為長文字，一律靠左 */
.content-body { text-align: left; }
.contract-card { border: 1px solid #ebeef5; border-radius: 6px; padding: 12px; margin-bottom: 10px; background: #fff; }
.card-top { display: flex; justify-content: space-between; align-items: center; margin-bottom: 6px; }
.card-top .title { font-weight: 600; }
.meta { font-size: 13px; color: #606266; margin-bottom: 2px; }
.actions { margin-top: 8px; }
/* 契約固定高度、在區塊內捲動；contain 避免捲到底時帶動整頁 */
.doc-box {
  height: 65vh;
  overflow-y: auto;
  -webkit-overflow-scrolling: touch;
  overscroll-behavior: contain;
  border: 1px solid #dcdfe6;
  border-radius: 4px;
  background: #fff;
}
.read-hint { font-size: 13px; color: #909399; }
.hint { margin-left: 8px; font-size: 13px; color: #909399; }
.checks { display: flex; flex-direction: column; gap: 10px; width: 100%; }
.check-item { height: auto; align-items: flex-start; white-space: normal; margin-right: 0; }
.check-text { white-space: normal; line-height: 1.6; }
.code-row { display: flex; gap: 8px; flex-wrap: wrap; }
</style>
