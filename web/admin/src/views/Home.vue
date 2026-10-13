<script setup lang="ts">
import { loadSession } from "../api";

const user = loadSession()?.user;
</script>

<template>
  <el-card>
    <h2>你好，{{ user?.displayName || user?.userName }}</h2>
    <p>从左侧菜单进入会员、卡种和持卡。当前账号可见的菜单由权限点控制。</p>
  </el-card>
</template>
