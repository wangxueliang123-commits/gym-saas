<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, request, toast } from "../../api";

const cards = ref<{ id: string; cardNo: string; cardTypeName?: string; kind?: string; remainTimes?: number; endAt?: string; status: string }[]>([]);

onShow(async () => {
  try {
    cards.value = await request("GET", "/api/v1/member/cards");
  } catch (error) {
    toast(error);
  }
});
</script>

<template>
  <view class="page">
    <view v-if="!cards.length" class="card muted">还没有会员卡</view>
    <view v-for="item in cards" :key="item.id" class="card">
      <view class="title">{{ item.cardTypeName || item.cardNo }}</view>
      <view class="muted">{{ item.kind }} · {{ item.status }}</view>
      <view class="row"><text>剩余次数</text><text>{{ item.remainTimes ?? "—" }}</text></view>
      <view class="row"><text>到期</text><text>{{ beijing(item.endAt) || "—" }}</text></view>
    </view>
  </view>
</template>
