<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Template = { id: string; name: string; content: string | null; status: string };
type Contract = { id: string; memberName: string; templateName: string | null; fileUrl: string | null; signedAt: string | null; status: string };

const templates = ref<Template[]>([]);
const rows = ref<Contract[]>([]);
const templateOpen = ref(false);
const contractOpen = ref(false);
const templateForm = reactive({ name: "", content: "" });
const contractForm = reactive({ memberId: "", templateId: "" });

async function load() {
  templates.value = await api<Template[]>("/admin/contract-templates");
  rows.value = await api<Contract[]>("/admin/contracts");
}

async function createTemplate() {
  try {
    await api("/admin/contract-templates", { method: "POST", body: { name: templateForm.name, content: templateForm.content } });
    templateOpen.value = false;
    templateForm.name = "";
    templateForm.content = "";
    ElMessage.success("模板已保存");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function createContract() {
  try {
    await api("/admin/contracts", { method: "POST", body: { memberId: contractForm.memberId, templateId: contractForm.templateId } });
    contractOpen.value = false;
    ElMessage.success("合同已发起");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "发起失败");
  }
}

async function sign(row: Contract) {
  try {
    const signed = await api<Contract>(`/admin/contracts/${row.id}/sign`, { method: "POST" });
    ElMessage.success(`已签署，地址 ${signed.fileUrl}`);
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "签署失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-button v-if="can('contract:edit')" type="primary" @click="templateOpen = true">新建模板</el-button>
    <el-button v-if="can('contract:edit')" @click="contractOpen = true">发起合同</el-button>
    <h3>模板</h3>
    <el-table :data="templates">
      <el-table-column prop="name" label="名称" />
      <el-table-column prop="status" label="状态" />
    </el-table>
    <h3>合同</h3>
    <el-table :data="rows">
      <el-table-column prop="memberName" label="会员" />
      <el-table-column prop="templateName" label="模板" />
      <el-table-column label="状态"><template #default="{ row }">{{ row.status === "signed" ? "已签署" : "草稿" }}</template></el-table-column>
      <el-table-column prop="fileUrl" label="签署地址" />
      <el-table-column label="操作">
        <template #default="{ row }">
          <el-button v-if="can('contract:edit') && row.status !== 'signed'" link type="primary" @click="sign(row)">签署</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="templateOpen" title="合同模板" width="520px">
    <el-form label-width="80px">
      <el-form-item label="名称"><el-input v-model="templateForm.name" /></el-form-item>
      <el-form-item label="正文"><el-input v-model="templateForm.content" type="textarea" :rows="5" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="createTemplate">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="contractOpen" title="发起合同" width="420px">
    <el-form label-width="80px">
      <el-form-item label="会员 ID"><el-input v-model="contractForm.memberId" /></el-form-item>
      <el-form-item label="模板">
        <el-select v-model="contractForm.templateId" style="width: 100%">
          <el-option v-for="item in templates" :key="item.id" :label="item.name" :value="item.id" />
        </el-select>
      </el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="createContract">发起</el-button></template>
  </el-dialog>
</template>
