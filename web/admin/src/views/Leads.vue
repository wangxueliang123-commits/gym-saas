<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRouter } from "vue-router";
import { ElMessage } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Lead = { id: string; name: string; phone: string | null; source: string | null; ownerName: string | null; stage: string; nextFollowAt: string | null };
type Funnel = { stage: string; count: number };
const stages: Record<string, string> = { new: "新线索", following: "跟进中", trial: "体验", won: "已成交", lost: "已流失", pool: "公海" };

const router = useRouter();
const rows = ref<Lead[]>([]);
const total = ref(0);
const funnel = ref<Funnel[]>([]);
const query = reactive({ keyword: "", stage: "", page: 1, pageSize: 20 });
const dialog = ref(false);
const form = reactive({ name: "", phone: "", source: "walk_in" });

async function load() {
  const data = await api<{ items: Lead[]; total: number }>(
    `/admin/leads?keyword=${encodeURIComponent(query.keyword)}&stage=${query.stage}&page=${query.page}&pageSize=${query.pageSize}`
  );
  rows.value = data.items;
  total.value = data.total;
  funnel.value = await api<Funnel[]>("/admin/leads/funnel");
}

async function create() {
  try {
    await api("/admin/leads", { method: "POST", body: form });
    dialog.value = false;
    ElMessage.success("线索已录入");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <div class="funnel">
      <div v-for="item in funnel" :key="item.stage" class="stage">
        <strong>{{ item.count }}</strong>
        <span>{{ stages[item.stage] || item.stage }}</span>
      </div>
    </div>
    <div class="toolbar">
      <el-input v-model="query.keyword" placeholder="姓名 / 手机号" clearable style="width: 220px" @keyup.enter="load" />
      <el-select v-model="query.stage" placeholder="阶段" clearable style="width: 140px" @change="load">
        <el-option v-for="(label, value) in stages" :key="value" :label="label" :value="value" />
      </el-select>
      <el-button type="primary" @click="load">查询</el-button>
      <el-button v-if="can('sales:edit')" type="primary" @click="dialog = true">录入线索</el-button>
    </div>
    <el-table :data="rows" @row-click="(row: Lead) => router.push(`/leads/${row.id}`)">
      <el-table-column prop="name" label="姓名" />
      <el-table-column prop="phone" label="手机号" />
      <el-table-column prop="source" label="来源" />
      <el-table-column prop="ownerName" label="销售" />
      <el-table-column label="阶段"><template #default="{ row }">{{ stages[row.stage] || row.stage }}</template></el-table-column>
      <el-table-column label="下次跟进"><template #default="{ row }">{{ formatBeijing(row.nextFollowAt) }}</template></el-table-column>
    </el-table>
    <el-pagination layout="total, prev, pager, next" :total="total" :page-size="query.pageSize" :current-page="query.page" @current-change="(page: number) => { query.page = page; load(); }" />
  </el-card>
  <el-dialog v-model="dialog" title="录入线索" width="460px">
    <el-form label-width="80px">
      <el-form-item label="姓名"><el-input v-model="form.name" /></el-form-item>
      <el-form-item label="手机号"><el-input v-model="form.phone" /></el-form-item>
      <el-form-item label="来源"><el-input v-model="form.source" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>
</template>

<style scoped>
.funnel, .toolbar { display: flex; gap: 12px; margin-bottom: 12px; align-items: center; flex-wrap: wrap; }
.stage { min-width: 72px; background: #f8fafc; border-radius: 8px; padding: 8px 10px; display: flex; flex-direction: column; }
</style>
