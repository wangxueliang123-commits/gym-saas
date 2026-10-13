<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, request, toast } from "../../api";

const code = ref("");
const expireAt = ref("");

async function refresh() {
  try {
    const data = await request<{ code: string; expireAt: string }>("GET", "/api/v1/member/entry-code");
    code.value = data.code;
    expireAt.value = data.expireAt;
  } catch (error) {
    toast(error);
  }
}

onShow(refresh);
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">动态入场码</view>
      <view class="muted">30 秒内有效，闸机扫码后作废。</view>
      <view style="font-size: 56rpx; letter-spacing: 4rpx; text-align: center; margin: 28rpx 0;">{{ code }}</view>
      <view class="muted" style="text-align: center;">有效至 {{ beijing(expireAt) }}</view>
      <button @click="refresh">刷新入场码</button>
    </view>
  </view>
</template>
