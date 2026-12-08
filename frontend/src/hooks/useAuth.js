import { useEffect, useState } from 'react';
import liff from '@line/liff';
import { getMe, USE_LIFF } from '../api';

const LIFF_ID = import.meta.env.VITE_LIFF_ID;

/**
 * 回傳 { user, error }
 *  - user : { empNo, empName }，由後端驗證後回傳（前端不自己決定身分）
 *  - error: { message, code?, lineUserId? }  例如尚未綁定（code = NOT_BOUND）
 */
export function useAuth() {
  const [state, setState] = useState({ user: null, error: null });

  useEffect(() => {
    async function init() {
      try {
        if (USE_LIFF) {
          console.log('LIFF_ID =', JSON.stringify(LIFF_ID));
          await liff.init({ liffId: LIFF_ID });
          if (!liff.isLoggedIn()) {
            liff.login();
            return;
          }
        }
        // 開發模式（USE_LIFF=false）時，後端 Auth:DevMode 會直接給假身分
        const res = await getMe();
        setState(res.ok ? { user: res.data, error: null } : { user: null, error: res.data });
      } catch (e) {
        setState({ user: null, error: { message: e.message || '登入失敗' } });
      }
    }
    init();
  }, []);

  return state;
}
