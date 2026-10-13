<script setup lang="ts">
import { computed, onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Locker = {
  id: string;
  no: string;
  status: string;
  rentalId: string | null;
  memberId: string | null;
  memberName: string | null;
  rentedAt: string | null;
};

const rows = ref<Locker[]>([]);
const createOpen = ref(false);
const rentOpen = ref(false);
const assignOpen = ref(false);
const createForm = reactive({ no: "" });
const rentForm = reactive({ lockerId: "", memberId: "" });
const assignForm = reactive({ memberId: "" });
const statusText: Record<string, string> = { idle: "空闲", occupied: "占用", disabled: "停用" };
const idle = computed(() => rows.value.filter((row) => row.status === "idle"));

function formatTime(value: string | null) {
  if (!value) return "";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString("zh-CN", { hour12: false, timeZone: "Asia/Shanghai" });
}

async function load() {
  rows.value = await api<Locker[]>("/admin/lockers");
}

async function create() {
  try {
    await api("/admin/lockers", { method: "POST", body: { no: createForm.no } });
    createOpen.value = false;
    createForm.no = "";
    ElMessage.success("储物柜已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function rent() {
  try {
    await api("/admin/locker-rentals", { method: "POST", body: { lockerId: rentForm.lockerId, memberId: rentForm.memberId } });
    rentOpen.value = false;
    rentForm.lockerId = "";
    rentForm.memberId = "";
    ElMessage.success("已分配储物柜");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "分配失败");
  }
}

async function assign() {
  try {
    await api("/admin/lockers/assign", { method: "POST", body: { memberId: assignForm.memberId } });
    assignOpen.value = false;
    assignForm.memberId = "";
    ElMessage.success("已自动分配空闲柜");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "分配失败");
  }
}

async function release(row: Locker) {
  if (!row.rentalId) return;
  try {
    await api(`/admin/locker-rentals/${row.rentalId}/release`, { method: "POST" });
    ElMessage.success("已归还");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "归还失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <div v-if="can('locker:edit')" class="toolbar">
      <el-button type="primary" @click="createOpen = true">新建储物柜</el-button>
      <el-button @click="rentOpen = true">指定分配</el-button>
      <el-button @click="assignOpen = true">自动分配</el-button>
    </div>
    <el-table :data="rows">
      <el-table-column prop="no" label="柜号" />
      <el-table-column label="状态">
        <template #default="{ row }">{{ statusText[row.status] || row.status }}</template>
      </el-table-column>
      <el-table-column prop="memberName" label="会员" />
      <el-table-column label="租用时间">
        <template #default="{ row }">{{ formatTime(row.rentedAt) }}</template>
      </el-table-column>
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('locker:edit') && row.status === 'occupied'" link type="primary" @click="release(row)">归还</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="createOpen" title="新建储物柜" width="420px">
    <el-form label-width="80px">
      <el-form-item label="柜号"><el-input v-model="createForm.no" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="rentOpen" title="指定分配" width="420px">
    <el-form label-width="90px">
      <el-form-item label="储物柜">
        <el-select v-model="rentForm.lockerId" placeholder="选择空闲柜" style="width: 100%">
          <el-option v-for="row in idle" :key="row.id" :label="row.no" :value="row.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="会员 ID"><el-input v-model="rentForm.memberId" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="rent">分配</el-button></template>
  </el-dialog>

  <el-dialog v-model="assignOpen" title="自动分配" width="420px">
    <el-form label-width="90px">
      <el-form-item label="会员 ID"><el-input v-model="assignForm.memberId" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="assign">分配第一个空闲柜</el-button></template>
  </el-dialog>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; margin-bottom: 12px; }
</style>
