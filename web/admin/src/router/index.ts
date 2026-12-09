import { createRouter, createWebHistory } from "vue-router";
import { can, hasRole, loadSession } from "../api";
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
        { path: "checkins", component: () => import("../views/Checkins.vue"), meta: { perm: "checkin:view" } },
        { path: "desk", component: () => import("../views/Desk.vue"), meta: { anyPerm: ["order:pay", "card:edit"] } },
        { path: "members", component: () => import("../views/Members.vue"), meta: { perm: "member:view" } },
        { path: "members/:id", component: () => import("../views/MemberDetail.vue"), meta: { perm: "member:view" } },
        { path: "card-types", component: () => import("../views/CardTypes.vue"), meta: { perm: "card:view" } },
        { path: "member-cards", component: () => import("../views/MemberCards.vue"), meta: { perm: "card:view" } },
        { path: "member-cards/:id", component: () => import("../views/MemberCardDetail.vue"), meta: { perm: "card:view" } },
        { path: "approvals", component: () => import("../views/Approvals.vue"), meta: { perm: "card:view" } },
        { path: "courses", component: () => import("../views/Courses.vue"), meta: { perm: "class:view" } },
        { path: "schedules", component: () => import("../views/Schedules.vue"), meta: { perm: "class:view" } },
        { path: "schedules/:id", component: () => import("../views/ScheduleDetail.vue"), meta: { perm: "class:view" } },
        { path: "pt", component: () => import("../views/Pt.vue"), meta: { perm: "pt:view" } },
        { path: "leads", component: () => import("../views/Leads.vue"), meta: { perm: "sales:view" } },
        { path: "leads/:id", component: () => import("../views/LeadDetail.vue"), meta: { perm: "sales:view" } },
        { path: "orders", component: () => import("../views/Orders.vue"), meta: { perm: "order:view" } },
        { path: "orders/:id", component: () => import("../views/OrderDetail.vue"), meta: { perm: "order:view" } },
        { path: "pos", component: () => import("../views/Pos.vue"), meta: { perm: "order:pay" } },
        { path: "finance", component: () => import("../views/Finance.vue"), meta: { perm: "finance:view" } },
        { path: "lockers", component: () => import("../views/Lockers.vue"), meta: { perm: "locker:view" } },
        { path: "venues", component: () => import("../views/Venues.vue"), meta: { perm: "venue:view" } },
        { path: "devices", component: () => import("../views/Devices.vue"), meta: { perm: "device:view" } },
        { path: "maintenance", component: () => import("../views/Maintenance.vue"), meta: { perm: "device:view" } },
        { path: "products", component: () => import("../views/Products.vue"), meta: { perm: "product:view" } },
        { path: "coupons", component: () => import("../views/Coupons.vue"), meta: { perm: "coupon:view" } },
        { path: "campaigns", component: () => import("../views/Campaigns.vue"), meta: { perm: "campaign:view" } },
        { path: "points", component: () => import("../views/Points.vue"), meta: { perm: "point:view" } },
        { path: "messages", component: () => import("../views/Messages.vue"), meta: { perm: "message:view" } },
        { path: "recall", component: () => import("../views/Recall.vue"), meta: { perm: "member:view" } },
        { path: "employees", component: () => import("../views/Employees.vue"), meta: { perm: "staff:view" } },
        { path: "shifts", component: () => import("../views/Shifts.vue"), meta: { anyPerm: ["staff:view", "finance:view"] } },
        { path: "roles", component: () => import("../views/Roles.vue"), meta: { perm: "role:view" } },
        { path: "commissions", component: () => import("../views/Commissions.vue"), meta: { perm: "commission:view" } },
        { path: "contracts", component: () => import("../views/Contracts.vue"), meta: { perm: "contract:view" } },
        { path: "reports", component: () => import("../views/Reports.vue"), meta: { perm: "report:view" } },
        { path: "settings", component: () => import("../views/Settings.vue"), meta: { perm: "settings:view" } },
        { path: "platform", component: () => import("../views/Platform.vue") }
      ]
    }
  ]
});

router.beforeEach((to) => {
  if (to.path === "/login") return true;
  if (!loadSession()) return "/login";
  if (to.path === "/platform" && !hasRole("platform")) return "/home";
  const perm = to.meta.perm as string | undefined;
  if (perm && !can(perm)) return "/home";
  const anyPerm = to.meta.anyPerm as string[] | undefined;
  if (anyPerm && !anyPerm.some((item) => can(item))) return "/home";
  return true;
});
