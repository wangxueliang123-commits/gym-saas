# 部署脚本

在 Windows Server 上、仓库根目录执行。连接字符串和 JWT 密钥通过参数、环境变量或服务器上的 `appsettings.Production.json` 提供，不要写进仓库。

| 脚本 | 作用 |
|---|---|
| `publish-api.ps1` | `dotnet publish` Gym.Api，默认输出 `D:\sites\gym-api` |
| `publish-worker.ps1` | 发布 Gym.Worker，默认输出 `D:\services\gym-worker` |
| `install-worker-service.ps1` | `sc.exe create GymWorker`，启动类型自动，失败后重启 |
| `migrate-database.ps1` | `dotnet ef migrations bundle` 后执行迁移包 |

API 的 IIS `web.config` 在 `src/Gym.Api/web.config`，发布时由 SDK 写成进程内托管。
