# 管理后台

Vue 3 + TypeScript + Vite + Element Plus 的最小骨架，目前只有登录页。

```bash
cd web/admin
npm install
npm run dev
```

开发服务器把 `/api` 和 `/hubs` 代理到 `http://localhost:5080`。生产构建后把 `dist` 部署到 IIS，并用 URL Rewrite 回退到 `index.html`。
