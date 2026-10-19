<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { clearSession, request, toast } from "../../api";

const name = ref("");
const phone = ref("");
const gender = ref(0);
const needBind = ref(false);
const bindPhone = ref("");

async function load() {
  try {
    const profile = await request<{ name: string; phone?: string; gender: number; needBindPhone: boolean }>("GET", "/api/v1/member/profile");
    name.value = profile.name;
    phone.value = profile.phone || "";
    gender.value = profile.gender;
    needBind.value = profile.needBindPhone;
  } catch (error) {
    toast(error);
  }
}

async function save() {
  try {
    await request("PUT", "/api/v1/member/profile", { name: name.value, gender: gender.value });
    uni.showToast({ title: "已保存", icon: "none" });
  } catch (error) {
    toast(error);
  }
}

async function bind() {
  try {
    await request("POST", "/api/v1/member/auth/bind-phone", { phone: bindPhone.value });
    await load();
  } catch (error) {
    toast(error);
  }
}

function logout() {
  clearSession();
  uni.reLaunch({ url: "/pages/login/login" });
}

onShow(load);
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">个人资料</view>
      <input v-model="name" placeholder="姓名" />
      <view class="muted" style="margin-top: 12rpx;">手机号 {{ phone || "未绑定" }}</view>
      <button @click="save">保存</button>
    </view>
    <view v-if="needBind" class="card">
      <view class="title">绑定手机号</view>
      <input v-model="bindPhone" type="number" maxlength="11" placeholder="手机号" />
      <button @click="bind">绑定</button>
    </view>
    <button class="ghost" @click="logout">退出</button>
  </view>
</template>
