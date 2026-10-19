<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, readSession, request, toast } from "../../api";

const classes = ref<{ id: string; templateName: string; startAt: string; bookedCount: number; capacity: number }[]>([]);
const lessons = ref<{ id: string; memberName: string; startAt: string; status: string }[]>([]);
const code = ref("");

async function load() {
  if (!readSession()) {
    uni.reLaunch({ url: "/pages/login/login" });
    return;
  }
  try {
    const data = await request<{ classes: typeof classes.value; lessons: typeof lessons.value }>("GET", "/api/v1/coach/today");
    classes.value = data.classes;
    lessons.value = data.lessons;
  } catch (error) {
    toast(error);
  }
}

async function start(id: string) {
  try {
    const data = await request<{ confirmCode: string }>("POST", `/api/v1/coach/pt-lessons/${id}/start`);
    code.value = data.confirmCode;
    uni.showModal({ title: "会员确认码", content: data.confirmCode, showCancel: false });
  } catch (error) {
    toast(error);
  }
}

onShow(load);
</script>

<template>
  <view class="page">
    <view class="nav">
      <navigator url="/pages/schedule/schedule">时段</navigator>
      <navigator url="/pages/students/students">学员</navigator>
      <navigator url="/pages/performance/performance">业绩</navigator>
      <navigator url="/pages/leads/leads">线索</navigator>
    </view>
    <view class="card">
      <view class="title">今日团课</view>
      <view v-if="!classes.length" class="muted">今天没有团课</view>
      <view v-for="item in classes" :key="item.id" class="row">
        <text>{{ item.templateName }}</text>
        <text class="muted">{{ beijing(item.startAt) }} {{ item.bookedCount }}/{{ item.capacity }}</text>
      </view>
    </view>
    <view class="card">
      <view class="title">今日私教</view>
      <view v-if="code" class="muted">最近确认码 {{ code }}</view>
      <view v-for="item in lessons" :key="item.id" class="row">
        <view>
          <view>{{ item.memberName }}</view>
          <view class="muted">{{ beijing(item.startAt) }} · {{ item.status }}</view>
        </view>
        <button v-if="item.status === 'booked'" style="margin: 0; width: 160rpx;" @click="start(item.id)">核销</button>
      </view>
    </view>
  </view>
</template>
