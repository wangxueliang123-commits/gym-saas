<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, request, toast } from "../../api";

const schedules = ref<{ id: string; templateName: string; coachName?: string; startAt: string; bookedCount: number; capacity: number }[]>([]);
const bookings = ref<{ id: string; courseName: string; startAt: string; status: string }[]>([]);

async function load() {
  try {
    schedules.value = await request("GET", "/api/v1/member/class-schedules");
    bookings.value = await request("GET", "/api/v1/member/bookings");
  } catch (error) {
    toast(error);
  }
}

async function book(id: string) {
  try {
    await request("POST", "/api/v1/member/class-bookings", { scheduleId: id });
    uni.showToast({ title: "已预约", icon: "none" });
    await load();
  } catch (error) {
    toast(error);
  }
}

async function cancel(id: string) {
  try {
    await request("POST", `/api/v1/member/class-bookings/${id}/cancel`);
    await load();
  } catch (error) {
    toast(error);
  }
}

onShow(load);
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">课程表</view>
      <view v-for="item in schedules" :key="item.id" class="row">
        <view>
          <view>{{ item.templateName }}</view>
          <view class="muted">{{ beijing(item.startAt) }} · {{ item.bookedCount }}/{{ item.capacity }}</view>
        </view>
        <button style="margin: 0; width: 140rpx;" @click="book(item.id)">预约</button>
      </view>
    </view>
    <view class="card">
      <view class="title">我的预约</view>
      <view v-for="item in bookings" :key="item.id" class="row">
        <view>
          <view>{{ item.courseName }}</view>
          <view class="muted">{{ beijing(item.startAt) }} · {{ item.status }}</view>
        </view>
        <button v-if="item.status === 'booked' || item.status === 'waitlist'" class="ghost" style="margin: 0; width: 140rpx;" @click="cancel(item.id)">取消</button>
      </view>
    </view>
  </view>
</template>
