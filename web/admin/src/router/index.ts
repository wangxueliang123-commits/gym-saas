import { createRouter, createWebHistory } from "vue-router";
import LoginView from "../views/Login.vue";

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: "/", redirect: "/login" },
    { path: "/login", component: LoginView },
    { path: "/home", component: () => import("../views/Home.vue") }
  ]
});
