<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Row = { id: string; deviceId: string | null; kind: string; title: string; content: string | null; status: string; reportedAt: string; finishedAt: string | null };
const rows = ref<Row[]>([]);
const form = reactive({ deviceId: "", kind: "repair", title: "", content: "" });

async function load() {
  rows.value = await api<Row[]>("/admin/maintenance");
}

async function create() {
  try {
    await api("/admin/maintenance", { method: "POST", body: { ...form, deviceId: form.deviceId || null } });
    ElMessage.success("已报修");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "提交失败");
  }
}

async function update(row: Row, status: string) {
  await api(`/admin/maintenance/${row.id}/status`, { method: "PATCH", body: { status } });
  await load();
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>设备报修和保养</template>
    <el-form v-if="can('device:edit')" inline>
      <el-input v-model="form.deviceId" placeholder="设备 ID，可空" style="width: 160px" />
      <el-select v-model="form.kind" style="width: 120px">
        <el-option label="报修" value="repair" />
        <el-option label="保养" value="maintain" />
      </el-select>
      <el-input v-model="form.title" placeholder="标题" style="width: 180px" />
      <el-input v-model="form.content" placeholder="说明" style="width: 220px" />
      <el-button type="primary" @click="create">提交</el-button>
    </el-form>
    <el-table :data="rows">
      <el-table-column prop="title" label="标题" />
      <el-table-column prop="kind" label="类型" />
      <el-table-column prop="deviceId" label="设备" />
      <el-table-column prop="status" label="状态" />
      <el-table-column prop="content" label="说明" />
      <el-table-column label="报修时间"><template #default="{ row }">{{ formatBeijing(row.reportedAt) }}</template></el-table-column>
      <el-table-column v-if="can('device:edit')" label="操作">
        <template #default="{ row }">
          <el-button v-if="row.status === 'open'" link @click="update(row, 'doing')">处理中</el-button>
          <el-button v-if="row.status !== 'done'" link type="primary" @click="update(row, 'done')">完成</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>
</template>
