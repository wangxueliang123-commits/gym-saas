<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { request, toast } from "../../api";

const name = ref("");
const phone = ref("");
const content = ref("");
const leads = ref<{ id: string; name: string; stage: string; phone?: string }[]>([]);

async function load() {
  try {
    leads.value = await request("GET", "/api/v1/coach/leads");
  } catch (error) {
    toast(error);
  }
}

async function create() {
  try {
    await request("POST", "/api/v1/coach/leads", { name: name.value, phone: phone.value, source: "教练端" });
    name.value = "";
    phone.value = "";
    await load();
  } catch (error) {
    toast(error);
  }
}

async function follow(id: string) {
  try {
    await request("POST", `/api/v1/coach/leads/${id}/follow-ups`, { content: content.value || "电话跟进", method: "phone" });
    content.value = "";
    uni.showToast({ title: "已记录跟进", icon: "none" });
  } catch (error) {
    toast(error);
  }
}

onShow(load);
</script>

<template>
  <view class="page">
    <view class="card">
      <view class="title">新建线索</view>
      <input v-model="name" placeholder="姓名" />
      <input v-model="phone" type="number" maxlength="11" placeholder="手机号，可空" />
      <button @click="create">保存</button>
    </view>
    <view class="card">
      <view class="title">我的线索</view>
      <input v-model="content" placeholder="跟进内容" />
      <view v-for="item in leads" :key="item.id" class="row">
        <view>
          <view>{{ item.name }}</view>
          <view class="muted">{{ item.stage }} {{ item.phone || "" }}</view>
        </view>
        <button style="margin: 0; width: 140rpx;" @click="follow(item.id)">跟进</button>
      </view>
    </view>
  </view>
</template>
