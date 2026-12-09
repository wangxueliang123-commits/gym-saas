<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRoute, useRouter } from "vue-router";
import { ElMessage, ElMessageBox } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Tag = { id: string; name: string };
type Card = { id: string; cardNo: string; cardName: string | null; status: string; remainTimes: number | null; endAt: string | null };
type Checkin = { id: string; method: string; checkinAt: string };
type Booking = { kind: string; id: string; title: string; startAt: string; status: string };
type BodyTest = { id: string; height: number | null; weight: number | null; bodyFat: number | null; muscleMass: number | null; testAt: string; photos: string[] };
type Detail = {
  id: string; name: string; phone: string; gender: number; status: string; source: string | null;
  qrCode: string | null; emergencyContact: string | null; remark: string | null; healthContent: string | null;
  tags: Tag[]; cards: Card[]; recentCheckins: Checkin[]; bookings: Booking[];
};

const route = useRoute();
const router = useRouter();
const member = ref<Detail | null>(null);
const tags = ref<Tag[]>([]);
const tests = ref<BodyTest[]>([]);
const selectedTags = ref<string[]>([]);
const testForm = reactive({ height: undefined as number | undefined, weight: undefined as number | undefined, bodyFat: undefined as number | undefined, muscleMass: undefined as number | undefined, photos: "" });
const sourceId = ref("");
const bookingKind: Record<string, string> = { class: "团课", pt: "私教" };
const bookingStatus: Record<string, string> = {
  booked: "已预约", waitlist: "候补", cancelled: "已取消", checked_in: "已签到", noshow: "爽约", completed: "已核销"
};

function formatTime(value: string) {
  return formatBeijing(value);
}

async function load() {
  const id = route.params.id as string;
  member.value = await api<Detail>(`/admin/members/${id}`);
  selectedTags.value = member.value.tags.map((tag) => tag.id);
  tags.value = await api<Tag[]>("/admin/member-tags");
  if (can("member:edit")) tests.value = await api<BodyTest[]>(`/admin/members/${id}/body-tests`);
}

async function saveTags() {
  await api(`/admin/members/${route.params.id}/tags`, { method: "PUT", body: { tagIds: selectedTags.value } });
  ElMessage.success("标签已更新");
  await load();
}

async function addTest() {
  const photos = testForm.photos.split(/[\s,]+/).map((item) => item.trim()).filter(Boolean);
  await api(`/admin/members/${route.params.id}/body-tests`, { method: "POST", body: { ...testForm, photos } });
  ElMessage.success("体测已记录");
  await load();
}

async function mark(status: string) {
  if (!member.value) return;
  await api(`/admin/members/${member.value.id}`, {
    method: "PUT",
    body: { name: member.value.name, gender: member.value.gender, status }
  });
  ElMessage.success("状态已更新");
  await load();
}

async function merge() {
  await ElMessageBox.confirm("合并后被合并会员将被删除，持卡、签到和预约会并入当前会员。", "合并会员");
  await api(`/admin/members/${route.params.id}/merge`, { method: "POST", body: { sourceId: sourceId.value } });
  ElMessage.success("已合并");
  sourceId.value = "";
  await load();
}

async function remove() {
  await ElMessageBox.confirm("确认软删除该会员？", "删除");
  await api(`/admin/members/${route.params.id}`, { method: "DELETE" });
  router.push("/members");
}

onMounted(load);
</script>

<template>
  <el-card v-if="member">
    <template #header>
      <div class="header">
        <span>{{ member.name }} · {{ member.phone }}</span>
        <el-button v-if="can('member:edit')" @click="mark(member.status === 'blacklist' ? 'active' : 'blacklist')">
          {{ member.status === "blacklist" ? "移出黑名单" : "加入黑名单" }}
        </el-button>
        <el-button v-if="can('member:delete')" type="danger" @click="remove">删除</el-button>
      </div>
    </template>
    <el-descriptions :column="2" border>
      <el-descriptions-item label="状态">{{ member.status }}</el-descriptions-item>
      <el-descriptions-item label="会员码">{{ member.qrCode }}</el-descriptions-item>
      <el-descriptions-item label="来源">{{ member.source }}</el-descriptions-item>
      <el-descriptions-item label="紧急联系人">{{ member.emergencyContact }}</el-descriptions-item>
      <el-descriptions-item label="备注">{{ member.remark }}</el-descriptions-item>
      <el-descriptions-item label="健康声明">{{ member.healthContent }}</el-descriptions-item>
    </el-descriptions>

    <h3>标签</h3>
    <el-select v-model="selectedTags" multiple :disabled="!can('member:edit')" style="width: 360px">
      <el-option v-for="tag in tags" :key="tag.id" :label="tag.name" :value="tag.id" />
    </el-select>
    <el-button v-if="can('member:edit')" style="margin-left: 8px" @click="saveTags">保存标签</el-button>

    <h3>持卡</h3>
    <el-table :data="member.cards" @row-click="(row: Card) => router.push(`/member-cards/${row.id}`)">
      <el-table-column prop="cardNo" label="卡号" />
      <el-table-column prop="cardName" label="卡种" />
      <el-table-column prop="status" label="状态" />
      <el-table-column prop="remainTimes" label="剩余次数" />
    </el-table>

    <h3>预约</h3>
    <el-table :data="member.bookings">
      <el-table-column label="类型"><template #default="{ row }">{{ bookingKind[row.kind] || row.kind }}</template></el-table-column>
      <el-table-column prop="title" label="课程" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatTime(row.startAt) }}</template></el-table-column>
      <el-table-column label="状态"><template #default="{ row }">{{ bookingStatus[row.status] || row.status }}</template></el-table-column>
    </el-table>

    <h3>最近签到</h3>
    <el-table :data="member.recentCheckins">
      <el-table-column prop="method" label="方式" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatTime(row.checkinAt) }}</template></el-table-column>
    </el-table>

    <template v-if="can('member:edit')">
      <h3>体测</h3>
      <el-form inline>
        <el-form-item label="身高"><el-input-number v-model="testForm.height" :min="0" /></el-form-item>
        <el-form-item label="体重"><el-input-number v-model="testForm.weight" :min="0" /></el-form-item>
        <el-form-item label="体脂"><el-input-number v-model="testForm.bodyFat" :min="0" /></el-form-item>
        <el-form-item label="肌肉"><el-input-number v-model="testForm.muscleMass" :min="0" /></el-form-item>
        <el-form-item label="照片"><el-input v-model="testForm.photos" placeholder="图片地址，多个用逗号分隔" style="width: 280px" /></el-form-item>
        <el-button type="primary" @click="addTest">记录</el-button>
      </el-form>
      <el-table :data="tests">
        <el-table-column prop="testAt" label="时间" />
        <el-table-column prop="height" label="身高" />
        <el-table-column prop="weight" label="体重" />
        <el-table-column prop="bodyFat" label="体脂" />
        <el-table-column prop="muscleMass" label="肌肉" />
        <el-table-column label="照片"><template #default="{ row }">{{ (row.photos || []).join(" ") }}</template></el-table-column>
      </el-table>
    </template>

    <template v-if="can('member:merge')">
      <h3>合并重复会员</h3>
      <el-input v-model="sourceId" placeholder="被合并会员 ID" style="width: 280px" />
      <el-button type="warning" style="margin-left: 8px" @click="merge">合并到当前会员</el-button>
    </template>
  </el-card>
</template>

<style scoped>
.header { display: flex; gap: 8px; align-items: center; }
h3 { margin-top: 20px; }
</style>
