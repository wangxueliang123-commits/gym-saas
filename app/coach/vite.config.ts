import { defineConfig } from "vite";
import uni from "@dcloudio/vite-plugin-uni";

const base = h5Base(process.env.UNI_H5_BASE);

export default defineConfig({
  base,
  plugins: [uni()],
  server: {
    host: "127.0.0.1",
    port: 5175,
    proxy: {
      "/api": "http://127.0.0.1:5080"
    }
  }
});

function h5Base(value: string | undefined) {
  const raw = (value ?? "").trim();
  if (raw === "" || raw === "/")
    return "/";
  const withLead = raw.startsWith("/") ? raw : `/${raw}`;
  return withLead.endsWith("/") ? withLead : `${withLead}/`;
}
