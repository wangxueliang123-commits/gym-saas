<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Rule = { id: string; type: string; rate: number | null; amount: number | null; effectiveFrom: string | null };
type Commission = { id: string; employeeName: string; sourceType: string | null; amount: number; month: string };
type Payroll = { id: string; employeeName: string; month: string; base: number; commissionAmount: number; deduction: number; total: number; status: string };

const rules = ref<Rule[]>([]);
const commissions = ref<Commission[]>([]);
const payrolls = ref<Payroll[]>([]);
const month = ref(chinaMonth());
const dialog = ref(false);
const form = reactive({ type: "card_rate", rate: 10, amount: 50 });
const typeText: Record<string, string> = { card_rate: "售卡比例", lesson_amount: "课时固定" };

function chinaMonth() {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Shanghai", year: "numeric", month: "2-digit" }).format(new Date()).slice(0, 7);
}

function ruleText(row: Rule) {
  return row.type === "lesson_amount" ? `${row.amount ?? 0} 元/节` : `${row.rate ?? 0}%`;
}

async function load() {
  rules.value = await api<Rule[]>("/admin/commission-rules");
  commissions.value = await api<Commission[]>(`/admin/commissions?month=${month.value}`);
  payrolls.value = await api<Payroll[]>(`/admin/payrolls?month=${month.value}`);
}

async function createRule() {
  try {
    await api("/admin/commission-rules", {
      method: "POST",
      body: { type: form.type, rate: form.type === "card_rate" ? form.rate : null, amount: form.type === "lesson_amount" ? form.amount : null }
    });
    dialog.value = false;
    ElMessage.success("规则已保存");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function calculate() {
  try {
    const result = await api<{ count: number; total: number }>("/admin/commissions/calculate", { method: "POST", body: { month: month.value } });
    ElMessage.success(`已计算 ${result.count} 笔，合计 ${result.total} 元`);
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "计算失败");
  }
}

async function generate() {
  try {
    await api("/admin/payrolls/generate", { method: "POST", body: { month: month.value } });
    ElMessage.success("工资单已生成");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "生成失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-button v-if="can('commission:edit')" type="primary" @click="dialog = true">新建规则</el-button>
    <el-table :data="rules" style="margin: 12px 0">
      <el-table-column label="类型"><template #default="{ row }">{{ typeText[row.type] || row.type }}</template></el-table-column>
      <el-table-column label="规则"><template #default="{ row }">{{ ruleText(row) }}</template></el-table-column>
    </el-table>
    <div style="display: flex; gap: 8px; align-items: center; margin-bottom: 12px">
      <el-date-picker v-model="month" type="month" value-format="YYYY-MM" @change="load" />
      <el-button v-if="can('commission:edit')" @click="calculate">计算提成</el-button>
      <el-button v-if="can('commission:edit')" type="primary" @click="generate">生成工资单</el-button>
    </div>
    <h3>提成明细</h3>
    <el-table :data="commissions">
      <el-table-column prop="employeeName" label="员工" />
      <el-table-column prop="sourceType" label="来源" />
      <el-table-column prop="amount" label="金额" />
      <el-table-column prop="month" label="月份" />
    </el-table>
    <h3>工资单</h3>
    <el-table :data="payrolls">
      <el-table-column prop="employeeName" label="员工" />
      <el-table-column prop="base" label="底薪" />
      <el-table-column prop="commissionAmount" label="提成" />
      <el-table-column prop="total" label="合计" />
      <el-table-column prop="status" label="状态" />
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" title="提成规则" width="420px">
    <el-form label-width="90px">
      <el-form-item label="类型">
        <el-select v-model="form.type" style="width: 100%">
          <el-option v-for="(label, value) in typeText" :key="value" :label="label" :value="value" />
        </el-select>
      </el-form-item>
      <el-form-item v-if="form.type === 'card_rate'" label="比例 %"><el-input-number v-model="form.rate" :min="0" :max="100" /></el-form-item>
      <el-form-item v-else label="每节金额"><el-input-number v-model="form.amount" :min="0" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="createRule">保存</el-button></template>
  </el-dialog>
</template>
