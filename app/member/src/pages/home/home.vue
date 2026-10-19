<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, readSession, request, toast } from "../../api";

const home = ref<{ storeName: string; unusedCoupons: number; points: number; campaigns: { id: string; name: string; type: string; startAt?: string; endAt?: string }[]; schedules: { id: string; templateName: string; startAt: string }[] } | null>(null);

onShow(async () => {
  if (!readSession()) {
    uni.reLaunch({ url: "/pages/login/login" });
    return;
  }
  try {
    home.value = await request("GET", "/api/v1/member/home");
  } catch (error) {
    toast(error);
  }
});
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">{{ home?.storeName || "首页" }}</view>
      <view class="row"><text>未用优惠券</text><text>{{ home?.unusedCoupons ?? 0 }}</text></view>
      <view class="row"><text>积分</text><text>{{ home?.points ?? 0 }}</text></view>
    </view>
    <view class="card">
      <view class="title">进行中的活动</view>
      <view v-if="!home?.campaigns?.length" class="muted">暂无活动</view>
      <view v-for="item in home?.campaigns || []" :key="item.id" class="row">
        <text>{{ item.name }}</text>
        <text class="muted">{{ beijing(item.startAt) }}</text>
      </view>
    </view>
    <view class="card">
      <view class="title">即将开课</view>
      <view v-if="!home?.schedules?.length" class="muted">暂无课程</view>
      <view v-for="item in home?.schedules || []" :key="item.id" class="row">
        <text>{{ item.templateName }}</text>
        <text class="muted">{{ beijing(item.startAt) }}</text>
      </view>
    </view>
    <view class="nav">
      <navigator url="/pages/cards/cards">卡包</navigator>
      <navigator url="/pages/entry/entry">入场码</navigator>
      <navigator url="/pages/classes/classes">团课</navigator>
      <navigator url="/pages/pt/pt">私教</navigator>
      <navigator url="/pages/coupons/coupons">优惠券</navigator>
      <navigator url="/pages/points/points">积分</navigator>
      <navigator url="/pages/orders/orders">订单</navigator>
      <navigator url="/pages/contracts/contracts">合同</navigator>
      <navigator url="/pages/profile/profile">我的</navigator>
    </view>
  </view>
</template>
