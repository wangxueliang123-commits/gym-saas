<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, beijingToIso, can, formatBeijing } from "../api";

type Coupon = {
  id: string; name: string; type: string; value: number; threshold: number;
  validFrom: string | null; validTo: string | null; status: string; issued: number; unused: number;
};

const rows = ref<Coupon[]>([]);
const dialog = ref(false);
const issueOpen = ref(false);
const form = reactive({ name: "", type: "cash", value: 10, threshold: 0, validFrom: "", validTo: "" });
const issue = reactive({ couponId: "", memberId: "" });
const typeText: Record<string, string> = { cash: "代金券", discount: "折扣券" };

function benefit(row: Coupon) {
  return row.type === "discount" ? `减 ${row.value}%` : `减 ${row.value} 元`;
}

async function load() {
  rows.value = await api<Coupon[]>("/admin/coupons");
}

async function create() {
  try {
    await api("/admin/coupons", {
      method: "POST",
      body: {
        name: form.name,
        type: form.type,
        value: form.value,
        threshold: form.threshold,
        validFrom: form.validFrom ? beijingToIso(form.validFrom) : null,
        validTo: form.validTo ? beijingToIso(form.validTo) : null
      }
    });
    dialog.value = false;
    ElMessage.success("优惠券已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

function openIssue(row: Coupon) {
  issue.couponId = row.id;
  issue.memberId = "";
  issueOpen.value = true;
}

async function submitIssue() {
  try {
    await api(`/admin/coupons/${issue.couponId}/issue`, { method: "POST", body: { memberIds: [issue.memberId] } });
    issueOpen.value = false;
    ElMessage.success("已发券");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "发券失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-button v-if="can('coupon:issue')" type="primary" style="margin-bottom: 12px" @click="dialog = true">新建优惠券</el-button>
    <el-table :data="rows">
      <el-table-column prop="name" label="名称" />
      <el-table-column label="类型"><template #default="{ row }">{{ typeText[row.type] || row.type }}</template></el-table-column>
      <el-table-column label="开始"><template #default="{ row }">{{ formatBeijing(row.validFrom) }}</template></el-table-column>
      <el-table-column label="结束"><template #default="{ row }">{{ formatBeijing(row.validTo) }}</template></el-table-column>
      <el-table-column label="优惠"><template #default="{ row }">{{ benefit(row) }}</template></el-table-column>
      <el-table-column prop="threshold" label="门槛" />
      <el-table-column prop="issued" label="已发" />
      <el-table-column prop="unused" label="未使用" />
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('coupon:issue')" link type="primary" @click="openIssue(row)">发券</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" title="新建优惠券" width="480px">
    <el-form label-width="90px">
      <el-form-item label="名称"><el-input v-model="form.name" /></el-form-item>
      <el-form-item label="类型">
        <el-select v-model="form.type" style="width: 100%">
          <el-option v-for="(label, value) in typeText" :key="value" :label="label" :value="value" />
        </el-select>
      </el-form-item>
      <el-form-item :label="form.type === 'discount' ? '减免百分比' : '减免金额'">
        <el-input-number v-model="form.value" :min="1" :max="form.type === 'discount' ? 99 : 100000" />
      </el-form-item>
      <el-form-item label="门槛"><el-input-number v-model="form.threshold" :min="0" /></el-form-item>
      <el-form-item label="开始"><el-date-picker v-model="form.validFrom" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
      <el-form-item label="结束"><el-date-picker v-model="form.validTo" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="issueOpen" title="发券" width="420px">
    <el-form label-width="90px">
      <el-form-item label="会员 ID"><el-input v-model="issue.memberId" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="submitIssue">发放</el-button></template>
  </el-dialog>
</template>
