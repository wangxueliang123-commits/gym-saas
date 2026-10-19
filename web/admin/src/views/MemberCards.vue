<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRouter } from "vue-router";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Card = { id: string; memberId: string; cardNo: string; cardTypeName: string | null; status: string; remainTimes: number | null; endAt: string | null };
type CardType = { id: string; name: string; price: number; status: string };
const router = useRouter();
const rows = ref<Card[]>([]);
const types = ref<CardType[]>([]);
const expiring = ref(false);
const dialog = ref(false);
const form = reactive({ memberId: "", cardTypeId: "", activateMode: "immediate", channel: "cash", amount: 0 });

async function load() {
  rows.value = await api<Card[]>(`/admin/member-cards?expiringSoon=${expiring.value}`);
  types.value = await api<CardType[]>("/admin/card-types");
}

function pickType() {
  const type = types.value.find((item) => item.id === form.cardTypeId);
  form.amount = type?.price ?? 0;
}

async function openCard() {
  try {
    await api("/admin/member-cards", {
      method: "POST",
      idempotent: true,
      body: {
        memberId: form.memberId,
        cardTypeId: form.cardTypeId,
        activateMode: form.activateMode,
        couponId: null,
        payments: [{ channel: form.channel, amount: form.amount }]
      }
    });
    dialog.value = false;
    ElMessage.success("已开卡");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "开卡失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <div class="toolbar">
      <el-checkbox v-model="expiring" @change="load">即将到期</el-checkbox>
      <el-button v-if="can('card:open')" type="primary" @click="dialog = true">开卡</el-button>
    </div>
    <el-table :data="rows" @row-click="(row: Card) => router.push(`/member-cards/${row.id}`)">
      <el-table-column prop="cardNo" label="卡号" />
      <el-table-column prop="cardTypeName" label="卡种" />
      <el-table-column prop="status" label="状态" />
      <el-table-column prop="remainTimes" label="剩余次数" />
      <el-table-column label="到期"><template #default="{ row }">{{ formatBeijing(row.endAt) }}</template></el-table-column>
    </el-table>
  </el-card>
  <el-dialog v-model="dialog" title="开卡" width="480px">
    <el-form label-width="90px">
      <el-form-item label="会员 ID"><el-input v-model="form.memberId" /></el-form-item>
      <el-form-item label="卡种">
        <el-select v-model="form.cardTypeId" @change="pickType">
          <el-option v-for="type in types.filter((item) => item.status === 'active')" :key="type.id" :label="`${type.name} / ${type.price}`" :value="type.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="开卡方式">
        <el-select v-model="form.activateMode">
          <el-option label="立即开卡" value="immediate" />
          <el-option label="首次签到" value="first_checkin" />
        </el-select>
      </el-form-item>
      <el-form-item label="渠道">
        <el-select v-model="form.channel">
          <el-option label="现金" value="cash" /><el-option label="微信" value="wechat" /><el-option label="支付宝" value="alipay" /><el-option label="POS" value="pos" />
        </el-select>
      </el-form-item>
      <el-form-item label="金额"><el-input-number v-model="form.amount" :min="0" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="openCard">确认开卡</el-button></template>
  </el-dialog>
</template>

<style scoped>
.toolbar { display: flex; gap: 12px; margin-bottom: 12px; align-items: center; }
</style>
