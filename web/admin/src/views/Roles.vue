<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Permission = { id: string; code: string; name: string };
type Role = { id: string; code: string; name: string; permissionCodes: string[] };

const rows = ref<Role[]>([]);
const catalog = ref<Permission[]>([]);
const createOpen = ref(false);
const permOpen = ref(false);
const form = reactive({ code: "", name: "" });
const editing = reactive({ id: "", name: "", codes: [] as string[] });

async function load() {
  rows.value = await api<Role[]>("/admin/roles");
  catalog.value = await api<Permission[]>("/admin/permissions");
}

async function create() {
  try {
    await api("/admin/roles", { method: "POST", body: { code: form.code, name: form.name } });
    createOpen.value = false;
    form.code = "";
    form.name = "";
    ElMessage.success("角色已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

function openPerm(row: Role) {
  editing.id = row.id;
  editing.name = row.name;
  editing.codes = [...row.permissionCodes];
  permOpen.value = true;
}

async function savePerm() {
  try {
    await api(`/admin/roles/${editing.id}/permissions`, { method: "PUT", body: { permissionCodes: editing.codes } });
    permOpen.value = false;
    ElMessage.success("权限已保存，重新登录后生效");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-alert title="修改权限后，相关账号需要重新登录才会拿到新的权限点。" type="info" show-icon :closable="false" style="margin-bottom: 12px" />
    <el-button v-if="can('role:edit')" type="primary" style="margin-bottom: 12px" @click="createOpen = true">新建角色</el-button>
    <el-table :data="rows">
      <el-table-column prop="code" label="编码" width="140" />
      <el-table-column prop="name" label="名称" width="120" />
      <el-table-column label="权限点">
        <template #default="{ row }">{{ row.permissionCodes.length }} 项</template>
      </el-table-column>
      <el-table-column label="操作" width="120">
        <template #default="{ row }">
          <el-button v-if="can('role:edit')" link type="primary" @click="openPerm(row)">权限</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="createOpen" title="新建角色" width="420px">
    <el-form label-width="80px">
      <el-form-item label="编码"><el-input v-model="form.code" /></el-form-item>
      <el-form-item label="名称"><el-input v-model="form.name" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="permOpen" :title="`${editing.name} 的权限`" width="640px">
    <el-checkbox-group v-model="editing.codes">
      <el-checkbox v-for="item in catalog" :key="item.code" :value="item.code" style="width: 180px; margin-bottom: 8px">{{ item.name }}</el-checkbox>
    </el-checkbox-group>
    <template #footer><el-button type="primary" @click="savePerm">保存</el-button></template>
  </el-dialog>
</template>
