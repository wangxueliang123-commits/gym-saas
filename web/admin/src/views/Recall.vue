<script setup lang="ts">
import { ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Row = { id: string; name: string; phone: string; lastCheckinAt: string | null; idleDays: number };
const days = ref(30);
const rows = ref<Row[]>([]);
const selected = ref<Row[]>([]);
const content = ref("好久不见，欢迎回店锻炼。");

async function load() {
  rows.value = await api<Row[]>(`/admin/members/dormant?days=${days.value}`);
}

function onSelect(value: Row[]) {
  selected.value = value;
}

async function send() {
  try {
    const result = await api<{ sent: number; failed: number }>("/admin/members/recall", {
      method: "POST",
      body: { memberIds: selected.value.map((item) => item.id), content: content.value }
    });
    ElMessage.success(`已发送 ${result.sent} 条，失败 ${result.failed} 条`);
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "发送失败");
  }
}
</script>

<template>
  <el-card>
    <template #header>沉睡会员召回</template>
    <div class="toolbar">
      <el-input-number v-model="days" :min="1" />
      <el-button @click="load">查询未到店会员</el-button>
    </div>
    <el-table :data="rows" @selection-change="onSelect">
      <el-table-column v-if="can('message:send')" type="selection" width="48" />
      <el-table-column prop="name" label="姓名" />
      <el-table-column prop="phone" label="手机号" />
      <el-table-column prop="idleDays" label="未到店天数" />
      <el-table-column label="最近到店"><template #default="{ row }">{{ formatBeijing(row.lastCheckinAt) }}</template></el-table-column>
    </el-table>
    <div v-if="can('message:send')" class="toolbar">
      <el-input v-model="content" style="width: 360px" />
      <el-button type="primary" :disabled="selected.length === 0" @click="send">发送短信</el-button>
    </div>
  </el-card>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; margin: 12px 0; }
</style>
