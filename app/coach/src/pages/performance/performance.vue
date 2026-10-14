<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { request, toast } from "../../api";

const data = ref<{ month: string; completedLessons: number; classSessions: number; commissionAmount: number; items: { id: string; sourceType?: string; amount: number }[] } | null>(null);

onShow(async () => {
  try {
    data.value = await request("GET", "/api/v1/coach/performance");
  } catch (error) {
    toast(error);
  }
});
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">{{ data?.month }} 业绩</view>
      <view class="row"><text>完成私教</text><text>{{ data?.completedLessons ?? 0 }}</text></view>
      <view class="row"><text>团课节数</text><text>{{ data?.classSessions ?? 0 }}</text></view>
      <view class="row"><text>已入账提成</text><text>{{ data?.commissionAmount ?? 0 }} 元</text></view>
      <view v-for="item in data?.items || []" :key="item.id" class="row">
        <text>{{ item.sourceType || "提成" }}</text>
        <text>{{ item.amount }}</text>
      </view>
    </view>
  </view>
</template>
