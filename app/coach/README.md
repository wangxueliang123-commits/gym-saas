# 教练端（uni-app）

本目录预留给教练端，技术选型为 uni-app（Vue 3 + Vite），可与会员端共用工程规范，独立编译。

建议用官方模板初始化：

```bash
npx degit dcloudio/uni-preset-vue#vite-ts app/coach
```

页面以产品需求为准：今日课程、私教预约、核销、学员列表、学员档案、业绩和提成、潜在客户跟进（销售角色）。

接口前缀：`/api/v1/coach`。员工登录复用 `/api/v1/auth/login`。
