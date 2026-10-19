<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { useRouter } from "vue-router";
import { ElMessage } from "element-plus";
import { api, can, download } from "../api";

type Member = { id: string; name: string; phone: string; gender: number; status: string; source: string | null; createdAt: string };
type Tag = { id: string; name: string };

const router = useRouter();
const loading = ref(false);
const rows = ref<Member[]>([]);
const total = ref(0);
const tags = ref<Tag[]>([]);
const query = reactive({ keyword: "", status: "", page: 1, pageSize: 20 });
const dialog = ref(false);
const form = reactive({ name: "", phone: "", gender: 1, source: "walk_in", tagIds: [] as string[], remark: "" });

const statusText: Record<string, string> = { active: "正常", blacklist: "黑名单", disabled: "停用" };
const genderText = (value: number) => (value === 1 ? "男" : value === 2 ? "女" : "未知");

async function load() {
  loading.value = true;
  try {
    const data = await api<{ items: Member[]; total: number }>(
      `/admin/members?keyword=${encodeURIComponent(query.keyword)}&status=${query.status}&page=${query.page}&pageSize=${query.pageSize}`
    );
    rows.value = data.items;
    total.value = data.total;
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "加载失败");
  } finally {
    loading.value = false;
  }
}

async function create() {
  try {
    await api("/admin/members", { method: "POST", body: form });
    dialog.value = false;
    ElMessage.success("已新建会员");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function importFile(file: File) {
  const body = new FormData();
  body.append("file", file);
  try {
    const result = await api<{ created: number; skipped: number; errors: string[] }>("/admin/members/import", { method: "POST", body });
    ElMessage.success(`导入 ${result.created} 人，跳过 ${result.skipped} 人`);
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "导入失败");
  }
  return false;
}

onMounted(async () => {
  tags.value = await api<Tag[]>("/admin/member-tags");
  await load();
});
</script>

<template>
  <el-card>
    <div class="toolbar">
      <el-input v-model="query.keyword" placeholder="姓名 / 手机号 / 会员码" clearable style="width: 240px" @keyup.enter="load" />
      <el-select v-model="query.status" placeholder="状态" clearable style="width: 140px" @change="load">
        <el-option label="正常" value="active" />
        <el-option label="黑名单" value="blacklist" />
        <el-option label="停用" value="disabled" />
      </el-select>
      <el-button type="primary" @click="load">查询</el-button>
      <el-button v-if="can('member:create')" type="primary" @click="dialog = true">新建</el-button>
      <el-upload v-if="can('member:import')" :show-file-list="false" :before-upload="importFile" accept=".xlsx,.csv">
        <el-button>导入</el-button>
      </el-upload>
      <el-button v-if="can('member:export')" @click="download(`/admin/members/export?keyword=${encodeURIComponent(query.keyword)}`, 'members.xlsx')">导出</el-button>
    </div>
    <el-table :data="rows" v-loading="loading" @row-click="(row: Member) => router.push(`/members/${row.id}`)">
      <el-table-column prop="name" label="姓名" />
      <el-table-column prop="phone" label="手机号" />
      <el-table-column label="性别"><template #default="{ row }">{{ genderText(row.gender) }}</template></el-table-column>
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
      <el-table-column prop="source" label="来源" />
    </el-table>
    <el-pagination layout="total, prev, pager, next" :total="total" :page-size="query.pageSize" :current-page="query.page" @current-change="(page: number) => { query.page = page; load(); }" />
  </el-card>

  <el-dialog v-model="dialog" title="新建会员" width="480px">
    <el-form label-width="90px">
      <el-form-item label="姓名"><el-input v-model="form.name" /></el-form-item>
      <el-form-item label="手机号"><el-input v-model="form.phone" /></el-form-item>
      <el-form-item label="性别">
        <el-radio-group v-model="form.gender"><el-radio :value="1">男</el-radio><el-radio :value="2">女</el-radio></el-radio-group>
      </el-form-item>
      <el-form-item label="标签">
        <el-select v-model="form.tagIds" multiple style="width: 100%">
          <el-option v-for="tag in tags" :key="tag.id" :label="tag.name" :value="tag.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="备注"><el-input v-model="form.remark" type="textarea" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>
</template>

<style scoped>
.toolbar { display: flex; gap: 8px; margin-bottom: 12px; align-items: center; }
</style>
