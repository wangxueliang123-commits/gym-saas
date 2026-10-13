<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Campaign = {
  id: string; name: string; type: string; startAt: string; endAt: string; status: string;
  groupSize: number | null; price: number | null; referrerPoints: number | null; inviteePoints: number | null;
};
type Coupon = { id: string; name: string };

const rows = ref<Campaign[]>([]);
const coupons = ref<Coupon[]>([]);
const dialog = ref(false);
const referOpen = ref(false);
const form = reactive({
  name: "", type: "referral", startAt: "", endAt: "", groupSize: 2, price: 0, referrerPoints: 100, inviteePoints: 20, inviteeCouponId: ""
});
const refer = reactive({ campaignId: "", referrerId: "", inviteeId: "" });
const typeText: Record<string, string> = { group: "拼团", flash: "秒杀", referral: "转介绍" };
const statusText: Record<string, string> = { draft: "草稿", online: "上线", offline: "下线" };

function formatTime(value: string) {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString("zh-CN", { hour12: false, timeZone: "Asia/Shanghai" });
}

async function load() {
  rows.value = await api<Campaign[]>("/admin/campaigns");
  if (can("campaign:edit")) coupons.value = await api<Coupon[]>("/admin/coupons");
}

async function create() {
  try {
    await api("/admin/campaigns", {
      method: "POST",
      body: {
        name: form.name,
        type: form.type,
        startAt: new Date(form.startAt).toISOString(),
        endAt: new Date(form.endAt).toISOString(),
        groupSize: form.type === "group" ? form.groupSize : null,
        price: form.type === "referral" ? null : form.price,
        referrerPoints: form.type === "referral" ? form.referrerPoints : null,
        inviteePoints: form.type === "referral" ? form.inviteePoints : null,
        inviteeCouponId: form.type === "referral" && form.inviteeCouponId ? form.inviteeCouponId : null
      }
    });
    dialog.value = false;
    ElMessage.success("活动已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function toggle(row: Campaign) {
  try {
    await api(`/admin/campaigns/${row.id}/status`, { method: "PATCH", body: { status: row.status === "online" ? "offline" : "online" } });
    ElMessage.success(row.status === "online" ? "已下线" : "已上线");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "更新失败");
  }
}

async function claim() {
  try {
    await api(`/admin/campaigns/${refer.campaignId}/referrals`, {
      method: "POST",
      body: { referrerId: refer.referrerId, inviteeId: refer.inviteeId }
    });
    referOpen.value = false;
    ElMessage.success("转介绍奖励已发放");
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "发放失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <div v-if="can('campaign:edit')" class="toolbar">
      <el-button type="primary" @click="dialog = true">新建活动</el-button>
      <el-button @click="referOpen = true">发放转介绍奖励</el-button>
    </div>
    <el-table :data="rows">
      <el-table-column prop="name" label="名称" />
      <el-table-column label="类型"><template #default="{ row }">{{ typeText[row.type] || row.type }}</template></el-table-column>
      <el-table-column label="开始"><template #default="{ row }">{{ formatTime(row.startAt) }}</template></el-table-column>
      <el-table-column label="结束"><template #default="{ row }">{{ formatTime(row.endAt) }}</template></el-table-column>
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('campaign:edit')" link type="primary" @click="toggle(row)">{{ row.status === "online" ? "下线" : "上线" }}</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" title="新建活动" width="520px">
    <el-form label-width="120px">
      <el-form-item label="名称"><el-input v-model="form.name" /></el-form-item>
      <el-form-item label="类型">
        <el-select v-model="form.type" style="width: 100%">
          <el-option v-for="(label, value) in typeText" :key="value" :label="label" :value="value" />
        </el-select>
      </el-form-item>
      <el-form-item label="开始"><el-date-picker v-model="form.startAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
      <el-form-item label="结束"><el-date-picker v-model="form.endAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
      <el-form-item v-if="form.type === 'group'" label="成团人数"><el-input-number v-model="form.groupSize" :min="2" /></el-form-item>
      <el-form-item v-if="form.type !== 'referral'" label="活动价"><el-input-number v-model="form.price" :min="0" /></el-form-item>
      <template v-if="form.type === 'referral'">
        <el-form-item label="推荐人积分"><el-input-number v-model="form.referrerPoints" :min="1" /></el-form-item>
        <el-form-item label="被推荐人积分"><el-input-number v-model="form.inviteePoints" :min="0" /></el-form-item>
        <el-form-item label="被推荐人券">
          <el-select v-model="form.inviteeCouponId" clearable placeholder="可不选" style="width: 100%">
            <el-option v-for="item in coupons" :key="item.id" :label="item.name" :value="item.id" />
          </el-select>
        </el-form-item>
      </template>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="referOpen" title="发放转介绍奖励" width="460px">
    <el-form label-width="110px">
      <el-form-item label="活动">
        <el-select v-model="refer.campaignId" style="width: 100%">
          <el-option v-for="row in rows.filter((item) => item.type === 'referral' && item.status === 'online')" :key="row.id" :label="row.name" :value="row.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="推荐人 ID"><el-input v-model="refer.referrerId" /></el-form-item>
      <el-form-item label="被推荐人 ID"><el-input v-model="refer.inviteeId" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="claim">发放</el-button></template>
  </el-dialog>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; margin-bottom: 12px; }
</style>
