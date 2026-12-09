<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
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
type Invoice = { id: string; title: string; amount: number; kind: string; status: string; invoiceNo: string | null; createdAt: string };
const invoices = ref<Invoice[]>([]);
const invoice = reactive({ title: "", taxNo: "", amount: 0, kind: "personal", orderId: "", memberId: "", remark: "" });
const issueNo = ref("");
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

async function loadInvoices() {
  const page = await api<{ items: Invoice[] }>("/admin/invoices");
  invoices.value = page.items;
}

async function requestInvoice() {
  try {
    await api("/admin/invoices", {
      method: "POST",
      body: {
        title: invoice.title,
        taxNo: invoice.taxNo || null,
        amount: invoice.amount,
        kind: invoice.kind,
        orderId: invoice.orderId || null,
        memberId: invoice.memberId || null,
        remark: invoice.remark || null
      }
    });
    ElMessage.success("已提交发票申请");
    await loadInvoices();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "申请失败");
  }
}

async function markIssued(row: Invoice) {
  try {
    await api(`/admin/invoices/${row.id}/status`, { method: "PATCH", body: { status: "issued", invoiceNo: issueNo.value } });
    ElMessage.success("已开票");
    await loadInvoices();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "更新失败");
  }
}

onMounted(async () => {
  await loadRevenue();
  await loadDaily();
  await loadInvoices();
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
    <el-form inline>
      <el-form-item label="抬头"><el-input v-model="invoice.title" /></el-form-item>
      <el-form-item label="类型">
        <el-select v-model="invoice.kind" style="width: 120px">
          <el-option label="个人" value="personal" />
          <el-option label="企业" value="company" />
        </el-select>
      </el-form-item>
      <el-form-item label="税号"><el-input v-model="invoice.taxNo" /></el-form-item>
      <el-form-item label="金额"><el-input-number v-model="invoice.amount" :min="0" :precision="2" /></el-form-item>
      <el-form-item label="订单"><el-input v-model="invoice.orderId" /></el-form-item>
      <el-button type="primary" @click="requestInvoice">申请</el-button>
    </el-form>
    <div class="toolbar">
      <el-input v-model="issueNo" placeholder="发票号码" style="width: 200px" />
    </div>
    <el-table :data="invoices">
      <el-table-column prop="title" label="抬头" />
      <el-table-column prop="amount" label="金额" />
      <el-table-column prop="status" label="状态" />
      <el-table-column prop="invoiceNo" label="发票号" />
      <el-table-column v-if="can('finance:settle')" label="操作">
        <template #default="{ row }">
          <el-button v-if="row.status === 'pending'" link type="primary" @click="markIssued(row)">标记已开</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; align-items: center; margin: 12px 0; }
h3 { margin-top: 16px; }
</style>
