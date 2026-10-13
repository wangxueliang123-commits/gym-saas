# 会员端（uni-app H5）

页面：登录（手机号桩 `000000`、微信登录桩）、首页、卡包、入场码、团课预约和取消、私教预约、优惠券、积分、订单与微信支付桩、合同签署、个人资料。

```bash
cd app/member
npm install
npm run build:h5
```

开发时 `npm run dev:h5`，接口代理到 `http://127.0.0.1:5080`。

H5 路由基路径由环境变量 `UNI_H5_BASE` 决定，默认 `/`。挂到子路径时不用改 `manifest.json`：

```bash
UNI_H5_BASE=/m/ npm run build:h5
```

开发服务器同样读取该变量，例如 `UNI_H5_BASE=/m/ npm run dev:h5` 后访问 `http://127.0.0.1:5174/m/`。值会补上首尾斜杠。
