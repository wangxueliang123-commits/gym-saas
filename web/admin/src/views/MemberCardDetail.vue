<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRoute } from "vue-router";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Card = { id: string; memberId: string; cardTypeName: string | null; cardNo: string; kind: string | null; status: string; remainTimes: number | null; balance: number; endAt: string | null };
type Op = { id: string; opType: string; amount: number; createdAt: string };
type Detail = { card: Card; operations: Op[] };
type CardType = { id: string; name: string; price: number; status: string };

const route = useRoute();
const detail = ref<Detail | null>(null);
const types = ref<CardType[]>([]);
const opText: Record<string, string> = { open: "开卡", renew: "续卡", upgrade: "升级", transfer: "转让", leave: "请假", resume: "销假", extend: "延期", refund: "退卡" };
const renew = reactive({ channel: "cash", amount: 0 });
const upgrade = reactive({ cardTypeId: "", channel: "cash", amount: 0 });
const transferId = ref("");
const leaveDays = ref(1);
const extendDays = ref(1);
const refundReason = ref("");
const preview = ref("");

async function load() {
  detail.value = await api<Detail>(`/admin/member-cards/${route.params.id}`);
  types.value = await api<CardType[]>("/admin/card-types");
}

async function act(path: string, body?: unknown) {
  try {
    await api(`/admin/member-cards/${route.params.id}/${path}`, { method: "POST", body, idempotent: true });
    ElMessage.success("操作已完成");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "操作失败");
  }
}

async function showPreview() {
  const data = await api<{ amount: number }>(`/admin/member-cards/${route.params.id}/refund/preview`, { method: "POST", idempotent: true });
  preview.value = `可退 ${data.amount} 元`;
}

onMounted(load);
</script>

<template>
  <el-card v-if="detail">
    <el-descriptions :column="2" border title="持卡详情">
      <el-descriptions-item label="卡号">{{ detail.card.cardNo }}</el-descriptions-item>
      <el-descriptions-item label="卡种">{{ detail.card.cardTypeName }}</el-descriptions-item>
      <el-descriptions-item label="状态">{{ detail.card.status }}</el-descriptions-item>
      <el-descriptions-item label="剩余次数">{{ detail.card.remainTimes }}</el-descriptions-item>
      <el-descriptions-item label="余额">{{ detail.card.balance }}</el-descriptions-item>
      <el-descriptions-item label="到期">{{ formatBeijing(detail.card.endAt) }}</el-descriptions-item>
    </el-descriptions>

    <div v-if="can('card:edit')" class="actions">
      <el-input-number v-model="renew.amount" :min="0" />
      <el-button @click="act('renew', { payments: [{ channel: renew.channel, amount: renew.amount }] })">续卡</el-button>
      <el-select v-model="upgrade.cardTypeId" placeholder="升级卡种" style="width: 160px">
        <el-option v-for="type in types" :key="type.id" :label="type.name" :value="type.id" />
      </el-select>
      <el-input-number v-model="upgrade.amount" :min="0" />
      <el-button @click="act('upgrade', { cardTypeId: upgrade.cardTypeId, payments: upgrade.amount > 0 ? [{ channel: upgrade.channel, amount: upgrade.amount }] : [] })">升级</el-button>
      <el-input v-model="transferId" placeholder="接收会员 ID" style="width: 180px" />
      <el-button @click="act('transfer', { targetMemberId: transferId })">转让</el-button>
      <el-input-number v-model="leaveDays" :min="1" />
      <el-button @click="act('leave', { days: leaveDays })">请假</el-button>
      <el-button @click="act('resume')">销假</el-button>
      <el-input-number v-model="extendDays" :min="1" />
      <el-button @click="act('extend', { days: extendDays, reason: '延期' })">延期</el-button>
    </div>
    <div v-if="can('card:refund')" class="actions">
      <el-button @click="showPreview">退卡试算</el-button>
      <span>{{ preview }}</span>
      <el-input v-model="refundReason" placeholder="退卡原因" style="width: 200px" />
      <el-button type="danger" @click="act('refund', { reason: refundReason })">退卡</el-button>
    </div>

    <h3>卡务流水</h3>
    <el-table :data="detail.operations">
      <el-table-column label="操作"><template #default="{ row }">{{ opText[row.opType] || row.opType }}</template></el-table-column>
      <el-table-column prop="amount" label="金额" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatBeijing(row.createdAt) }}</template></el-table-column>
    </el-table>
  </el-card>
</template>

<style scoped>
.actions { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 16px; align-items: center; }
</style>
