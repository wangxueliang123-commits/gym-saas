<script setup lang="ts">
import { reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Ledger = { id: string; memberName: string; change: number; reason: string | null; balance: number; createdAt: string };

const memberId = ref("");
const rows = ref<Ledger[]>([]);
const dialog = ref(false);
const form = reactive({ change: 1, reason: "" });

function formatTime(value: string) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString("zh-CN", { hour12: false, timeZone: "Asia/Shanghai" });
}

async function load() {
  try {
    rows.value = await api<Ledger[]>(`/admin/points/ledgers${memberId.value ? `?memberId=${memberId.value}` : ""}`);
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "加载失败");
  }
}

async function adjust() {
  try {
    await api("/admin/points/adjust", { method: "POST", body: { memberId: memberId.value, change: form.change, reason: form.reason } });
    dialog.value = false;
    ElMessage.success("积分已调整");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "调整失败");
  }
}
</script>

<template>
  <el-card>
    <div class="toolbar">
      <el-input v-model="memberId" placeholder="会员 ID，留空查看最近流水" style="width: 280px" />
      <el-button type="primary" @click="load">查询</el-button>
      <el-button v-if="can('point:adjust')" @click="dialog = true">调整积分</el-button>
    </div>
    <el-table :data="rows">
      <el-table-column prop="memberName" label="会员" />
      <el-table-column prop="change" label="变动" />
      <el-table-column prop="reason" label="原因" />
      <el-table-column prop="balance" label="余额" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatTime(row.createdAt) }}</template></el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" title="调整积分" width="420px">
    <el-form label-width="80px">
      <el-form-item label="变动"><el-input-number v-model="form.change" /></el-form-item>
      <el-form-item label="原因"><el-input v-model="form.reason" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="adjust">保存</el-button></template>
  </el-dialog>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; margin-bottom: 12px; }
</style>
