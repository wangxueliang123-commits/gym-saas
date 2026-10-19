<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { request, toast } from "../../api";

const items = ref<{ id: string; templateName?: string; status: string; fileUrl?: string }[]>([]);

async function load() {
  try {
    items.value = await request("GET", "/api/v1/member/contracts");
  } catch (error) {
    toast(error);
  }
}

async function sign(id: string) {
  try {
    const signed = await request<{ fileUrl?: string }>("POST", `/api/v1/member/contracts/${id}/sign`);
    uni.showToast({ title: signed.fileUrl || "已签署", icon: "none" });
    await load();
  } catch (error) {
    toast(error);
  }
}

onShow(load);
</script>

<template>
  <view class="page">
    <view v-if="!items.length" class="card muted">暂无合同</view>
    <view v-for="item in items" :key="item.id" class="card">
      <view class="title">{{ item.templateName || "合同" }}</view>
      <view class="muted">{{ item.status }}</view>
      <view v-if="item.fileUrl" class="muted">{{ item.fileUrl }}</view>
      <button v-if="item.status !== 'signed'" @click="sign(item.id)">签署</button>
    </view>
  </view>
</template>
