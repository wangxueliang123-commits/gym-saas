# 会员端（uni-app）

本目录预留给会员小程序 / App，技术选型为 uni-app（Vue 3 + Vite），优先编译微信小程序。

建议用官方模板初始化：

```bash
npx degit dcloudio/uni-preset-vue#vite-ts app/member
```

页面以产品需求为准：首页（门店、活动）、课程表、我的预约、入场码、购卡、我的卡包、体测报告、训练记录、优惠券、积分、个人中心。

接口前缀：`/api/v1/member`。登录走 `POST /api/v1/member/auth/wx-login`（当前为占位，返回 501）。
