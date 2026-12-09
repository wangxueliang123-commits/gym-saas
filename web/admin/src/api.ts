export type SessionUser = {
  id: string;
  userName: string;
  displayName: string | null;
  roles?: string[];
  permissions: string[];
  stores: { id: string; name: string }[];
};

type Envelope<T> = { code: number; message: string; data: T; traceId: string };

const storageKey = "gym-session";

export function loadSession(): { token: string; user: SessionUser } | null {
  const raw = sessionStorage.getItem(storageKey);
  if (!raw) return null;
  try {
    return JSON.parse(raw) as { token: string; user: SessionUser };
  } catch {
    return null;
  }
}

export function saveSession(token: string, user: SessionUser) {
  sessionStorage.setItem(storageKey, JSON.stringify({ token, user }));
}

export function clearSession() {
  sessionStorage.removeItem(storageKey);
}

export function can(permission: string) {
  return loadSession()?.user.permissions.includes(permission) ?? false;
}

export function hasRole(role: string) {
  return loadSession()?.user.roles?.includes(role) ?? false;
}

export async function login(tenantCode: string, userName: string, password: string) {
  const response = await fetch("/api/v1/auth/login", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ tenantCode, userName, password })
  });
  const body = (await response.json()) as Envelope<{ accessToken: string }>;
  if (!response.ok || body.code !== 0) throw new Error(body.message || "登录失败");
  const user = await fetch("/api/v1/auth/me", {
    headers: { Authorization: `Bearer ${body.data.accessToken}` }
  }).then(async (res) => {
    const me = (await res.json()) as Envelope<SessionUser>;
    if (!res.ok || me.code !== 0) throw new Error(me.message || "无法读取当前用户");
    return me.data;
  });
  saveSession(body.data.accessToken, user);
  return user;
}

export async function api<T>(path: string, options: { method?: string; body?: unknown; idempotent?: boolean } = {}): Promise<T> {
  const session = loadSession();
  if (!session) throw new Error("请先登录");
  const headers = new Headers();
  headers.set("Authorization", `Bearer ${session.token}`);
  const storeId = session.user.stores[0]?.id;
  if (storeId) headers.set("X-Store-Id", storeId);
  if (options.idempotent) headers.set("Idempotency-Key", crypto.randomUUID());
  let body: BodyInit | undefined;
  if (options.body instanceof FormData) {
    body = options.body;
  } else if (options.body !== undefined) {
    headers.set("Content-Type", "application/json");
    body = JSON.stringify(options.body);
  }
  const response = await fetch(`/api/v1${path}`, { method: options.method ?? "GET", headers, body });
  const payload = (await response.json()) as Envelope<T>;
  if (!response.ok || payload.code !== 0) throw new Error(payload.message || "请求失败");
  return payload.data;
}

export function formatBeijing(value: string | null | undefined, withTime = true) {
  if (!value) return "";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return value;
  if (!withTime) return new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Shanghai" }).format(date);
  return date.toLocaleString("zh-CN", { hour12: false, timeZone: "Asia/Shanghai" });
}

export function beijingToIso(value: string) {
  if (!value) return value;
  if (/[zZ]$|[+-]\d{2}:\d{2}$/.test(value)) return new Date(value).toISOString();
  const wall = value.length === 10 ? `${value}T00:00:00` : value.length === 16 ? `${value}:00` : value;
  return new Date(`${wall}+08:00`).toISOString();
}

export async function download(path: string, filename: string) {
  const session = loadSession();
  if (!session) throw new Error("请先登录");
  const headers = new Headers({ Authorization: `Bearer ${session.token}` });
  const storeId = session.user.stores[0]?.id;
  if (storeId) headers.set("X-Store-Id", storeId);
  const response = await fetch(`/api/v1${path}`, { headers });
  if (!response.ok) throw new Error("导出失败");
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}
