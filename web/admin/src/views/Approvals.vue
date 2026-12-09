<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Row = { id: string; memberCardId: string; opType: string; amount: number; status: string; reason: string | null; createdAt: string };
const rows = ref<Row[]>([]);
const form = reactive({ memberCardId: "", opType: "refund", amount: 0, reason: "" });

async function load() {
  rows.value = await api<Row[]>("/admin/card-approvals");
}

async function create() {
  try {
    await api("/admin/card-approvals", { method: "POST", body: { ...form, payload: null } });
    ElMessage.success("已提交审批");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "提交失败");
  }
}

async function decide(row: Row, approve: boolean) {
  try {
    await api(`/admin/card-approvals/${row.id}/${approve ? "approve" : "reject"}`, { method: "POST", body: { reason: approve ? "同意" : "驳回" } });
    ElMessage.success(approve ? "已通过，请再执行对应卡务操作" : "已驳回");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "处理失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>卡务审批</template>
    <p>审批只记录决定。通过后，请到持卡详情执行续卡、退卡等操作。</p>
    <el-form v-if="can('card:edit')" inline>
      <el-form-item label="持卡 ID"><el-input v-model="form.memberCardId" /></el-form-item>
      <el-form-item label="类型">
        <el-select v-model="form.opType" style="width: 140px">
          <el-option v-for="item in ['open', 'renew', 'upgrade', 'transfer', 'leave', 'extend', 'refund']" :key="item" :label="item" :value="item" />
        </el-select>
      </el-form-item>
      <el-form-item label="金额"><el-input-number v-model="form.amount" :min="0" /></el-form-item>
      <el-form-item label="原因"><el-input v-model="form.reason" /></el-form-item>
      <el-button type="primary" @click="create">提交</el-button>
    </el-form>
    <el-table :data="rows">
      <el-table-column prop="memberCardId" label="持卡" />
      <el-table-column prop="opType" label="类型" />
      <el-table-column prop="amount" label="金额" />
      <el-table-column prop="status" label="状态" />
      <el-table-column prop="reason" label="说明" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatBeijing(row.createdAt) }}</template></el-table-column>
      <el-table-column v-if="can('card:edit')" label="操作">
        <template #default="{ row }">
          <template v-if="row.status === 'pending'">
            <el-button link type="primary" @click="decide(row, true)">通过</el-button>
            <el-button link type="danger" @click="decide(row, false)">驳回</el-button>
          </template>
        </template>
      </el-table-column>
    </el-table>
  </el-card>
</template>
