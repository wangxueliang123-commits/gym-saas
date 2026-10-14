<script setup lang="ts">
import { ref } from "vue";
import { request, saveSession, toast } from "../../api";

const tenantCode = ref("fitpro");
const userName = ref("coach01");
const password = ref("");

async function login() {
  try {
    const data = await request<{ accessToken: string }>("POST", "/api/v1/auth/login", {
      tenantCode: tenantCode.value,
      userName: userName.value,
      password: password.value
    });
    saveSession({ token: data.accessToken, storeId: "", name: userName.value });
    const me = await request<{ displayName?: string; stores: { id: string }[] }>("GET", "/api/v1/auth/me");
    saveSession({ token: data.accessToken, storeId: me.stores[0]?.id || "", name: me.displayName || userName.value });
    uni.reLaunch({ url: "/pages/today/today" });
  } catch (error) {
    toast(error);
  }
}
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">教练登录</view>
      <view class="muted">使用员工账号。演示教练为 coach01。</view>
      <input v-model="tenantCode" placeholder="租户编码" />
      <input v-model="userName" placeholder="用户名" />
      <input v-model="password" password placeholder="密码" />
      <button @click="login">登录</button>
    </view>
  </view>
</template>
