<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRouter } from "vue-router";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Template = { id: string; name: string; duration: number; capacity: number };
type Coach = { id: string; name: string; position: string | null };
type Schedule = {
  id: string; templateName: string; coachName: string | null; startAt: string; endAt: string;
  capacity: number; bookedCount: number; status: string;
};

const router = useRouter();
const date = ref(today());
const rows = ref<Schedule[]>([]);
const templates = ref<Template[]>([]);
const coaches = ref<Coach[]>([]);
const createOpen = ref(false);
const batchOpen = ref(false);
const form = reactive({ courseTemplateId: "", coachId: "", startAt: "", capacity: undefined as number | undefined });
const batch = reactive({
  courseTemplateId: "",
  coachId: "",
  from: today(),
  to: today(),
  time: "19:00",
  capacity: undefined as number | undefined,
  weekdays: [1, 2, 3, 4, 5] as number[]
});
const weekdays = [
  { value: 1, label: "周一" },
  { value: 2, label: "周二" },
  { value: 3, label: "周三" },
  { value: 4, label: "周四" },
  { value: 5, label: "周五" },
  { value: 6, label: "周六" },
  { value: 7, label: "周日" }
];
const statusText: Record<string, string> = { scheduled: "已排课", cancelled: "已取消" };

function today() {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Shanghai" }).format(new Date());
}

function formatTime(value: string) {
  const parsed = new Date(value);
  return Number.isNaN(parsed.getTime())
    ? value
    : parsed.toLocaleString("zh-CN", { hour12: false, timeZone: "Asia/Shanghai" });
}

function dayRange(value: string) {
  const from = new Date(`${value}T00:00:00+08:00`);
  const to = new Date(from.getTime() + 24 * 60 * 60 * 1000);
  return { from: from.toISOString(), to: to.toISOString() };
}

async function load() {
  const range = dayRange(date.value);
  rows.value = await api<Schedule[]>(`/admin/class-schedules?from=${encodeURIComponent(range.from)}&to=${encodeURIComponent(range.to)}`);
}

async function loadOptions() {
  templates.value = await api<Template[]>("/admin/course-templates");
  coaches.value = await api<Coach[]>("/admin/class-schedules/coaches");
}

async function create() {
  try {
    await api("/admin/class-schedules", {
      method: "POST",
      body: {
        courseTemplateId: form.courseTemplateId,
        coachId: form.coachId || null,
        startAt: new Date(form.startAt).toISOString(),
        capacity: form.capacity
      }
    });
    createOpen.value = false;
    ElMessage.success("已排课");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "排课失败");
  }
}

async function createBatch() {
  try {
    const created = await api<Schedule[]>("/admin/class-schedules/batch", {
      method: "POST",
      body: {
        courseTemplateId: batch.courseTemplateId,
        coachId: batch.coachId || null,
        from: batch.from,
        to: batch.to,
        time: batch.time,
        capacity: batch.capacity,
        weekdays: batch.weekdays
      }
    });
    batchOpen.value = false;
    ElMessage.success(`已生成 ${created.length} 节课`);
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "批量排课失败");
  }
}

onMounted(async () => {
  await loadOptions();
  await load();
});
</script>

<template>
  <el-card>
    <div class="toolbar">
      <el-date-picker v-model="date" type="date" value-format="YYYY-MM-DD" @change="load" />
      <el-button v-if="can('class:edit')" type="primary" @click="createOpen = true">排课</el-button>
      <el-button v-if="can('class:edit')" @click="batchOpen = true">批量排课</el-button>
    </div>
    <el-table :data="rows" @row-click="(row: Schedule) => router.push(`/schedules/${row.id}`)">
      <el-table-column label="课程"><template #default="{ row }">{{ row.templateName }}</template></el-table-column>
      <el-table-column label="教练"><template #default="{ row }">{{ row.coachName }}</template></el-table-column>
      <el-table-column label="开始"><template #default="{ row }">{{ formatTime(row.startAt) }}</template></el-table-column>
      <el-table-column label="结束"><template #default="{ row }">{{ formatTime(row.endAt) }}</template></el-table-column>
      <el-table-column label="预约"><template #default="{ row }">{{ row.bookedCount }} / {{ row.capacity }}</template></el-table-column>
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="createOpen" title="排课" width="480px">
    <el-form label-width="90px">
      <el-form-item label="课程">
        <el-select v-model="form.courseTemplateId" style="width: 100%">
          <el-option v-for="item in templates" :key="item.id" :label="item.name" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="教练">
        <el-select v-model="form.coachId" clearable style="width: 100%">
          <el-option v-for="item in coaches" :key="item.id" :label="item.position ? `${item.name} · ${item.position}` : item.name" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="开课时间"><el-date-picker v-model="form.startAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
      <el-form-item label="容量"><el-input-number v-model="form.capacity" :min="0" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="batchOpen" title="批量排课" width="520px">
    <el-form label-width="110px">
      <el-form-item label="课程">
        <el-select v-model="batch.courseTemplateId" style="width: 100%">
          <el-option v-for="item in templates" :key="item.id" :label="item.name" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="教练">
        <el-select v-model="batch.coachId" clearable style="width: 100%">
          <el-option v-for="item in coaches" :key="item.id" :label="item.position ? `${item.name} · ${item.position}` : item.name" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="开始日期"><el-date-picker v-model="batch.from" type="date" value-format="YYYY-MM-DD" /></el-form-item>
      <el-form-item label="结束日期"><el-date-picker v-model="batch.to" type="date" value-format="YYYY-MM-DD" /></el-form-item>
      <el-form-item label="上课时间">
        <el-input v-model="batch.time" placeholder="HH:mm，北京时间" />
      </el-form-item>
      <el-form-item label="星期">
        <el-checkbox-group v-model="batch.weekdays">
          <el-checkbox v-for="day in weekdays" :key="day.value" :value="day.value">{{ day.label }}</el-checkbox>
        </el-checkbox-group>
      </el-form-item>
      <el-form-item label="容量"><el-input-number v-model="batch.capacity" :min="0" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="createBatch">生成</el-button></template>
  </el-dialog>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; margin-bottom: 12px; }
</style>
