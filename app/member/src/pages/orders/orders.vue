<script setup lang="ts">
import { ref } from "vue";
import { onShow } from "@dcloudio/uni-app";
import { beijing, request, toast } from "../../api";

const types = ref<{ id: string; name: string; price: number }[]>([]);
const orders = ref<{ id: string; orderNo: string; totalAmount: number; status: string; createdAt: string }[]>([]);

async function load() {
  try {
    types.value = await request("GET", "/api/v1/member/card-types");
    orders.value = await request("GET", "/api/v1/member/orders");
  } catch (error) {
    toast(error);
  }
}

async function buy(cardTypeId: string) {
  try {
    const order = await request<{ id: string }>("POST", "/api/v1/member/orders", { cardTypeId }, `order-${Date.now()}`);
    const pay = await request<{ package: string }>("POST", `/api/v1/member/orders/${order.id}/wx-pay`, {}, `pay-${Date.now()}`);
    uni.showModal({ title: "微信支付桩", content: pay.package, showCancel: false });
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
      <view class="title">购买卡种</view>
      <view v-for="item in types" :key="item.id" class="row">
        <text>{{ item.name }} · {{ item.price }} 元</text>
        <button style="margin: 0; width: 140rpx;" @click="buy(item.id)">下单</button>
      </view>
    </view>
    <view class="card">
      <view class="title">我的订单</view>
      <view v-for="item in orders" :key="item.id" class="row">
        <view>
          <view>{{ item.orderNo }}</view>
          <view class="muted">{{ beijing(item.createdAt) }} · {{ item.status }}</view>
        </view>
        <text>{{ item.totalAmount }}</text>
      </view>
    </view>
  </view>
</template>
