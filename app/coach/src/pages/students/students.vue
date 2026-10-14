<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { request, toast } from "../../api";

const students = ref<{ id: string; name: string; phone?: string; remainLessons: number }[]>([]);
const detail = ref<{ name: string; phone?: string; records: { id: string; content: string }[]; lessons: { id: string; status: string }[] } | null>(null);
const content = ref("");
const currentId = ref("");

async function load() {
  try {
    students.value = await request("GET", "/api/v1/coach/students");
  } catch (error) {
    toast(error);
  }
}

async function open(id: string) {
  currentId.value = id;
  try {
    detail.value = await request("GET", `/api/v1/coach/students/${id}`);
  } catch (error) {
    toast(error);
  }
}

async function record() {
  if (!currentId.value) return;
  try {
    await request("POST", `/api/v1/coach/students/${currentId.value}/training-records`, { content: content.value });
    content.value = "";
    await open(currentId.value);
  } catch (error) {
    toast(error);
  }
}

onShow(load);
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">学员</view>
      <view v-for="item in students" :key="item.id" class="row" @click="open(item.id)">
        <view>
          <view>{{ item.name }}</view>
          <view class="muted">{{ item.phone || "无手机号" }}</view>
        </view>
        <text>剩余 {{ item.remainLessons }}</text>
      </view>
    </view>
    <view v-if="detail" class="card">
      <view class="title">{{ detail.name }}</view>
      <view class="muted">私教课 {{ detail.lessons.length }} 节</view>
      <view v-for="item in detail.records" :key="item.id" class="row"><text>{{ item.content }}</text></view>
      <input v-model="content" placeholder="训练内容" />
      <button @click="record">记录训练</button>
    </view>
  </view>
</template>
