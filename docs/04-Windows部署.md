# 健身房管理系统 Windows 部署方案

版本：v1.0　日期：2026-10-13

## 1. 部署架构
```
          互联网
             │  HTTPS 443
     ┌───────┴────────┐
     │ IIS（Windows Server 2022） │
     │  ├─ admin 站点（Vue 静态文件）  │
     │  ├─ api 站点（ASP.NET Core）   │
     │  └─ 文件虚拟目录（私有化时）    │
     └───────┬────────┘
             │
  ┌──────────┼──────────────┐
  SQL Server 2022   Redis(Memurai)   Gym.Worker（Windows 服务）
                                       Hangfire 定时任务
门店前台电脑（Windows 10/11）：Gym.Desktop（WPF）← 闸机 / 人脸机 / 读卡器 / 小票机
```

## 2. 服务器配置建议
| 规模 | 配置 | 说明 |
|---|---|---|
| 起步（≤ 50 店） | 1 台 4 核 16G，200G SSD | Web、数据库、Worker 同机 |
| 标准（≤ 200 店） | Web 4 核 8G ×1 + 数据库 8 核 32G ×1 | 数据库独立 |
| 扩展（> 200 店） | Web ×2（负载均衡）+ 数据库主备（Always On） | 高可用 |

## 3. 软件安装清单
1. Windows Server 2022，安装最新更新。
2. IIS 角色：Web Server、WebSocket 协议（SignalR 需要）、URL 重写模块、应用请求路由（ARR，可选）。
3. ASP.NET Core 8 Hosting Bundle。
4. SQL Server 2022 + SQL Server Management Studio。
5. Memurai（Windows 版 Redis）。
6. SSL 证书（可用 win-acme 自动申请 Let's Encrypt 证书）。

## 4. 部署步骤
### 4.1 数据库
- 创建数据库 `GymSaaS`，排序规则 `Chinese_PRC_CI_AS`。
- 创建专用登录账号，仅授予该库 db_owner 权限。
- 用 `dotnet ef migrations bundle` 生成迁移程序，部署时执行。
### 4.2 API（IIS）
- 发布：`dotnet publish src/Gym.Api -c Release -o D:\sites\gym-api`
- IIS 新建站点 `gym-api`，应用程序池选“无托管代码”，绑定 `api.你的域名.com` 443 端口。
- 配置写入 `appsettings.Production.json` 或环境变量（连接字符串、JWT 密钥、支付密钥），密钥不进代码仓库。
- 应用程序池：启动模式设为 AlwaysRunning，开启“预加载”，避免第一次访问很慢。
### 4.3 管理后台
- `npm run build` 后把 `dist` 复制到 `D:\sites\gym-admin`。
- IIS 新建站点，配置 URL 重写，将所有路由回退到 `index.html`。
### 4.4 后台服务
- 发布 `Gym.Worker`，使用 `UseWindowsService()`。
- 注册服务：`sc.exe create GymWorker binPath= "D:\services\gym-worker\Gym.Worker.exe" start= auto`
- 在服务属性中设置失败后自动重启。
### 4.5 前台客户端
- WPF 程序用 MSIX 或 Inno Setup 打包安装程序，内置自动更新（检查服务器上的版本号）。
- 首次启动时输入门店激活码，绑定租户和门店。

## 5. 安全加固
- Windows 防火墙只开放 80/443；SQL Server 1433 端口只允许内网或指定 IP 访问。
- 远程桌面改端口并限制来源 IP，管理员账号启用强密码。
- IIS 移除 Server 响应头，开启 HSTS。
- 定期安装 Windows 和 SQL Server 安全更新。

## 6. 备份和恢复
- SQL Server 代理作业：每日 2:00 全量备份，每小时事务日志备份，保留 30 天。
- 备份文件通过计划任务同步到对象存储或异地服务器。
- 每季度做一次恢复演练。

## 7. 监控和运维
- Serilog 日志写入 `D:\logs`，按天滚动；严重错误写 Windows 事件日志并发送告警。
- Hangfire 仪表盘查看任务执行情况（需管理员登录）。
- 健康检查接口 `/health`，配合外部监控每分钟探测。
- 发布流程：CI 构建 → Web Deploy 发布 → 应用程序池回收；可配置两个站点实现蓝绿切换，做到零停机发布。

## 8. 私有化部署（卖给大客户）
- 提供一键安装脚本（PowerShell）：检查环境、安装 Hosting Bundle、建站、建库、注册服务。
- 授权文件按客户机器码签名，控制门店数量和到期时间。
