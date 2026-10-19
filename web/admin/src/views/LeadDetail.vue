<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRoute } from "vue-router";
import { ElMessage, ElMessageBox } from "element-plus";
import { api, can, formatBeijing } from "../api";

type Lead = { id: string; name: string; phone: string | null; source: string | null; ownerId: string | null; ownerName: string | null; stage: string; nextFollowAt: string | null };
type Follow = { id: string; content: string; method: string | null; followAt: string };
type Owner = { id: string; name: string; position: string | null };
type Detail = { lead: Lead; followUps: Follow[] };

const stages: Record<string, string> = { new: "新线索", following: "跟进中", trial: "体验", won: "已成交", lost: "已流失", pool: "公海" };
const methods: Record<string, string> = { phone: "电话", wechat: "微信", visit: "到店" };
const route = useRoute();
const detail = ref<Detail | null>(null);
const owners = ref<Owner[]>([]);
const ownerId = ref("");
const follow = reactive({ content: "", method: "phone", nextFollowAt: "" });

async function load() {
  detail.value = await api<Detail>(`/admin/leads/${route.params.id}`);
  ownerId.value = detail.value.lead.ownerId ?? "";
  if (can("sales:edit")) owners.value = await api<Owner[]>("/admin/leads/owners");
}

async function saveStage(stage: string) {
  if (!detail.value) return;
  const lead = detail.value.lead;
  await api(`/admin/leads/${lead.id}`, {
    method: "PUT",
    body: { name: lead.name, phone: lead.phone, source: lead.source, stage, nextFollowAt: lead.nextFollowAt }
  });
  ElMessage.success("阶段已更新");
  await load();
}

async function assign() {
  await api(`/admin/leads/${route.params.id}/assign`, { method: "POST", body: { ownerId: ownerId.value } });
  ElMessage.success("已分配");
  await load();
}

async function addFollow() {
  try {
    await api(`/admin/leads/${route.params.id}/follow-ups`, {
      method: "POST",
      body: { content: follow.content, method: follow.method, nextFollowAt: follow.nextFollowAt || null }
    });
    follow.content = "";
    ElMessage.success("已记录跟进");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function convert() {
  await ElMessageBox.confirm("转化后会按线索姓名和手机号创建会员。", "转为会员");
  const result = await api<{ memberId: string }>(`/admin/leads/${route.params.id}/convert`, { method: "POST" });
  ElMessage.success(`已转化为会员 ${result.memberId}`);
  await load();
}

onMounted(load);
</script>

<template>
  <el-card v-if="detail">
    <template #header>
      <div class="header">
        <span>{{ detail.lead.name }} · {{ stages[detail.lead.stage] || detail.lead.stage }}</span>
        <el-button v-if="can('sales:edit') && detail.lead.stage !== 'won'" @click="saveStage('trial')">标记体验</el-button>
        <el-button v-if="can('sales:edit') && detail.lead.stage !== 'won'" @click="saveStage('lost')">标记流失</el-button>
        <el-button v-if="can('sales:edit') && detail.lead.stage !== 'won' && detail.lead.stage !== 'pool'" @click="saveStage('pool')">放入公海</el-button>
        <el-button v-if="can('sales:edit') && detail.lead.stage !== 'won'" type="primary" @click="convert">转为会员</el-button>
      </div>
    </template>
    <el-descriptions :column="2" border>
      <el-descriptions-item label="手机号">{{ detail.lead.phone }}</el-descriptions-item>
      <el-descriptions-item label="来源">{{ detail.lead.source }}</el-descriptions-item>
      <el-descriptions-item label="销售">{{ detail.lead.ownerName }}</el-descriptions-item>
      <el-descriptions-item label="下次跟进">{{ formatBeijing(detail.lead.nextFollowAt) }}</el-descriptions-item>
    </el-descriptions>

    <div v-if="can('sales:edit') && detail.lead.stage !== 'won'" class="assign">
      <el-select v-model="ownerId" placeholder="选择销售" style="width: 220px">
        <el-option v-for="owner in owners" :key="owner.id" :label="owner.name" :value="owner.id" />
      </el-select>
      <el-button @click="assign">分配</el-button>
    </div>

    <h3>跟进</h3>
    <el-form v-if="can('sales:edit') && detail.lead.stage !== 'won'" inline>
      <el-form-item label="方式">
        <el-select v-model="follow.method" style="width: 120px">
          <el-option v-for="(label, value) in methods" :key="value" :label="label" :value="value" />
        </el-select>
      </el-form-item>
      <el-form-item label="内容"><el-input v-model="follow.content" style="width: 280px" /></el-form-item>
      <el-button type="primary" @click="addFollow">记录</el-button>
    </el-form>
    <el-table :data="detail.followUps">
      <el-table-column label="方式"><template #default="{ row }">{{ methods[row.method] || row.method }}</template></el-table-column>
      <el-table-column prop="content" label="内容" />
      <el-table-column label="时间"><template #default="{ row }">{{ formatBeijing(row.followAt) }}</template></el-table-column>
    </el-table>
  </el-card>
</template>

<style scoped>
.header, .assign { display: flex; gap: 8px; align-items: center; flex-wrap: wrap; }
.assign { margin-top: 16px; }
h3 { margin-top: 20px; }
</style>
