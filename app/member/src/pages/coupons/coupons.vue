<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, request, toast } from "../../api";

const items = ref<{ id: string; name: string; value: number; status: string; validTo?: string }[]>([]);

onShow(async () => {
  try {
    items.value = await request("GET", "/api/v1/member/coupons");
  } catch (error) {
    toast(error);
  }
});
</script>

<template>
  <view class="page">
    <view v-if="!items.length" class="card muted">暂无优惠券</view>
    <view v-for="item in items" :key="item.id" class="card">
      <view class="title">{{ item.name }}</view>
      <view class="row"><text>面额 {{ item.value }} 元</text><text>{{ item.status }}</text></view>
      <view class="muted">有效至 {{ beijing(item.validTo) || "不限" }}</view>
    </view>
  </view>
</template>
