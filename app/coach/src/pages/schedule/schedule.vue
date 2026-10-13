<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { request, toast } from "../../api";

const weekday = ref("1");
const startTime = ref("09:00");
const endTime = ref("18:00");
const slots = ref<{ weekday: number; startTime: string; endTime: string }[]>([]);

async function load() {
  try {
    slots.value = await request("GET", "/api/v1/coach/schedule");
  } catch (error) {
    toast(error);
  }
}

async function save() {
  const next = slots.value.filter((item) => item.weekday !== Number(weekday.value));
  next.push({ weekday: Number(weekday.value), startTime: startTime.value, endTime: endTime.value });
  try {
    slots.value = await request("PUT", "/api/v1/coach/schedule", { slots: next });
    uni.showToast({ title: "已保存", icon: "none" });
  } catch (error) {
    toast(error);
  }
}

onShow(load);
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">设置可约时段</view>
      <input v-model="weekday" type="number" placeholder="星期 1-7" />
      <input v-model="startTime" placeholder="开始 HH:mm" />
      <input v-model="endTime" placeholder="结束 HH:mm" />
      <button @click="save">保存这一天</button>
    </view>
    <view class="card">
      <view v-for="item in slots" :key="`${item.weekday}-${item.startTime}`" class="row">
        <text>周{{ item.weekday }}</text>
        <text>{{ item.startTime }} - {{ item.endTime }}</text>
      </view>
    </view>
  </view>
</template>
