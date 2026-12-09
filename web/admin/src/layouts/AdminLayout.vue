<script setup lang="ts">
import { computed } from "vue";
import { useRoute, useRouter } from "vue-router";
import { can, clearSession, hasRole, loadSession } from "../api";

const route = useRoute();
const router = useRouter();
const session = computed(() => loadSession());
const active = computed(() => {
  const path = route.path;
  if (path.startsWith("/schedules")) return "/schedules";
  if (path.startsWith("/members")) return "/members";
  if (path.startsWith("/member-cards")) return "/member-cards";
  if (path.startsWith("/leads")) return "/leads";
  if (path.startsWith("/orders")) return "/orders";
  return path;
});
const menus = computed(() =>
  [
    { path: "/desk", title: "前台消费", show: can("order:pay") || can("card:edit") },
    { path: "/checkins", title: "在场与离场", show: can("checkin:view") },
    { path: "/home", title: "首页", show: true },
    { path: "/members", title: "会员", show: can("member:view") },
    { path: "/card-types", title: "卡种", show: can("card:view") },
    { path: "/member-cards", title: "持卡", show: can("card:view") },
    { path: "/approvals", title: "卡务审批", show: can("card:view") },
    { path: "/courses", title: "课程模板", show: can("class:view") },
    { path: "/schedules", title: "排课", show: can("class:view") },
    { path: "/pt", title: "私教", show: can("pt:view") },
    { path: "/leads", title: "线索", show: can("sales:view") },
    { path: "/orders", title: "订单", show: can("order:view") },
    { path: "/pos", title: "收银", show: can("order:pay") },
    { path: "/finance", title: "财务", show: can("finance:view") },
    { path: "/lockers", title: "储物柜", show: can("locker:view") },
    { path: "/venues", title: "场地", show: can("venue:view") },
    { path: "/devices", title: "设备", show: can("device:view") },
    { path: "/maintenance", title: "设备维保", show: can("device:view") },
    { path: "/products", title: "商品", show: can("product:view") },
    { path: "/coupons", title: "优惠券", show: can("coupon:view") },
    { path: "/campaigns", title: "活动", show: can("campaign:view") },
    { path: "/points", title: "积分", show: can("point:view") },
    { path: "/messages", title: "消息", show: can("message:view") },
    { path: "/recall", title: "沉睡召回", show: can("member:view") },
    { path: "/employees", title: "员工", show: can("staff:view") },
    { path: "/shifts", title: "排班交接", show: can("staff:view") || can("finance:view") },
    { path: "/roles", title: "角色", show: can("role:view") },
    { path: "/commissions", title: "提成", show: can("commission:view") },
    { path: "/contracts", title: "合同", show: can("contract:view") },
    { path: "/reports", title: "报表", show: can("report:view") },
    { path: "/settings", title: "设置", show: can("settings:view") },
    { path: "/platform", title: "平台运营", show: hasRole("platform") }
  ].filter((item) => item.show)
);

function logout() {
  clearSession();
  router.push("/login");
}
</script>

<template>
  <el-container class="shell">
    <el-aside width="200px" class="aside">
      <div class="brand">健身房管理</div>
      <el-menu :default-active="active" router>
        <el-menu-item v-for="item in menus" :key="item.path" :index="item.path">{{ item.title }}</el-menu-item>
      </el-menu>
    </el-aside>
    <el-container>
      <el-header class="header">
        <span>{{ session?.user.displayName || session?.user.userName }}</span>
        <span class="store">{{ session?.user.stores[0]?.name }}</span>
        <el-button link type="primary" @click="logout">退出</el-button>
      </el-header>
      <el-main>
        <router-view />
      </el-main>
    </el-container>
  </el-container>
</template>

<style scoped>
.shell {
  height: 100vh;
}
.aside {
  background: #fff;
  border-right: 1px solid #e5e7eb;
  height: 100vh;
  overflow-y: auto;
}
.brand {
  padding: 18px 16px;
  font-weight: 700;
}
.header {
  display: flex;
  align-items: center;
  gap: 12px;
  background: #fff;
  border-bottom: 1px solid #e5e7eb;
}
.store {
  color: #667;
  margin-right: auto;
}
</style>
