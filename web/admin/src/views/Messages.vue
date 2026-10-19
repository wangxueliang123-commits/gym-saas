<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Template = { id: string; name: string; channel: string; content: string; status: string };
type Send = { id: string; templateName: string; memberName: string | null; channel: string; target: string | null; status: string; providerRef: string | null; createdAt: string };

const templates = ref<Template[]>([]);
const sends = ref<Send[]>([]);
const dialog = ref(false);
const broadcastOpen = ref(false);
const form = reactive({ name: "", channel: "sms", content: "" });
const broadcast = reactive({ templateId: "", memberIds: "" });
const channelText: Record<string, string> = { sms: "短信", wechat: "微信订阅消息" };
const statusText: Record<string, string> = { sent: "已记录", failed: "失败" };

async function load() {
  templates.value = await api<Template[]>("/admin/message-templates");
  sends.value = await api<Send[]>("/admin/message-sends");
}

async function create() {
  try {
    await api("/admin/message-templates", { method: "POST", body: form });
    dialog.value = false;
    form.name = "";
    form.content = "";
    ElMessage.success("模板已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function send() {
  try {
    const memberIds = broadcast.memberIds.split(/[\s,，]+/).filter(Boolean);
    const result = await api<{ sent: number; failed: number }>("/admin/messages/broadcast", {
      method: "POST",
      body: { templateId: broadcast.templateId, memberIds }
    });
    broadcastOpen.value = false;
    ElMessage.success(`已记录 ${result.sent} 条，失败 ${result.failed} 条`);
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "发送失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <template #header>消息模板</template>
    <p class="hint">短信和微信订阅消息目前只记录发送请求，供应商接口尚未接入。</p>
    <div v-if="can('message:send')" class="toolbar">
      <el-button type="primary" @click="dialog = true">新建模板</el-button>
      <el-button @click="broadcastOpen = true">群发</el-button>
    </div>
    <el-table :data="templates">
      <el-table-column prop="name" label="名称" />
      <el-table-column label="渠道"><template #default="{ row }">{{ channelText[row.channel] || row.channel }}</template></el-table-column>
      <el-table-column prop="content" label="内容" />
    </el-table>
  </el-card>
  <el-card style="margin-top: 16px">
    <template #header>发送记录</template>
    <el-table :data="sends">
      <el-table-column prop="templateName" label="模板" />
      <el-table-column prop="memberName" label="会员" />
      <el-table-column label="渠道"><template #default="{ row }">{{ channelText[row.channel] || row.channel }}</template></el-table-column>
      <el-table-column prop="target" label="目标" />
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
      <el-table-column prop="providerRef" label="回执" />
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" title="新建模板" width="480px">
    <el-form label-width="80px">
      <el-form-item label="名称"><el-input v-model="form.name" /></el-form-item>
      <el-form-item label="渠道">
        <el-select v-model="form.channel" style="width: 100%">
          <el-option v-for="(label, value) in channelText" :key="value" :label="label" :value="value" />
        </el-select>
      </el-form-item>
      <el-form-item label="内容"><el-input v-model="form.content" type="textarea" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>

  <el-dialog v-model="broadcastOpen" title="群发" width="480px">
    <el-form label-width="90px">
      <el-form-item label="模板">
        <el-select v-model="broadcast.templateId" style="width: 100%">
          <el-option v-for="item in templates" :key="item.id" :label="item.name" :value="item.id" />
        </el-select>
      </el-form-item>
      <el-form-item label="会员 ID"><el-input v-model="broadcast.memberIds" placeholder="多个 ID 用逗号分隔" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="send">发送</el-button></template>
  </el-dialog>
</template>

<style scoped>
.hint { color: #667; margin: 0 0 12px; }
.toolbar { display: flex; gap: 8px; margin-bottom: 12px; }
</style>
