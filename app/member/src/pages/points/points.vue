<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, request, toast } from "../../api";

const balance = ref(0);
const items = ref<{ id: string; change: number; reason?: string; createdAt: string }[]>([]);

onShow(async () => {
  try {
    const data = await request<{ balance: number; items: typeof items.value }>("GET", "/api/v1/member/points");
    balance.value = data.balance;
    items.value = data.items;
  } catch (error) {
    toast(error);
  }
});
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">当前积分 {{ balance }}</view>
      <view v-for="item in items" :key="item.id" class="row">
        <text>{{ item.reason || "积分变动" }} {{ item.change }}</text>
        <text class="muted">{{ beijing(item.createdAt) }}</text>
      </view>
    </view>
  </view>
</template>
