import { createRouter, createWebHistory } from "vue-router";
import { can, loadSession } from "../api";
import AdminLayout from "../layouts/AdminLayout.vue";

export const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: "/login", component: () => import("../views/Login.vue") },
    {
      path: "/",
      component: AdminLayout,
      children: [
        { path: "", redirect: "/home" },
        { path: "home", component: () => import("../views/Home.vue") },
        { path: "members", component: () => import("../views/Members.vue"), meta: { perm: "member:view" } },
        { path: "members/:id", component: () => import("../views/MemberDetail.vue"), meta: { perm: "member:view" } },
        { path: "card-types", component: () => import("../views/CardTypes.vue"), meta: { perm: "card:view" } },
        { path: "member-cards", component: () => import("../views/MemberCards.vue"), meta: { perm: "card:view" } },
        { path: "member-cards/:id", component: () => import("../views/MemberCardDetail.vue"), meta: { perm: "card:view" } },
        { path: "courses", component: () => import("../views/Courses.vue"), meta: { perm: "class:view" } },
        { path: "schedules", component: () => import("../views/Schedules.vue"), meta: { perm: "class:view" } },
        { path: "schedules/:id", component: () => import("../views/ScheduleDetail.vue"), meta: { perm: "class:view" } },
        { path: "pt", component: () => import("../views/Pt.vue"), meta: { perm: "pt:view" } }
      ]
    }
  ]
});

router.beforeEach((to) => {
  if (to.path === "/login") return true;
  if (!loadSession()) return "/login";
  const perm = to.meta.perm as string | undefined;
  if (perm && !can(perm)) return "/home";
  return true;
});
