<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRoute } from "vue-router";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Payment = { id: string; channel: string; amount: number; paidAt: string | null; status: string };
type Refund = { id: string; amount: number; reason: string | null; status: string; createdAt: string };
type Item = { id: string; itemType: string; qty: number; price: number; amount: number };
type Order = { id: string; orderNo: string; memberName: string | null; status: string; totalAmount: number; discountAmount: number; paidAmount: number; refundedAmount: number };
type Detail = { order: Order; items: Item[]; payments: Payment[]; refunds: Refund[] };

const channels: Record<string, string> = { wechat: "微信", alipay: "支付宝", cash: "现金", pos: "POS", balance: "储值余额" };
const statusText: Record<string, string> = { pending: "待支付", paid: "已支付", refunded: "已退款" };
const route = useRoute();
const detail = ref<Detail | null>(null);
const payOpen = ref(false);
const lines = ref([{ channel: "cash", amount: 0 }, { channel: "wechat", amount: 0 }]);
const refund = reactive({ amount: 0, reason: "", paymentId: "" });

async function load() {
  detail.value = await api<Detail>(`/admin/orders/${route.params.id}`);
}

async function pay() {
  try {
    await api(`/admin/orders/${route.params.id}/pay`, {
      method: "POST",
      idempotent: true,
      body: { payments: lines.value.filter((line) => line.amount > 0) }
    });
    payOpen.value = false;
    ElMessage.success("收款已入账");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "收款失败");
  }
}

async function submitRefund() {
  try {
    await api(`/admin/orders/${route.params.id}/refunds`, {
      method: "POST",
      idempotent: true,
      body: { amount: refund.amount, reason: refund.reason, paymentId: refund.paymentId || null }
    });
    ElMessage.success("退款已记录");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "退款失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card v-if="detail">
    <template #header>
      <div class="header">
        <span>{{ detail.order.orderNo }} · {{ statusText[detail.order.status] || detail.order.status }}</span>
        <el-button v-if="can('order:pay') && detail.order.status === 'pending'" type="primary" @click="payOpen = true">补充收款</el-button>
      </div>
    </template>
    <el-descriptions :column="2" border>
      <el-descriptions-item label="会员">{{ detail.order.memberName }}</el-descriptions-item>
      <el-descriptions-item label="应收">{{ detail.order.totalAmount }}</el-descriptions-item>
      <el-descriptions-item label="优惠">{{ detail.order.discountAmount }}</el-descriptions-item>
      <el-descriptions-item label="已收">{{ detail.order.paidAmount }}</el-descriptions-item>
      <el-descriptions-item label="已退">{{ detail.order.refundedAmount }}</el-descriptions-item>
    </el-descriptions>

    <h3>明细</h3>
    <el-table :data="detail.items">
      <el-table-column prop="itemType" label="项目" />
      <el-table-column prop="qty" label="数量" />
      <el-table-column prop="price" label="单价" />
      <el-table-column prop="amount" label="金额" />
    </el-table>

    <h3>支付</h3>
    <el-table :data="detail.payments">
      <el-table-column label="渠道"><template #default="{ row }">{{ channels[row.channel] || row.channel }}</template></el-table-column>
      <el-table-column prop="amount" label="金额" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatBeijing(row.paidAt) }}</template></el-table-column>
    </el-table>

    <h3>退款</h3>
    <el-form v-if="can('order:refund') && detail.order.status === 'paid'" inline>
      <el-form-item label="金额"><el-input-number v-model="refund.amount" :min="0" /></el-form-item>
      <el-form-item label="对应支付">
        <el-select v-model="refund.paymentId" clearable placeholder="整单" style="width: 180px">
          <el-option v-for="item in detail.payments" :key="item.id" :label="`${channels[item.channel] || item.channel} ${item.amount}`" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="原因"><el-input v-model="refund.reason" /></el-form-item>
      <el-button type="danger" @click="submitRefund">退款</el-button>
    </el-form>
    <p class="hint">订单退款只记录退款流水。退卡请在持卡详情操作。</p>
    <el-table :data="detail.refunds">
      <el-table-column prop="amount" label="金额" />
      <el-table-column prop="reason" label="原因" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatBeijing(row.createdAt) }}</template></el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="payOpen" title="补充收款" width="460px">
    <div v-for="(line, index) in lines" :key="index" class="pay-line">
      <el-select v-model="line.channel" style="width: 140px">
        <el-option v-for="(label, value) in channels" :key="value" :label="label" :value="value" />
      </el-select>
      <el-input-number v-model="line.amount" :min="0" />
    </div>
    <template #footer><el-button type="primary" @click="pay">确认收款</el-button></template>
  </el-dialog>
</template>

<style scoped>
.header { display: flex; justify-content: space-between; align-items: center; }
.pay-line { display: flex; gap: 8px; margin-bottom: 8px; }
.hint { color: #667; font-size: 13px; }
h3 { margin-top: 20px; }
</style>
