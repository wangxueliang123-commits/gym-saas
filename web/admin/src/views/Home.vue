<script setup lang="ts">
import { onMounted, ref } from "vue";
import { api, can, loadSession } from "../api";

type Dashboard = { newMembers: number; checkins: number; classBookings: number; received: number; activeCards: number };

const user = loadSession()?.user;
const metrics = ref<Dashboard | null>(null);

onMounted(async () => {
  if (!can("report:view")) return;
  try {
    metrics.value = await api<Dashboard>("/admin/reports/dashboard");
  } catch {
    metrics.value = null;
  }
});
</script>

<template>
  <el-card>
    <h2>你好，{{ user?.displayName || user?.userName }}</h2>
    <p v-if="!metrics">从左侧菜单进入业务功能。当前账号可见的菜单由权限点控制。</p>
    <el-row v-else :gutter="12">
      <el-col :span="4"><el-statistic title="今日新增会员" :value="metrics.newMembers" /></el-col>
      <el-col :span="4"><el-statistic title="今日签到" :value="metrics.checkins" /></el-col>
      <el-col :span="4"><el-statistic title="今日约课" :value="metrics.classBookings" /></el-col>
      <el-col :span="4"><el-statistic title="今日收款" :value="metrics.received" /></el-col>
      <el-col :span="4"><el-statistic title="在籍卡" :value="metrics.activeCards" /></el-col>
    </el-row>
  </el-card>
</template>
