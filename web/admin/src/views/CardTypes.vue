<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type CardType = { id: string; name: string; kind: string; price: number; times: number | null; validDays: number; leaveDays: number; status: string };
const kinds: Record<string, string> = { times: "次卡", period: "期限卡", stored_value: "储值卡", pt: "私教课包" };
const rows = ref<CardType[]>([]);
const dialog = ref(false);
const form = reactive({ name: "", kind: "times", price: 100, times: 10, validDays: 30, leaveDays: 0, sharedAcrossStores: false });

async function load() {
  rows.value = await api<CardType[]>("/admin/card-types");
}

async function create() {
  try {
    await api("/admin/card-types", { method: "POST", body: form });
    dialog.value = false;
    ElMessage.success("卡种已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function toggle(row: CardType) {
  await api(`/admin/card-types/${row.id}/status`, { method: "PATCH", body: { status: row.status === "active" ? "inactive" : "active" } });
  await load();
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-button v-if="can('card:create')" type="primary" style="margin-bottom: 12px" @click="dialog = true">新建卡种</el-button>
    <el-table :data="rows">
      <el-table-column prop="name" label="名称" />
      <el-table-column label="类型"><template #default="{ row }">{{ kinds[row.kind] || row.kind }}</template></el-table-column>
      <el-table-column prop="price" label="售价" />
      <el-table-column prop="times" label="次数" />
      <el-table-column prop="validDays" label="有效天数" />
      <el-table-column prop="leaveDays" label="可请假天数" />
      <el-table-column label="状态"><template #default="{ row }">{{ row.status === "active" ? "上架" : "下架" }}</template></el-table-column>
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('card:edit')" link type="primary" @click="toggle(row)">{{ row.status === "active" ? "下架" : "上架" }}</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>
  <el-dialog v-model="dialog" title="新建卡种" width="480px">
    <el-form label-width="110px">
      <el-form-item label="名称"><el-input v-model="form.name" /></el-form-item>
      <el-form-item label="类型">
        <el-select v-model="form.kind">
          <el-option v-for="(label, value) in kinds" :key="value" :label="label" :value="value" />
        </el-select>
      </el-form-item>
      <el-form-item label="售价"><el-input-number v-model="form.price" :min="0" /></el-form-item>
      <el-form-item label="次数"><el-input-number v-model="form.times" :min="0" /></el-form-item>
      <el-form-item label="有效天数"><el-input-number v-model="form.validDays" :min="0" /></el-form-item>
      <el-form-item label="可请假天数"><el-input-number v-model="form.leaveDays" :min="0" /></el-form-item>
      <el-form-item label="全店可用"><el-switch v-model="form.sharedAcrossStores" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>
</template>
