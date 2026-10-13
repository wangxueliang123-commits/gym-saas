<script setup lang="ts">
import { onMounted, reactive } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

const store = reactive({ name: "", address: "", phone: "", businessHours: "" });
const tenant = reactive({ name: "", contactPhone: "", plan: "", expireAt: "" });
const rules = reactive({ cancelLeadHours: 2, checkinLeadMinutes: 30, keepTimesOnNoShow: true, leaveMaxDays: 30 });

async function load() {
  const storeBody = await api<typeof store>("/admin/settings/store");
  Object.assign(store, storeBody);
  const tenantBody = await api<{ name: string; contactPhone: string | null; plan: string; expireAt: string | null }>("/admin/settings/tenant");
  tenant.name = tenantBody.name;
  tenant.contactPhone = tenantBody.contactPhone ?? "";
  tenant.plan = tenantBody.plan;
  tenant.expireAt = tenantBody.expireAt ? tenantBody.expireAt.slice(0, 10) : "";
  Object.assign(rules, await api<typeof rules>("/admin/settings/rules"));
}

async function saveStore() {
  try {
    Object.assign(store, await api("/admin/settings/store", { method: "PUT", body: { ...store } }));
    ElMessage.success("门店已保存");
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function saveTenant() {
  try {
    const saved = await api<{ name: string; contactPhone: string | null; plan: string; expireAt: string | null }>("/admin/settings/tenant", {
      method: "PUT",
      body: { name: tenant.name, contactPhone: tenant.contactPhone }
    });
    tenant.name = saved.name;
    tenant.contactPhone = saved.contactPhone ?? "";
    tenant.plan = saved.plan;
    ElMessage.success("租户已保存");
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function saveRules() {
  try {
    Object.assign(rules, await api("/admin/settings/rules", { method: "PUT", body: { ...rules } }));
    ElMessage.success("规则已保存");
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <h3>门店</h3>
    <el-form label-width="90px" style="max-width: 520px">
      <el-form-item label="名称"><el-input v-model="store.name" /></el-form-item>
      <el-form-item label="地址"><el-input v-model="store.address" /></el-form-item>
      <el-form-item label="电话"><el-input v-model="store.phone" /></el-form-item>
      <el-form-item label="营业时间"><el-input v-model="store.businessHours" /></el-form-item>
      <el-button v-if="can('settings:edit')" type="primary" @click="saveStore">保存门店</el-button>
    </el-form>

    <h3>租户</h3>
    <el-form label-width="90px" style="max-width: 520px">
      <el-form-item label="名称"><el-input v-model="tenant.name" /></el-form-item>
      <el-form-item label="联系电话"><el-input v-model="tenant.contactPhone" /></el-form-item>
      <el-form-item label="套餐"><el-input :model-value="tenant.plan" disabled /></el-form-item>
      <el-form-item label="到期"><el-input :model-value="tenant.expireAt" disabled /></el-form-item>
      <el-button v-if="can('settings:edit')" type="primary" @click="saveTenant">保存租户</el-button>
    </el-form>

    <h3>预约和请假</h3>
    <el-form label-width="120px" style="max-width: 520px">
      <el-form-item label="取消提前小时"><el-input-number v-model="rules.cancelLeadHours" :min="0" :max="72" /></el-form-item>
      <el-form-item label="签到提前分钟"><el-input-number v-model="rules.checkinLeadMinutes" :min="0" :max="240" /></el-form-item>
      <el-form-item label="爽约保留次数"><el-switch v-model="rules.keepTimesOnNoShow" /></el-form-item>
      <el-form-item label="请假最长天数"><el-input-number v-model="rules.leaveMaxDays" :min="0" :max="365" /></el-form-item>
      <el-button v-if="can('settings:edit')" type="primary" @click="saveRules">保存规则</el-button>
    </el-form>
  </el-card>
</template>
