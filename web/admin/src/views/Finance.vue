<script setup lang="ts">
import { onMounted, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Channel = { channel: string; amount: number };
type Source = { sourceType: string; amount: number };
type Kind = { kind: string; deferred: number; recognized: number };
type Revenue = { received: number; refunded: number; netReceived: number; recognized: number; byChannel: Channel[]; bySource: Source[] };
type Deferred = { deferred: number; recognized: number; byKind: Kind[] };
type Daily = { date: string; orderCount: number; received: number; refunded: number; net: number; recognized: number; submitted: boolean; note: string | null; channels: Channel[] };

const channels: Record<string, string> = { wechat: "微信", alipay: "支付宝", cash: "现金", pos: "POS", balance: "储值余额" };
const kinds: Record<string, string> = { times: "次卡", period: "期限卡", stored_value: "储值卡", pt: "私教课包" };
const sources: Record<string, string> = { class: "团课", noshow: "爽约", pt: "私教" };
const range = ref<[string, string] | null>(null);
const day = ref(today());
const note = ref("");
const revenue = ref<Revenue | null>(null);
const deferred = ref<Deferred | null>(null);
const daily = ref<Daily | null>(null);

function today() {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Shanghai" }).format(new Date());
}

async function loadRevenue() {
  const from = range.value?.[0] ?? "";
  const to = range.value?.[1] ?? "";
  revenue.value = await api<Revenue>(`/admin/finance/revenue?from=${from}&to=${to}`);
  deferred.value = await api<Deferred>("/admin/finance/deferred-revenue");
}

async function loadDaily() {
  daily.value = await api<Daily>(`/admin/settlements/daily?date=${day.value}`);
  note.value = daily.value.note ?? "";
}

async function submitDaily() {
  try {
    daily.value = await api<Daily>("/admin/settlements/daily", { method: "POST", body: { date: day.value, note: note.value } });
    ElMessage.success("日结已提交");
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "提交失败");
  }
}

async function requestInvoice() {
  try {
    await api("/admin/invoices", { method: "POST", body: {} });
  } catch (error) {
    ElMessage.warning(error instanceof Error ? error.message : "发票申请将在后续版本支持");
  }
}

onMounted(async () => {
  await loadRevenue();
  await loadDaily();
});
</script>

<template>
  <el-card>
    <template #header>营收</template>
    <el-date-picker v-model="range" type="daterange" value-format="YYYY-MM-DD" start-placeholder="开始" end-placeholder="结束" @change="loadRevenue" />
    <el-descriptions v-if="revenue" :column="4" border style="margin-top: 12px">
      <el-descriptions-item label="收款">{{ revenue.received }}</el-descriptions-item>
      <el-descriptions-item label="退款">{{ revenue.refunded }}</el-descriptions-item>
      <el-descriptions-item label="净收款">{{ revenue.netReceived }}</el-descriptions-item>
      <el-descriptions-item label="已确认收入">{{ revenue.recognized }}</el-descriptions-item>
    </el-descriptions>
    <h3>按渠道</h3>
    <el-table :data="revenue?.byChannel ?? []">
      <el-table-column label="渠道"><template #default="{ row }">{{ channels[row.channel] || row.channel }}</template></el-table-column>
      <el-table-column prop="amount" label="金额" />
    </el-table>
    <h3>按确认来源</h3>
    <el-table :data="revenue?.bySource ?? []">
      <el-table-column label="来源"><template #default="{ row }">{{ sources[row.sourceType] || row.sourceType }}</template></el-table-column>
      <el-table-column prop="amount" label="金额" />
    </el-table>
  </el-card>

  <el-card style="margin-top: 16px">
    <template #header>预收款与收入确认</template>
    <el-descriptions v-if="deferred" :column="2" border>
      <el-descriptions-item label="预收余额">{{ deferred.deferred }}</el-descriptions-item>
      <el-descriptions-item label="累计已确认">{{ deferred.recognized }}</el-descriptions-item>
    </el-descriptions>
    <el-table :data="deferred?.byKind ?? []" style="margin-top: 12px">
      <el-table-column label="卡种"><template #default="{ row }">{{ kinds[row.kind] || row.kind }}</template></el-table-column>
      <el-table-column prop="deferred" label="预收余额" />
      <el-table-column prop="recognized" label="已确认" />
    </el-table>
  </el-card>

  <el-card style="margin-top: 16px">
    <template #header>日结</template>
    <div class="toolbar">
      <el-date-picker v-model="day" type="date" value-format="YYYY-MM-DD" @change="loadDaily" />
      <el-tag v-if="daily">{{ daily.submitted ? "已提交" : "未提交" }}</el-tag>
    </div>
    <el-descriptions v-if="daily" :column="3" border>
      <el-descriptions-item label="订单数">{{ daily.orderCount }}</el-descriptions-item>
      <el-descriptions-item label="收款">{{ daily.received }}</el-descriptions-item>
      <el-descriptions-item label="退款">{{ daily.refunded }}</el-descriptions-item>
      <el-descriptions-item label="净额">{{ daily.net }}</el-descriptions-item>
      <el-descriptions-item label="确认收入">{{ daily.recognized }}</el-descriptions-item>
    </el-descriptions>
    <div v-if="can('finance:settle')" class="toolbar">
      <el-input v-model="note" placeholder="交接备注" style="width: 280px" />
      <el-button type="primary" :disabled="daily?.submitted" @click="submitDaily">提交日结</el-button>
    </div>
  </el-card>

  <el-card style="margin-top: 16px">
    <template #header>发票</template>
    <p>发票申请尚未开通，提交后会提示后续版本支持。</p>
    <el-button @click="requestInvoice">申请发票</el-button>
  </el-card>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; align-items: center; margin: 12px 0; }
h3 { margin-top: 16px; }
</style>
