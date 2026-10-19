<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Template = { id: string; name: string; duration: number; capacity: number; level: string | null };
const rows = ref<Template[]>([]);
const dialog = ref(false);
const form = reactive({ name: "", duration: 60, capacity: 20, level: "" });

async function load() {
  rows.value = await api<Template[]>("/admin/course-templates");
}

async function create() {
  try {
    await api("/admin/course-templates", { method: "POST", body: form });
    dialog.value = false;
    ElMessage.success("课程模板已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-button v-if="can('class:edit')" type="primary" style="margin-bottom: 12px" @click="dialog = true">新建模板</el-button>
    <el-table :data="rows">
      <el-table-column prop="name" label="名称" />
      <el-table-column prop="duration" label="时长（分钟）" />
      <el-table-column prop="capacity" label="容量" />
      <el-table-column prop="level" label="难度" />
    </el-table>
  </el-card>
  <el-dialog v-model="dialog" title="新建课程模板" width="460px">
    <el-form label-width="110px">
      <el-form-item label="名称"><el-input v-model="form.name" /></el-form-item>
      <el-form-item label="时长（分钟）"><el-input-number v-model="form.duration" :min="1" /></el-form-item>
      <el-form-item label="容量"><el-input-number v-model="form.capacity" :min="1" /></el-form-item>
      <el-form-item label="难度"><el-input v-model="form.level" placeholder="初级 / 中级 / 高级" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>
</template>
