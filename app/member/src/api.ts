export interface Session {
  token: string;
  storeId: string;
  name: string;
}

const KEY = "gym-member";

export function readSession(): Session | null {
  const raw = uni.getStorageSync(KEY);
  return raw && raw.token ? (raw as Session) : null;
}

export function saveSession(session: Session) {
  uni.setStorageSync(KEY, session);
}

export function clearSession() {
  uni.removeStorageSync(KEY);
}

export function request<T>(method: "GET" | "POST" | "PUT", url: string, data?: unknown, idempotencyKey?: string): Promise<T> {
  const session = readSession();
  return new Promise((resolve, reject) => {
    uni.request({
      url,
      method,
      data: data as UniApp.RequestOptions["data"],
      header: {
        "Content-Type": "application/json",
        Authorization: session?.token ? `Bearer ${session.token}` : "",
        "X-Store-Id": session?.storeId || "",
        ...(idempotencyKey ? { "Idempotency-Key": idempotencyKey } : {})
      },
      success: (res) => {
        const body = res.data as { code?: number; message?: string; data?: T };
        if (body && body.code === 0) {
          resolve(body.data as T);
          return;
        }
        reject(new Error(body?.message || "请求失败"));
      },
      fail: (error) => reject(error)
    });
  });
}

export function toast(error: unknown) {
  const message = error instanceof Error ? error.message : "请求失败";
  uni.showToast({ title: message, icon: "none" });
}

export function beijing(value?: string | null) {
  if (!value) return "";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return value;
  return date.toLocaleString("zh-CN", { hour12: false, timeZone: "Asia/Shanghai" });
}
