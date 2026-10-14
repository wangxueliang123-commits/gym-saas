<script setup lang="ts">
import { onMounted, reactive, ref } from "vue";
import { ElMessage } from "element-plus";
import { api, can } from "../api";

type Device = {
  id: string;
  type: string;
  brand: string | null;
  ip: string | null;
  port: number | null;
  status: string;
  hasSecret: boolean;
  secret: string | null;
};

const rows = ref<Device[]>([]);
const dialog = ref(false);
const secret = ref("");
const form = reactive({ type: "gate", brand: "", ip: "", port: undefined as number | undefined });
const typeText: Record<string, string> = { gate: "闸机", face: "人脸", access: "门禁", locker: "柜控" };
const statusText: Record<string, string> = { active: "正常", online: "在线", disabled: "停用" };

async function load() {
  rows.value = await api<Device[]>("/admin/devices");
}

async function create() {
  try {
    const created = await api<Device>("/admin/devices", {
      method: "POST",
      body: { type: form.type, brand: form.brand || null, ip: form.ip || null, port: form.port ?? null }
    });
    secret.value = created.secret ?? "";
    dialog.value = false;
    ElMessage.success("设备已创建");
    await load();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "保存失败");
  }
}

async function openGate(row: Device) {
  try {
    await api(`/admin/devices/${row.id}/open`, { method: "POST" });
    ElMessage.success("已发送开门");
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "开门失败");
  }
}

async function syncFaces(row: Device) {
  try {
    await api(`/admin/devices/${row.id}/sync-faces`, { method: "POST" });
    ElMessage.success("已通知同步人脸");
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : "同步失败");
  }
}

onMounted(load);
</script>

<template>
  <el-card>
    <el-alert
      v-if="secret"
      type="warning"
      :closable="false"
      show-icon
      style="margin-bottom: 12px"
      :title="`设备密钥（仅显示一次）：${secret}`"
    />
    <p class="hint">闸机客户端订阅 /hubs/device，接收 openGate 与 syncFaces。</p>
    <el-button v-if="can('device:edit')" type="primary" style="margin-bottom: 12px" @click="dialog = true">新建设备</el-button>
    <el-table :data="rows">
      <el-table-column label="类型"><template #default="{ row }">{{ typeText[row.type] || row.type }}</template></el-table-column>
      <el-table-column prop="brand" label="品牌" />
      <el-table-column prop="ip" label="地址" />
      <el-table-column label="状态"><template #default="{ row }">{{ statusText[row.status] || row.status }}</template></el-table-column>
      <el-table-column label="密钥"><template #default="{ row }">{{ row.hasSecret ? "已配置" : "未配置" }}</template></el-table-column>
      <el-table-column label="操作" width="180">
        <template #default="{ row }">
          <el-button v-if="can('device:edit')" link type="primary" @click="openGate(row)">远程开门</el-button>
          <el-button v-if="can('device:edit')" link type="primary" @click="syncFaces(row)">同步人脸</el-button>
        </template>
      </el-table-column>
    </el-table>
  </el-card>

  <el-dialog v-model="dialog" title="新建设备" width="460px">
    <el-form label-width="80px">
      <el-form-item label="类型">
        <el-select v-model="form.type" style="width: 100%">
          <el-option v-for="(label, value) in typeText" :key="value" :label="label" :value="value" />
        </el-select>
      </el-form-item>
      <el-form-item label="品牌"><el-input v-model="form.brand" /></el-form-item>
      <el-form-item label="地址"><el-input v-model="form.ip" /></el-form-item>
      <el-form-item label="端口"><el-input-number v-model="form.port" :min="1" :max="65535" /></el-form-item>
    </el-form>
    <template #footer><el-button type="primary" @click="create">保存</el-button></template>
  </el-dialog>
</template>

<style scoped>
.hint { color: #667; margin: 0 0 12px; }
</style>
