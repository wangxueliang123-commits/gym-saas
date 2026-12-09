<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Shift = { id: string; shiftName: string; startedAt: string; endedAt: string | null; cashOpen: number; cashClose: number; cashSales: number; status: string; note: string | null };
type StaffShift = { id: string; employeeId: string; workDate: string; startTime: string; endTime: string };
type Attendance = { id: string; employeeId: string; workDate: string; checkInAt: string | null; checkOutAt: string | null; status: string };

const shifts = ref<Shift[]>([]);
const staffShifts = ref<StaffShift[]>([]);
const attendance = ref<Attendance[]>([]);
const openForm = reactive({ shiftName: "morning", cashOpen: 0, note: "" });
const closeForm = reactive({ id: "", cashClose: 0, note: "" });
const roster = reactive({ employeeId: "", workDate: "", startTime: "09:00", endTime: "18:00" });
const clockId = ref("");

async function load() {
  if (can("finance:view")) shifts.value = await api<Shift[]>("/admin/shifts");
  if (can("staff:view")) {
    staffShifts.value = await api<StaffShift[]>("/admin/staff-shifts");
    attendance.value = await api<Attendance[]>("/admin/attendance");
  }
}

async function openShift() {
  try {
    await api("/admin/shifts", { method: "POST", body: openForm });
    ElMessage.success("已开班");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "开班失败");
  }
}

async function closeShift() {
  try {
    await api(`/admin/shifts/${closeForm.id}/close`, { method: "POST", body: { cashClose: closeForm.cashClose, note: closeForm.note } });
    ElMessage.success("已交班");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "交班失败");
  }
}

async function addRoster() {
  try {
    await api("/admin/staff-shifts", { method: "POST", body: roster });
    ElMessage.success("已排班");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "排班失败");
  }
}

async function clock(checkOut: boolean) {
  try {
    await api(checkOut ? "/admin/attendance/clock-out" : "/admin/attendance/clock-in", { method: "POST", body: { employeeId: clockId.value || 0 } });
    ElMessage.success(checkOut ? "已下班" : "已上班");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "打卡失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>交接班</template>
    <el-form v-if="can('finance:settle')" inline>
      <el-select v-model="openForm.shiftName" style="width: 120px">
        <el-option label="早班" value="morning" />
        <el-option label="晚班" value="evening" />
        <el-option label="夜班" value="night" />
      </el-select>
      <el-input-number v-model="openForm.cashOpen" :min="0" />
      <el-input v-model="openForm.note" placeholder="备注" style="width: 180px" />
      <el-button type="primary" @click="openShift">开班</el-button>
    </el-form>
    <el-form v-if="can('finance:settle')" inline>
      <el-input v-model="closeForm.id" placeholder="班次 ID" style="width: 180px" />
      <el-input-number v-model="closeForm.cashClose" :min="0" />
      <el-input v-model="closeForm.note" placeholder="交班说明" style="width: 180px" />
      <el-button @click="closeShift">交班</el-button>
    </el-form>
    <el-table :data="shifts">
      <el-table-column prop="id" label="ID" />
      <el-table-column prop="shiftName" label="班次" />
      <el-table-column prop="status" label="状态" />
      <el-table-column prop="cashOpen" label="备用金" />
      <el-table-column prop="cashSales" label="现金收款" />
      <el-table-column prop="cashClose" label="交班现金" />
      <el-table-column label="开始"><template #default="{ row }">{{ formatBeijing(row.startedAt) }}</template></el-table-column>
    </el-table>
  </el-card>

  <el-card v-if="can('staff:view')" style="margin-top: 16px">
    <template #header>排班与考勤</template>
    <el-form v-if="can('staff:edit')" inline>
      <el-input v-model="roster.employeeId" placeholder="员工 ID" style="width: 160px" />
      <el-date-picker v-model="roster.workDate" type="date" value-format="YYYY-MM-DD" />
      <el-input v-model="roster.startTime" style="width: 90px" />
      <el-input v-model="roster.endTime" style="width: 90px" />
      <el-button type="primary" @click="addRoster">排班</el-button>
    </el-form>
    <el-form v-if="can('staff:edit')" inline>
      <el-input v-model="clockId" placeholder="员工 ID，空则当前账号" style="width: 220px" />
      <el-button @click="clock(false)">上班</el-button>
      <el-button @click="clock(true)">下班</el-button>
    </el-form>
    <h3>排班</h3>
    <el-table :data="staffShifts">
      <el-table-column prop="employeeId" label="员工" />
      <el-table-column label="日期"><template #default="{ row }">{{ formatBeijing(row.workDate, false) }}</template></el-table-column>
      <el-table-column prop="startTime" label="开始" />
      <el-table-column prop="endTime" label="结束" />
    </el-table>
    <h3>考勤</h3>
    <el-table :data="attendance">
      <el-table-column prop="employeeId" label="员工" />
      <el-table-column prop="status" label="状态" />
      <el-table-column label="上班"><template #default="{ row }">{{ formatBeijing(row.checkInAt) }}</template></el-table-column>
      <el-table-column label="下班"><template #default="{ row }">{{ formatBeijing(row.checkOutAt) }}</template></el-table-column>
    </el-table>
  </el-card>
</template>

<style scoped>
h3 { margin-top: 16px; }
</style>
