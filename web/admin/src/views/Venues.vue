<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Venue = { id: string; name: string; hourlyPrice: number };
type Booking = {
  id: string;
  venueId: string;
  venueName: string;
  memberId: string | null;
  memberName: string | null;
  startAt: string;
  endAt: string;
  status: string;
  amount: number;
};

const venues = ref<Venue[]>([]);
const bookings = ref<Booking[]>([]);
const venueOpen = ref(false);
const bookOpen = ref(false);
const venueForm = reactive({ name: "", hourlyPrice: 0 });
const bookForm = reactive({ venueId: "", memberId: "", startAt: "", endAt: "", channel: "cash", amount: 0 });
const channels: Record<string, string> = { wechat: "微信", alipay: "支付宝", cash: "现金", pos: "POS", balance: "储值余额" };
const statusText: Record<string, string> = { booked: "已预订", cancelled: "已取消" };

function formatTime(value: string) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString("zh-CN", { hour12: false, timeZone: "Asia/Shanghai" });
}

async function load() {
  venues.value = await api<Venue[]>("/admin/venues");
  bookings.value = await api<Booking[]>("/admin/venue-bookings");
}

async function createVenue() {
  try {
    await api("/admin/venues", { method: "POST", body: { name: venueForm.name, hourlyPrice: venueForm.hourlyPrice } });
    venueOpen.value = false;
    venueForm.name = "";
    venueForm.hourlyPrice = 0;
    ElMessage.success("场地已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function book() {
  try {
    const result = await api<{ booking: Booking; orderId: string | null }>("/admin/venue-bookings", {
      method: "POST",
      body: {
        venueId: bookForm.venueId,
        memberId: bookForm.memberId || null,
        startAt: new Date(bookForm.startAt).toISOString(),
        endAt: new Date(bookForm.endAt).toISOString(),
        payments: bookForm.amount > 0 ? [{ channel: bookForm.channel, amount: bookForm.amount }] : []
      }
    });
    bookOpen.value = false;
    ElMessage.success(result.orderId ? "预订已收款" : "预订已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "预订失败");
  }
}

async function cancel(row: Booking) {
  try {
    await api(`/admin/venue-bookings/${row.id}/cancel`, { method: "POST" });
    ElMessage.success("预订已取消");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "取消失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>场地</template>
    <el-button v-if="can('venue:book')" type="primary" style="margin-bottom: 12px" @click="venueOpen = true">新建场地</el-button>
    <el-table :data="venues">
      <el-table-column prop="name" label="名称" />
      <el-table-column prop="hourlyPrice" label="小时价格" />
    </el-table>
  </el-card>
  <el-card style="margin-top: 16px">
    <template #header>预订</template>
    <el-button v-if="can('venue:book')" type="primary" style="margin-bottom: 12px" @click="bookOpen = true">新建预订</el-button>
    <el-table :data="bookings">
      <el-table-column prop="venueName" label="场地" />
      <el-table-column prop="memberName" label="会员" />
      <el-table-column label="开始"><template #default="{ row }">{{ formatTime(row.startAt) }}</template></el-table-column>
      <el-table-column label="结束"><template #default="{ row }">{{ formatTime(row.endAt) }}</template></el-table-column>
      <el-table-column prop="amount" label="费用" />
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('venue:book') && row.status === 'booked'" link type="primary" @click="cancel(row)">取消</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="venueOpen" title="新建场地" width="420px">
    <el-form label-width="90px">
      <el-form-item label="名称"><el-input v-model="venueForm.name" /></el-form-item>
      <el-form-item label="小时价格"><el-input-number v-model="venueForm.hourlyPrice" :min="0" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="createVenue">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="bookOpen" title="新建预订" width="480px">
    <el-form label-width="90px">
      <el-form-item label="场地">
        <el-select v-model="bookForm.venueId" style="width: 100%">
          <el-option v-for="row in venues" :key="row.id" :label="`${row.name} · ${row.hourlyPrice}元/小时`" :value="row.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="会员 ID"><el-input v-model="bookForm.memberId" placeholder="可不填" /></el-form-item>
      <el-form-item label="开始"><el-date-picker v-model="bookForm.startAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
      <el-form-item label="结束"><el-date-picker v-model="bookForm.endAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
      <el-form-item label="收款">
        <div class="pay-line">
          <el-select v-model="bookForm.channel" style="width: 140px">
            <el-option v-for="(label, value) in channels" :key="value" :label="label" :value="value" />
          </el-select>
          <el-input-number v-model="bookForm.amount" :min="0" />
        </div>
      </el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="book">预订</el-button></template>
  </el-dialog>
</template>

<style scoped>
.pay-line { display: flex; gap: 8px; }
</style>
