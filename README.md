# Gym SaaS

面向单店、工作室和连锁品牌的多租户健身房管理系统骨架。一套系统按门店按年使用，后端是 .NET 8 模块化单体，管理后台是 Vue 3，前台客户端是 WPF。

当前仓库是可编译、可运行的基础工程：领域模型、数据库迁移、统一接口约定，以及登录、会员、卡种、开卡、签到的完整调用链已经接通。其余接口按《接口设计》保留路由，返回 `501` 和 `TODO`，方便按模块继续开发。

设计原文在 `docs/`：

- [技术方案](docs/01-技术方案.md)
- [产品需求](docs/02-产品需求.md)
- [数据库设计](docs/03-数据库设计.md)
- [Windows 部署](docs/04-Windows部署.md)
- [接口设计](docs/05-接口设计.md)

## 解决方案结构

```
GymSaaS.sln
├─ src/
│  ├─ Gym.Domain            实体、领域事件、入场规则
│  ├─ Gym.Application       MediatR 命令/查询、FluentValidation、端口定义
│  ├─ Gym.Infrastructure    EF Core 8（SQL Server）、Redis 抽象、加密与种子数据
│  ├─ Gym.Api               控制器、JWT、中间件、Swagger、SignalR
│  ├─ Gym.Worker            Windows 服务，Hangfire 定时任务
│  ├─ Gym.Desktop           WPF 前台客户端（CommunityToolkit.Mvvm）
│  └─ Gym.Shared            错误码、统一响应、状态常量
├─ web/admin                Vue 3 + Vite + TypeScript + Element Plus
├─ app/member               uni-app 会员端（H5）
├─ app/coach                uni-app 教练端（H5）
├─ tests/                   xUnit
├─ deploy/                  IIS / Windows 服务 / 迁移脚本
└─ docs/
```

## 已实现与占位

已实现（控制器 → MediatR → EF Core）：

| 能力 | 路径 |
|---|---|
| 员工登录、刷新、退出、当前用户 | `POST /api/v1/auth/login`、`/refresh`、`/logout`，`GET /api/v1/auth/me` |
| 会员列表、详情、新建、修改、软删除 | `/api/v1/admin/members` |
| 卡种列表、新建、修改、上下架 | `/api/v1/admin/card-types` |
| 持卡列表、详情、开卡 | `/api/v1/admin/member-cards` |
| 签到、离场、记录、实时在场人数 | `/api/v1/admin/checkins` |

开卡会写入订单、支付流水和卡务流水。次卡签到扣次，并按售价均摊写入一条收入确认。签到成功后通过 SignalR `checkinCreated` 推到 `/hubs/store`。

横切能力：

- 统一响应 `{ code, message, data, traceId }`，业务码与 HTTP 状态码前三位一致
- JWT 访问令牌 2 小时、刷新令牌 14 天；权限点策略（如 `member:view`）
- `TenantId` / `StoreId` 全局查询过滤器；总部角色 `headquarters`、`boss`、`platform` 可跨店；请求头 `X-Store-Id`
- 下单、支付、退款、卡务写接口要求 `Idempotency-Key`，相同键 24 小时内重放
- Serilog、固定窗口限流（普通 120 次/分钟，登录和验证码 10 次/分钟/IP）
- Swagger 分组：admin、member、coach、platform、device
- `GET /health`
- SignalR：`/hubs/store`、`/hubs/device`
- Worker 注册 Hangfire 周期任务 `card-expiry-reminder`（每天 09:00，北京时间），记录 7 天内到期的会员卡

占位（HTTP 501，`code = 50100`）：员工短信登录、发票申请、微信支付和支付宝回调、电子签回调、平台运营（租户、套餐、公告、工单）。会员端和教练端见 `app/member`、`app/coach`，`npm run build:h5` 编译 H5。子路径部署设置 `UNI_H5_BASE`（默认 `/`），例如会员 `/m/`、教练 `/coach/`，不用改 `manifest.json`。

WPF 客户端目前是登录壳，还没有调用 API。管理后台登录页会请求 `/api/v1/auth/login`。

## 本地运行

需要 .NET 8 SDK。数据库使用 SQL Server 2022，或 Windows 上的 LocalDB。缓存可选；连接字符串为空时使用进程内缓存。

```bash
dotnet tool restore
dotnet ef database update --project src/Gym.Infrastructure --startup-project src/Gym.Api
dotnet run --project src/Gym.Api
```

API 监听 `http://localhost:5080`，Swagger 在 `/swagger`。开发环境会在迁移后写入演示数据（`Seed:Enabled` 与 `Seed:Migrate` 见 `appsettings.Development.json`）。

有 Docker 时可以先起 SQL Server，再用环境变量覆盖连接字符串（不要改生产配置）：

```bash
docker compose up -d
ConnectionStrings__SqlServer="Server=localhost,1433;Database=GymSaaS;User Id=sa;Password=GymSaaS_Dev_Passw0rd!;TrustServerCertificate=True" \
  dotnet run --project src/Gym.Api
```

没有 SQL Server / Docker 时，仅开发环境可以改用 SQLite。生产环境若设置 `Database:Provider=Sqlite` 会直接拒绝启动。SQLite 用当前模型建库（`EnsureCreated`），不执行 SQL Server 迁移。

```bash
Database__Provider=Sqlite \
ConnectionStrings__Sqlite="Data Source=gym-dev.db" \
  dotnet run --project src/Gym.Api
```

| 租户编码 | 用户名 | 密码 | 说明 |
|---|---|---|---|
| fitpro | frontdesk01 | Passw0rd! | 前台，含会员、卡务、签到权限 |
| fitpro | coach01 | Passw0rd! | 教练。只能查看学员、团课预约签到、私教预约核销、跟进线索和查看提成 |
| fitpro | viewer01 | Passw0rd! | 只有 `member:view` |

手机号默认脱敏。授予 `member:view-sensitive` 后返回明文。密钥只放在本机配置或环境变量中，`appsettings.Production.json` 里是空模板。

JSON 里的 `long` 主键（雪花 ID）序列化成字符串，避免浏览器把 18 位整数读成不精确的数字。请求里字符串和数字都可以。管理后台登录后按权限显示会员、卡种、持卡菜单。

后台任务：

```bash
dotnet run --project src/Gym.Worker
```

管理后台：

```bash
cd web/admin
npm install
npm run dev
```

## Windows 部署

目标环境是 Windows Server 2022、IIS 进程内托管、SQL Server、Memurai（或独立 Redis）以及注册为 Windows 服务的 Worker。步骤详见 [部署文档](docs/04-Windows部署.md)。

```powershell
./deploy/migrate-database.ps1 -ConnectionString "Server=localhost;Database=GymSaaS;User Id=gym;Password=***;TrustServerCertificate=True"
./deploy/publish-api.ps1 -Output D:\sites\gym-api
./deploy/publish-worker.ps1 -Output D:\services\gym-worker
./deploy/install-worker-service.ps1 -BinPath D:\services\gym-worker\Gym.Worker.exe
```

`src/Gym.Api/web.config` 使用 AspNetCoreModuleV2 进程内托管。IIS 应用程序池选择“无托管代码”，启动模式 AlwaysRunning。管理后台执行 `npm run build` 后把 `dist` 放到站点目录，并配置 URL 重写回退到 `index.html`。

## 构建说明

`Gym.Desktop` 是 `net8.0-windows` 的 WPF 项目。非 Windows 环境会把它编成不含 XAML 的类库，因此在 Linux 上可以编译并测试解决方案的其余部分。GitHub Actions（`.github/workflows/ci.yml`）在 `windows-latest` 上编译整个解决方案（含 WPF）并运行测试。

在 Linux 上已验证：

- `dotnet build GymSaaS.sln` 成功，0 警告
- `dotnet test GymSaaS.sln -c Release`：14 个测试通过（领域规则 13，API 主流程 1）
- `web/admin` 的 `npm run build` 成功
- `dotnet ef migrations add InitialCreate` 已生成，主键为 `bigint`，金额为 `decimal(18,2)`，业务表带审计字段和软删除

未在本环境连接 SQL Server / LocalDB，也未在 Windows 上编译 WPF 界面。集成测试使用 EF Core InMemory 替换数据库。
