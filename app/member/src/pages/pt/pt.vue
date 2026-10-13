<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, request, toast } from "../../api";

const coaches = ref<{ id: string; name: string }[]>([]);
const slots = ref<{ startAt: string }[]>([]);
const coachId = ref("");

onShow(async () => {
  try {
    coaches.value = await request("GET", "/api/v1/member/coaches");
  } catch (error) {
    toast(error);
  }
});

async function pick(id: string) {
  coachId.value = id;
  try {
    slots.value = await request("GET", `/api/v1/member/coaches/${id}/slots`);
  } catch (error) {
    toast(error);
  }
}

async function book(startAt: string) {
  try {
    await request("POST", "/api/v1/member/pt-lessons", { coachId: coachId.value, startAt, note: "小程序预约" });
    uni.showToast({ title: "已预约私教", icon: "none" });
    await pick(coachId.value);
  } catch (error) {
    toast(error);
  }
}
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">选择教练</view>
      <view class="nav">
        <text v-for="item in coaches" :key="item.id" @click="pick(item.id)">{{ item.name }}</text>
      </view>
    </view>
    <view class="card">
      <view class="title">可约时段</view>
      <view v-if="!slots.length" class="muted">请选择教练</view>
      <view v-for="item in slots" :key="item.startAt" class="row">
        <text>{{ beijing(item.startAt) }}</text>
        <button style="margin: 0; width: 140rpx;" @click="book(item.startAt)">预约</button>
      </view>
    </view>
  </view>
</template>
