<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRouter } from "vue-router";
import { api } from "../api";

type Order = {
  id: string; orderNo: string; memberName: string | null; orderType: string;
  totalAmount: number; paidAmount: number; refundedAmount: number; status: string; createdAt: string;
};
const statusText: Record<string, string> = { pending: "待支付", paid: "已支付", refunded: "已退款" };
const typeText: Record<string, string> = { card: "售卡", card_renew: "续卡", card_upgrade: "升级", retail: "零售" };
const router = useRouter();
const rows = ref<Order[]>([]);
const total = ref(0);
const query = reactive({ keyword: "", status: "", page: 1, pageSize: 20 });

async function load() {
  const data = await api<{ items: Order[]; total: number }>(
    `/admin/orders?keyword=${encodeURIComponent(query.keyword)}&status=${query.status}&page=${query.page}&pageSize=${query.pageSize}`
  );
  rows.value = data.items;
  total.value = data.total;
}

onMounted(load);
</script>

<template>
  <el-card>
    <div class="toolbar">
      <el-input v-model="query.keyword" placeholder="订单号 / 会员" clearable style="width: 220px" @keyup.enter="load" />
      <el-select v-model="query.status" placeholder="状态" clearable style="width: 140px" @change="load">
        <el-option v-for="(label, value) in statusText" :key="value" :label="label" :value="value" />
      </el-select>
      <el-button type="primary" @click="load">查询</el-button>
    </div>
    <el-table :data="rows" @row-click="(row: Order) => router.push(`/orders/${row.id}`)">
      <el-table-column prop="orderNo" label="订单号" />
      <el-table-column prop="memberName" label="会员" />
      <el-table-column label="类型"><template #default="{ row }">{{ typeText[row.orderType] || row.orderType }}</template></el-table-column>
      <el-table-column prop="totalAmount" label="应收" />
      <el-table-column prop="paidAmount" label="已收" />
      <el-table-column prop="refundedAmount" label="已退" />
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
    </el-table>
    <el-pagination layout="total, prev, pager, next" :total="total" :page-size="query.pageSize" :current-page="query.page" @current-change="(page: number) => { query.page = page; load(); }" />
  </el-card>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; margin-bottom: 12px; }
</style>
