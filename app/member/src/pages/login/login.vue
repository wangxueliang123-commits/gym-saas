<script setup lang="ts">
import { ref } from "vue";
import { request, saveSession, toast } from "../../api";

const tenantCode = ref("fitpro");
const phone = ref("");
const code = ref("000000");

async function enter(token: string, name: string) {
  saveSession({ token, storeId: "", name });
  const stores = await request<{ id: string; name: string }[]>("GET", "/api/v1/member/stores");
  saveSession({ token, storeId: stores[0]?.id || "", name });
  uni.reLaunch({ url: "/pages/home/home" });
}

async function phoneLogin() {
  try {
    const data = await request<{ accessToken: string; name: string }>("POST", "/api/v1/member/auth/phone-login", {
      tenantCode: tenantCode.value,
      phone: phone.value,
      code: code.value
    });
    await enter(data.accessToken, data.name);
  } catch (error) {
    toast(error);
  }
}

async function wxLogin() {
  try {
    const data = await request<{ accessToken: string; name: string; needBindPhone: boolean }>("POST", "/api/v1/member/auth/wx-login", {
      tenantCode: tenantCode.value,
      code: `h5-${Date.now()}`
    });
    await enter(data.accessToken, data.name);
    if (data.needBindPhone)
      uni.showToast({ title: "请在个人中心绑定手机号", icon: "none" });
  } catch (error) {
    toast(error);
  }
}
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">会员登录</view>
      <view class="muted">手机验证码为桩，开发环境使用 000000。微信登录不访问微信服务器。</view>
      <input v-model="tenantCode" placeholder="租户编码" />
      <input v-model="phone" type="number" maxlength="11" placeholder="手机号" />
      <input v-model="code" maxlength="6" placeholder="验证码" />
      <button @click="phoneLogin">手机号登录</button>
      <button class="ghost" @click="wxLogin">微信登录</button>
    </view>
  </view>
</template>
