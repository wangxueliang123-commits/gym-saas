<script setup lang="ts">
import { onMounted, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, download } from "../api";

type MemberReport = { newMembers: number; active: number; lost: number; renewals: number; renewalRate: number };
type CardKind = { kind: string; active: number; expired: number };
type CardReport = { active: number; expired: number; byKind: CardKind[] };
type Hour = { hour: number; count: number };
type Day = { date: string; count: number };
type CheckinReport = { total: number; byHour: Hour[]; byDay: Day[] };
type Coach = { coachName: string; lessons: number };
type ClassReport = { schedules: number; bookedSeats: number; capacity: number; fillRate: number; coachLoad: Coach[] };
type RevenueRow = { period: string; received: number; refunded: number };
type RevenueReport = { received: number; refunded: number; net: number; rows: RevenueRow[] };

const kind = ref("members");
const range = ref<[string, string] | null>(null);
const members = ref<MemberReport | null>(null);
const cards = ref<CardReport | null>(null);
const checkins = ref<CheckinReport | null>(null);
const classes = ref<ClassReport | null>(null);
const revenue = ref<RevenueReport | null>(null);
const kinds: Record<string, string> = { times: "次卡", period: "期限卡", stored_value: "储值卡", pt: "私教课包" };

function query() {
  const from = range.value?.[0] ?? "";
  const to = range.value?.[1] ?? "";
  return `from=${from}&to=${to}`;
}

async function load() {
  try {
    if (kind.value === "members") members.value = await api<MemberReport>(`/admin/reports/members?${query()}`);
    if (kind.value === "cards") cards.value = await api<CardReport>("/admin/reports/cards");
    if (kind.value === "checkins") checkins.value = await api<CheckinReport>(`/admin/reports/checkins?${query()}`);
    if (kind.value === "classes") classes.value = await api<ClassReport>(`/admin/reports/classes?${query()}`);
    if (kind.value === "revenue") revenue.value = await api<RevenueReport>(`/admin/reports/sales?groupBy=day&${query()}`);
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "加载失败");
  }
}

async function exportFile() {
  try {
    const file = kind.value === "revenue" ? "revenue" : kind.value;
    await download(`/admin/reports/export?kind=${file}&${query()}`, `${file}.xlsx`);
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "导出失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <div style="display: flex; gap: 8px; align-items: center; margin-bottom: 12px">
      <el-select v-model="kind" style="width: 140px" @change="load">
        <el-option label="会员" value="members" />
        <el-option label="持卡" value="cards" />
        <el-option label="签到" value="checkins" />
        <el-option label="课程" value="classes" />
        <el-option label="营收" value="revenue" />
      </el-select>
      <el-date-picker v-model="range" type="daterange" value-format="YYYY-MM-DD" start-placeholder="开始" end-placeholder="结束" @change="load" />
      <el-button @click="exportFile">导出</el-button>
    </div>

    <el-descriptions v-if="kind === 'members' && members" :column="5" border>
      <el-descriptions-item label="新增">{{ members.newMembers }}</el-descriptions-item>
      <el-descriptions-item label="在籍">{{ members.active }}</el-descriptions-item>
      <el-descriptions-item label="流失">{{ members.lost }}</el-descriptions-item>
      <el-descriptions-item label="续费">{{ members.renewals }}</el-descriptions-item>
      <el-descriptions-item label="续费率">{{ members.renewalRate }}</el-descriptions-item>
    </el-descriptions>

    <template v-if="kind === 'cards' && cards">
      <el-descriptions :column="2" border>
        <el-descriptions-item label="在籍卡">{{ cards.active }}</el-descriptions-item>
        <el-descriptions-item label="已过期">{{ cards.expired }}</el-descriptions-item>
      </el-descriptions>
      <el-table :data="cards.byKind" style="margin-top: 12px">
        <el-table-column label="卡种"><template #default="{ row }">{{ kinds[row.kind] || row.kind }}</template></el-table-column>
        <el-table-column prop="active" label="在籍" />
        <el-table-column prop="expired" label="过期" />
      </el-table>
    </template>

    <template v-if="kind === 'checkins' && checkins">
      <p>到店 {{ checkins.total }} 次</p>
      <el-table :data="checkins.byDay">
        <el-table-column prop="date" label="日期" />
        <el-table-column prop="count" label="次数" />
      </el-table>
      <h3>时段</h3>
      <el-table :data="checkins.byHour">
        <el-table-column prop="hour" label="小时" />
        <el-table-column prop="count" label="次数" />
      </el-table>
    </template>

    <template v-if="kind === 'classes' && classes">
      <el-descriptions :column="4" border>
        <el-descriptions-item label="排课">{{ classes.schedules }}</el-descriptions-item>
        <el-descriptions-item label="已约人次">{{ classes.bookedSeats }}</el-descriptions-item>
        <el-descriptions-item label="容量">{{ classes.capacity }}</el-descriptions-item>
        <el-descriptions-item label="满员率">{{ classes.fillRate }}</el-descriptions-item>
      </el-descriptions>
      <el-table :data="classes.coachLoad" style="margin-top: 12px">
        <el-table-column prop="coachName" label="教练" />
        <el-table-column prop="lessons" label="课次" />
      </el-table>
    </template>

    <template v-if="kind === 'revenue' && revenue">
      <el-descriptions :column="3" border>
        <el-descriptions-item label="收款">{{ revenue.received }}</el-descriptions-item>
        <el-descriptions-item label="退款">{{ revenue.refunded }}</el-descriptions-item>
        <el-descriptions-item label="净额">{{ revenue.net }}</el-descriptions-item>
      </el-descriptions>
      <el-table :data="revenue.rows" style="margin-top: 12px">
        <el-table-column prop="period" label="期间" />
        <el-table-column prop="received" label="收款" />
        <el-table-column prop="refunded" label="退款" />
      </el-table>
    </template>
  </el-card>
</template>
