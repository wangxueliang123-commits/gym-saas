<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, formatBeijing } from "../api";

type Tenant = { id: string; code: string; name: string; plan: string; expireAt: string | null; status: string; contactPhone: string | null; maxStores: number };
type Plan = { id: string; code: string; name: string; priceYear: number; maxStores: number; status: string };
type Announcement = { id: string; title: string; content: string; createdAt: string };
type Ticket = { id: string; tenantId: string; title: string; content: string; status: string; reply: string | null; createdAt: string };

const tenants = ref<Tenant[]>([]);
const plans = ref<Plan[]>([]);
const announcements = ref<Announcement[]>([]);
const tickets = ref<Ticket[]>([]);
const tenantForm = reactive({ code: "", name: "", plan: "basic", maxStores: 1, contactPhone: "", expireAt: "", adminUserName: "", adminPassword: "" });
const editId = ref("");
const planForm = reactive({ code: "", name: "", priceYear: 0, maxStores: 1, features: "" });
const announcement = reactive({ title: "", content: "" });
const reply = ref("");

async function load() {
  tenants.value = await api<Tenant[]>("/platform/tenants");
  plans.value = await api<Plan[]>("/platform/plans");
  announcements.value = await api<Announcement[]>("/platform/announcements");
  tickets.value = await api<Ticket[]>("/platform/tickets");
}

async function createTenant() {
  try {
    await api("/platform/tenants", {
      method: "POST",
      body: { ...tenantForm, expireAt: tenantForm.expireAt ? new Date(`${tenantForm.expireAt}T00:00:00+08:00`).toISOString() : null, adminUserName: tenantForm.adminUserName || null, adminPassword: tenantForm.adminPassword || null }
    });
    ElMessage.success("租户已开通");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "开通失败");
  }
}

async function saveTenant(row: Tenant) {
  try {
    await api(`/platform/tenants/${row.id}`, { method: "PUT", body: { name: row.name, plan: row.plan, expireAt: row.expireAt, maxStores: row.maxStores, contactPhone: row.contactPhone } });
    editId.value = "";
    ElMessage.success("已保存");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function toggle(row: Tenant) {
  await api(`/platform/tenants/${row.id}/status`, { method: "PATCH", body: { status: row.status === "active" ? "disabled" : "active" } });
  await load();
}

async function createPlan() {
  await api("/platform/plans", { method: "POST", body: planForm });
  await load();
}

async function createAnnouncement() {
  await api("/platform/announcements", { method: "POST", body: announcement });
  await load();
}

async function closeTicket(row: Ticket) {
  await api(`/platform/tickets/${row.id}`, { method: "PATCH", body: { status: "closed", reply: reply.value } });
  await load();
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>租户</template>
    <el-form inline>
      <el-input v-model="tenantForm.code" placeholder="编码" style="width: 120px" />
      <el-input v-model="tenantForm.name" placeholder="名称" style="width: 140px" />
      <el-select v-model="tenantForm.plan" style="width: 120px">
        <el-option v-for="plan in plans" :key="plan.code" :label="plan.name" :value="plan.code" />
      </el-select>
      <el-input-number v-model="tenantForm.maxStores" :min="1" />
      <el-date-picker v-model="tenantForm.expireAt" type="date" value-format="YYYY-MM-DD" placeholder="到期" />
      <el-input v-model="tenantForm.adminUserName" placeholder="初始账号" style="width: 120px" />
      <el-input v-model="tenantForm.adminPassword" placeholder="初始密码" style="width: 140px" />
      <el-button type="primary" @click="createTenant">开通</el-button>
    </el-form>
    <el-table :data="tenants">
      <el-table-column prop="code" label="编码" />
      <el-table-column label="名称"><template #default="{ row }"><el-input v-if="editId === row.id" v-model="row.name" /><span v-else>{{ row.name }}</span></template></el-table-column>
      <el-table-column label="套餐"><template #default="{ row }"><el-input v-if="editId === row.id" v-model="row.plan" /><span v-else>{{ row.plan }}</span></template></el-table-column>
      <el-table-column prop="maxStores" label="门店上限" />
      <el-table-column prop="status" label="状态" />
      <el-table-column label="到期"><template #default="{ row }">{{ formatBeijing(row.expireAt, false) }}</template></el-table-column>
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="editId !== row.id" link @click="editId = row.id">编辑</el-button>
          <el-button v-else link type="primary" @click="saveTenant(row)">保存</el-button>
          <el-button link @click="toggle(row)">{{ row.status === "active" ? "停用" : "启用" }}</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-card style="margin-top: 16px">
    <template #header>套餐</template>
    <el-form inline>
      <el-input v-model="planForm.code" placeholder="编码" style="width: 120px" />
      <el-input v-model="planForm.name" placeholder="名称" style="width: 140px" />
      <el-input-number v-model="planForm.priceYear" :min="0" />
      <el-input-number v-model="planForm.maxStores" :min="1" />
      <el-button @click="createPlan">新增</el-button>
    </el-form>
    <el-table :data="plans">
      <el-table-column prop="code" label="编码" />
      <el-table-column prop="name" label="名称" />
      <el-table-column prop="priceYear" label="年费" />
      <el-table-column prop="maxStores" label="门店上限" />
    </el-table>
  </el-card>

  <el-card style="margin-top: 16px">
    <template #header>公告</template>
    <el-form inline>
      <el-input v-model="announcement.title" placeholder="标题" style="width: 180px" />
      <el-input v-model="announcement.content" placeholder="内容" style="width: 320px" />
      <el-button @click="createAnnouncement">发布</el-button>
    </el-form>
    <el-table :data="announcements">
      <el-table-column prop="title" label="标题" />
      <el-table-column prop="content" label="内容" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatBeijing(row.createdAt) }}</template></el-table-column>
    </el-table>
  </el-card>

  <el-card style="margin-top: 16px">
    <template #header>工单</template>
    <el-input v-model="reply" placeholder="回复" style="width: 320px; margin-bottom: 12px" />
    <el-table :data="tickets">
      <el-table-column prop="tenantId" label="租户" />
      <el-table-column prop="title" label="标题" />
      <el-table-column prop="content" label="内容" />
      <el-table-column prop="status" label="状态" />
      <el-table-column prop="reply" label="回复" />
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="row.status !== 'closed'" link type="primary" @click="closeTicket(row)">关闭</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>
</template>
