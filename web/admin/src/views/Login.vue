<script setup lang="ts">
import { reactive, ref } from "vue";
import { useRouter } from "vue-router";
import { ElMessage } from "element-plus";

const router = useRouter();
const loading = ref(false);
const form = reactive({
  tenantCode: "fitpro",
  userName: "frontdesk01",
  password: ""
});

async function submit() {
  loading.value = true;
  try {
    const response = await fetch("/api/v1/auth/login", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(form)
    });
    const body = await response.json();
    if (!response.ok || body.code !== 0) {
      ElMessage.error(body.message ?? "登录失败");
      return;
    }
    sessionStorage.setItem("accessToken", body.data.accessToken);
    ElMessage.success("登录成功");
    await router.push("/home");
  } catch {
    ElMessage.error("无法连接 API，请确认后端已在 http://localhost:5080 启动");
  } finally {
    loading.value = false;
  }
}
</script>

<template>
  <div class="page">
    <el-card class="card">
      <h1>健身房管理后台</h1>
      <p>多租户 SaaS 骨架。开发环境可用 fitpro / frontdesk01。</p>
      <el-form label-position="top" @submit.prevent="submit">
        <el-form-item label="租户编码">
          <el-input v-model="form.tenantCode" />
        </el-form-item>
        <el-form-item label="用户名">
          <el-input v-model="form.userName" />
        </el-form-item>
        <el-form-item label="密码">
          <el-input v-model="form.password" type="password" show-password />
        </el-form-item>
        <el-button type="primary" native-type="submit" :loading="loading" style="width: 100%">
          登录
        </el-button>
      </el-form>
    </el-card>
  </div>
</template>

<style scoped>
.page {
  min-height: 100vh;
  display: grid;
  place-items: center;
  background: #f4f6f8;
}
.card {
  width: 380px;
}
h1 {
  margin: 0 0 8px;
  font-size: 22px;
}
p {
  color: #667;
  margin-bottom: 16px;
}
</style>
