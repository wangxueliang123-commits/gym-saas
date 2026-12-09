<script setup lang="ts">
import { onMounted, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Row = { id: string; memberId: string; method: string; checkinAt: string; checkoutAt: string | null };
type Exit = { id: string; memberId: string; memberName: string; method: string; checkinAt: string; checkoutAt: string };

const live = ref(0);
const rows = ref<Row[]>([]);
const exits = ref<Exit[]>([]);

async function load() {
  live.value = (await api<{ inGym: number }>("/admin/checkins/stats/live")).inGym;
  rows.value = (await api<{ items: Row[] }>("/admin/checkins")).items;
  exits.value = (await api<{ items: Exit[] }>("/admin/checkins/exits")).items;
}

async function checkout(row: Row) {
  try {
    await api(`/admin/checkins/${row.id}/checkout`, { method: "POST" });
    ElMessage.success("已离场");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "离场失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>
      <div class="header">
        <span>当前在场 {{ live }} 人</span>
        <el-button @click="load">刷新</el-button>
      </div>
    </template>
    <el-table :data="rows">
      <el-table-column prop="memberId" label="会员" />
      <el-table-column prop="method" label="方式" />
      <el-table-column label="入场"><template #default="{ row }">{{ formatBeijing(row.checkinAt) }}</template></el-table-column>
      <el-table-column label="离场"><template #default="{ row }">{{ formatBeijing(row.checkoutAt) }}</template></el-table-column>
      <el-table-column v-if="can('checkin:create')" label="操作">
        <template #default="{ row }">
          <el-button v-if="!row.checkoutAt" link type="primary" @click="checkout(row)">离场</el-button>
        </template>
      </el-table-column>
    </el-table>
    <h3>离场记录</h3>
    <el-table :data="exits">
      <el-table-column prop="memberName" label="会员" />
      <el-table-column prop="method" label="方式" />
      <el-table-column label="入场"><template #default="{ row }">{{ formatBeijing(row.checkinAt) }}</template></el-table-column>
      <el-table-column label="离场"><template #default="{ row }">{{ formatBeijing(row.checkoutAt) }}</template></el-table-column>
    </el-table>
  </el-card>
</template>

<style scoped>
.header { display: flex; justify-content: space-between; align-items: center; }
h3 { margin-top: 20px; }
</style>
