<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRoute } from "vue-router";
import { ElMessage, ElMessageBox } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Schedule = {
  id: string; templateName: string; coachName: string | null; startAt: string; endAt: string;
  capacity: number; bookedCount: number; status: string;
};
type Booking = { id: string; memberId: string; memberName: string; status: string; bookedAt: string };
type Detail = { schedule: Schedule; items: Booking[] };

const route = useRoute();
const detail = ref<Detail | null>(null);
const memberId = ref("");
const reviews = ref<{ id: string; memberId: string; score: number; comment: string | null }[]>([]);
const review = reactive({ memberId: "", score: 5, comment: "" });
const statusText: Record<string, string> = {
  scheduled: "已排课", cancelled: "已取消", booked: "已预约", waitlist: "候补",
  checked_in: "已签到", noshow: "爽约"
};

function formatTime(value: string) {
  return formatBeijing(value);
}

async function load() {
  detail.value = await api<Detail>(`/admin/class-schedules/${route.params.id}/bookings`);
  reviews.value = await api(`/admin/class-reviews?scheduleId=${route.params.id}`);
}

async function addReview() {
  try {
    await api("/admin/class-reviews", { method: "POST", body: { scheduleId: route.params.id, memberId: review.memberId, score: review.score, comment: review.comment || null } });
    review.comment = "";
    ElMessage.success("已记录评价");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "评价失败");
  }
}

async function book() {
  try {
    await api(`/admin/class-schedules/${route.params.id}/bookings`, { method: "POST", body: { memberId: memberId.value } });
    memberId.value = "";
    ElMessage.success("已预约");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "预约失败");
  }
}

async function checkin(row: Booking) {
  try {
    await api(`/admin/class-bookings/${row.id}/checkin`, { method: "POST" });
    ElMessage.success("已签到");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "签到失败");
  }
}

async function cancelBooking(row: Booking) {
  await api(`/admin/class-bookings/${row.id}/cancel`, { method: "POST" });
  ElMessage.success("预约已取消");
  await load();
}

async function cancelClass() {
  await ElMessageBox.confirm("取消后已预约会员会退次，候补同时取消。已签到的记录保留。", "取消课程");
  await api(`/admin/class-schedules/${route.params.id}/cancel`, { method: "POST", body: {} });
  ElMessage.success("课程已取消");
  await load();
}

onMounted(load);
</script>

<template>
  <el-card v-if="detail">
    <template #header>
      <div class="header">
        <span>{{ detail.schedule.templateName }} · {{ statusText[detail.schedule.status] || detail.schedule.status }}</span>
        <el-button v-if="can('class:edit') && detail.schedule.status === 'scheduled'" type="danger" @click="cancelClass">取消课程</el-button>
      </div>
    </template>
    <el-descriptions :column="2" border>
      <el-descriptions-item label="教练">{{ detail.schedule.coachName }}</el-descriptions-item>
      <el-descriptions-item label="预约">{{ detail.schedule.bookedCount }} / {{ detail.schedule.capacity }}</el-descriptions-item>
      <el-descriptions-item label="开始">{{ formatTime(detail.schedule.startAt) }}</el-descriptions-item>
      <el-descriptions-item label="结束">{{ formatTime(detail.schedule.endAt) }}</el-descriptions-item>
    </el-descriptions>

    <div v-if="can('class:book') && detail.schedule.status === 'scheduled'" class="book">
      <el-input v-model="memberId" placeholder="会员 ID" style="width: 280px" />
      <el-button type="primary" @click="book">代会员预约</el-button>
    </div>

    <el-table :data="detail.items">
      <el-table-column prop="memberName" label="会员" />
      <el-table-column prop="memberId" label="会员 ID" />
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
      <el-table-column label="预约时间"><template #default="{ row }">{{ formatTime(row.bookedAt) }}</template></el-table-column>
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('class:book') && row.status === 'booked'" link type="primary" @click="checkin(row)">签到</el-button>
          <el-button v-if="can('class:book') && (row.status === 'booked' || row.status === 'waitlist')" link type="danger" @click="cancelBooking(row)">取消</el-button>
        </template>
      </el-table-column>
    </el-table>

    <h3>课后评价</h3>
    <div v-if="can('class:book')" class="book">
      <el-input v-model="review.memberId" placeholder="会员 ID" style="width: 180px" />
      <el-input-number v-model="review.score" :min="1" :max="5" />
      <el-input v-model="review.comment" placeholder="评价" style="width: 240px" />
      <el-button type="primary" @click="addReview">提交</el-button>
    </div>
    <el-table :data="reviews">
      <el-table-column prop="memberId" label="会员" />
      <el-table-column prop="score" label="评分" />
      <el-table-column prop="comment" label="内容" />
    </el-table>
  </el-card>
</template>

<style scoped>
.header, .book { display: flex; gap: 8px; align-items: center; }
.book { margin: 16px 0; }
h3 { margin-top: 20px; }
</style>
