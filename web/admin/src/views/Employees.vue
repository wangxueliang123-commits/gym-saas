<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, beijingToIso, can, formatBeijing } from "../api";

type Employee = {
  id: string; userId: string; userName: string; displayName: string | null; position: string | null;
  hireDate: string | null; baseSalary: number; status: string; roleId: string | null; roleName: string | null;
};
type Role = { id: string; code: string; name: string };

const rows = ref<Employee[]>([]);
const roles = ref<Role[]>([]);
const dialog = ref(false);
const editing = ref(false);
const form = reactive({
  id: "", userName: "", displayName: "", password: "", position: "", hireDate: "", baseSalary: 0, roleId: "", status: "active"
});

async function load() {
  rows.value = await api<Employee[]>("/admin/employees");
  if (can("role:view")) roles.value = await api<Role[]>("/admin/roles");
}

function openCreate() {
  editing.value = false;
  Object.assign(form, { id: "", userName: "", displayName: "", password: "", position: "", hireDate: "", baseSalary: 0, roleId: roles.value[0]?.id ?? "", status: "active" });
  dialog.value = true;
}

function openEdit(row: Employee) {
  editing.value = true;
  Object.assign(form, {
    id: row.id,
    userName: row.userName,
    displayName: row.displayName ?? "",
    password: "",
    position: row.position ?? "",
    hireDate: formatBeijing(row.hireDate, false),
    baseSalary: row.baseSalary,
    roleId: row.roleId ?? "",
    status: row.status
  });
  dialog.value = true;
}

async function save() {
  try {
    if (editing.value) {
      await api(`/admin/employees/${form.id}`, {
        method: "PUT",
        body: {
          displayName: form.displayName,
          position: form.position,
          hireDate: form.hireDate ? beijingToIso(form.hireDate) : null,
          baseSalary: form.baseSalary,
          roleId: form.roleId,
          status: form.status
        }
      });
    } else {
      await api("/admin/employees", {
        method: "POST",
        body: {
          userName: form.userName,
          displayName: form.displayName,
          password: form.password,
          position: form.position,
          hireDate: form.hireDate ? beijingToIso(form.hireDate) : null,
          baseSalary: form.baseSalary,
          roleId: form.roleId
        }
      });
    }
    dialog.value = false;
    ElMessage.success("员工已保存");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-button v-if="can('staff:edit')" type="primary" style="margin-bottom: 12px" @click="openCreate">新建员工</el-button>
    <el-table :data="rows">
      <el-table-column prop="userName" label="用户名" />
      <el-table-column prop="displayName" label="姓名" />
      <el-table-column prop="position" label="岗位" />
      <el-table-column prop="roleName" label="角色" />
      <el-table-column prop="baseSalary" label="底薪" />
      <el-table-column label="状态"><template #default="{ row }">{{ row.status === "active" ? "在职" : "停用" }}</template></el-table-column>
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('staff:edit')" link type="primary" @click="openEdit(row)">编辑</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" :title="editing ? '编辑员工' : '新建员工'" width="480px">
    <el-form label-width="80px">
      <el-form-item v-if="!editing" label="用户名"><el-input v-model="form.userName" /></el-form-item>
      <el-form-item v-else label="用户名"><el-input :model-value="form.userName" disabled /></el-form-item>
      <el-form-item label="姓名"><el-input v-model="form.displayName" /></el-form-item>
      <el-form-item v-if="!editing" label="密码"><el-input v-model="form.password" type="password" show-password /></el-form-item>
      <el-form-item label="岗位"><el-input v-model="form.position" /></el-form-item>
      <el-form-item label="入职"><el-date-picker v-model="form.hireDate" type="date" value-format="YYYY-MM-DD" /></el-form-item>
      <el-form-item label="底薪"><el-input-number v-model="form.baseSalary" :min="0" /></el-form-item>
      <el-form-item label="角色">
        <el-select v-model="form.roleId" style="width: 100%">
          <el-option v-for="role in roles" :key="role.id" :label="role.name" :value="role.id" />
        </el-select>
      </el-form-item>
      <el-form-item v-if="editing" label="状态">
        <el-select v-model="form.status" style="width: 100%">
          <el-option label="在职" value="active" />
          <el-option label="停用" value="disabled" />
        </el-select>
      </el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="save">保存</el-button></template>
  </el-dialog>
</template>
