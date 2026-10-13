# 教练端（uni-app H5）

页面：员工登录、今日团课和私教、发起核销确认码、可约时段、学员和训练记录、业绩提成、线索跟进。

```bash
cd app/coach
npm install
npm run build:h5
```

开发时 `npm run dev:h5`，接口代理到 `http://127.0.0.1:5080`。演示账号 `coach01`（角色 `coach`，只有课程、私教、学员查看、线索和提成查看权限）。

H5 路由基路径由环境变量 `UNI_H5_BASE` 决定，默认 `/`。挂到子路径时不用改 `manifest.json`：

```bash
UNI_H5_BASE=/coach/ npm run build:h5
```

开发服务器同样读取该变量，例如 `UNI_H5_BASE=/coach/ npm run dev:h5` 后访问 `http://127.0.0.1:5175/coach/`。值会补上首尾斜杠。
