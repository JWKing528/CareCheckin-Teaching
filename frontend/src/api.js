import liff from '@line/liff';

const BASE = import.meta.env.VITE_API_BASE ?? '/api';
export const USE_LIFF = import.meta.env.VITE_USE_LIFF === 'true';

// 共用的 fetch 包裝：自動帶上 LIFF idToken，並處理登入失效
async function request(path, options = {}) {
  const headers = {
    'Content-Type': 'application/json',
    'ngrok-skip-browser-warning': '1',   // 避免 ngrok 免費版的警告頁干擾 API 回應
  };
  if (USE_LIFF) headers.Authorization = `Bearer ${liff.getIDToken()}`;

  const res = await fetch(`${BASE}${path}`, { ...options, headers });

  // idToken 約一小時失效：重新登入取得新的
  if (res.status === 401 && USE_LIFF) {
    liff.logout();
    liff.login({ redirectUri: window.location.href });
    throw new Error('登入已失效，重新登入中…');
  }

  const data = await res.json().catch(() => ({}));
  return { ok: res.ok, status: res.status, data };
}

export const getMe = () => request('/auth/me');
export const getSchedule = () => request('/schedule');

export async function punch(body) {
  const { ok, data } = await request('/punch', { method: 'POST', body: JSON.stringify(body) });
  return { ok, ...data };   // → { ok, message, ... }
}
