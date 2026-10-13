<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Package = {
  id: string; memberId: string; memberName: string; coachName: string | null;
  totalLessons: number; remainLessons: number; consumed: number;
};
type Lesson = {
  id: string; memberName: string; coachName: string; startAt: string; status: string; note: string | null;
};
type Coach = { id: string; name: string };

const packages = ref<Package[]>([]);
const lessons = ref<Lesson[]>([]);
const coaches = ref<Coach[]>([]);
const dialog = ref(false);
const form = reactive({ ptPackageId: "", coachId: "", startAt: "", note: "" });
const statusText: Record<string, string> = { booked: "已预约", completed: "已核销", cancelled: "已取消" };

function formatTime(value: string) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString("zh-CN", { hour12: false });
}

async function load() {
  packages.value = await api<Package[]>("/admin/pt-packages");
  lessons.value = await api<Lesson[]>("/admin/pt-lessons");
  if (can("pt:book")) coaches.value = await api<Coach[]>("/admin/class-schedules/coaches");
}

async function book() {
  try {
    await api("/admin/pt-lessons", {
      method: "POST",
      body: {
        ptPackageId: form.ptPackageId,
        coachId: form.coachId,
        startAt: new Date(form.startAt).toISOString(),
        note: form.note
      }
    });
    dialog.value = false;
    ElMessage.success("私教课已预约");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "预约失败");
  }
}

async function complete(row: Lesson) {
  try {
    await api(`/admin/pt-lessons/${row.id}/complete`, { method: "POST" });
    ElMessage.success("已核销");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "核销失败");
  }
}

async function cancel(row: Lesson) {
  try {
    await api(`/admin/pt-lessons/${row.id}/cancel`, { method: "POST" });
    ElMessage.success("已取消");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "取消失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>私教课包</template>
    <el-table :data="packages">
      <el-table-column prop="memberName" label="会员" />
      <el-table-column prop="totalLessons" label="总课时" />
      <el-table-column prop="remainLessons" label="剩余" />
      <el-table-column prop="consumed" label="已消耗" />
      <el-table-column prop="coachName" label="教练" />
    </el-table>
  </el-card>

  <el-card style="margin-top: 16px">
    <template #header>
      <div class="header">
        <span>私教课</span>
        <el-button v-if="can('pt:book')" type="primary" @click="dialog = true">预约</el-button>
      </div>
    </template>
    <el-table :data="lessons">
      <el-table-column prop="memberName" label="会员" />
      <el-table-column prop="coachName" label="教练" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatTime(row.startAt) }}</template></el-table-column>
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
      <el-table-column prop="note" label="备注" />
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('pt:complete') && row.status === 'booked'" link type="primary" @click="complete(row)">核销</el-button>
          <el-button v-if="can('pt:book') && row.status === 'booked'" link type="danger" @click="cancel(row)">取消</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" title="预约私教课" width="480px">
    <el-form label-width="90px">
      <el-form-item label="课包">
        <el-select v-model="form.ptPackageId" style="width: 100%">
          <el-option v-for="item in packages" :key="item.id" :label="`${item.memberName} 剩余 ${item.remainLessons}`" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="教练">
        <el-select v-model="form.coachId" style="width: 100%">
          <el-option v-for="item in coaches" :key="item.id" :label="item.name" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="上课时间"><el-date-picker v-model="form.startAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
      <el-form-item label="备注"><el-input v-model="form.note" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="book">保存</el-button></template>
  </el-dialog>
</template>

<style scoped>
.header { display: flex; justify-content: space-between; align-items: center; }
</style>
