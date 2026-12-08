import { useState } from 'react';
import { punch } from '../api';

// "2026-10-23T09:03:12" → "09:03"
const hhmm = (s) => s?.slice(11, 16);

const STATUS_TEXT = { N: '正常', L: '遲到', E: '早退' };
const GPS_ERRORS = {
  1: '您拒絕了定位權限，請到手機設定開啟',
  2: '目前無法取得您的位置（訊號問題）',
  3: '取得位置逾時，請重試',
};

// 開發模式用假座標（.env.development 設定）；正式／Demo 用真的 GPS
const FAKE_GPS = import.meta.env.VITE_FAKE_GPS === 'true';
const FAKE_POS = {
  latitude: Number(import.meta.env.VITE_FAKE_LAT),
  longitude: Number(import.meta.env.VITE_FAKE_LNG),
};

function getPosition() {
  if (FAKE_GPS) return Promise.resolve(FAKE_POS);
  return new Promise((resolve, reject) =>
    navigator.geolocation.getCurrentPosition(
      (pos) => resolve({ latitude: pos.coords.latitude, longitude: pos.coords.longitude }),
      reject,
      { enableHighAccuracy: true, timeout: 10000 }
    )
  );
}

// "2026-10-23 09:03:12"（台灣時間，字串可直接比大小）
const twNow = () =>
  new Intl.DateTimeFormat('sv-SE', {
    timeZone: 'Asia/Taipei',
    dateStyle: 'short',
    timeStyle: 'medium',
  }).format(new Date());

export default function ScheduleCard({ item, isToday, onDone }) {
  const [msg, setMsg] = useState('');
  const [loading, setLoading] = useState(false);

  async function doPunch(punchType) {
    if (punchType === 'O') {
      const endStr = item.dtEnd.replace('T', ' ').slice(0, 19);
      let tip = null;
      if (item.OutTime) {
        tip = `已有下班打卡紀錄（${hhmm(item.OutTime)}），再打一次將以最新一次為準，確定嗎？`;
      } else if (!item.InTime) {
        tip = '您尚未打上班卡，確定要直接打下班卡嗎？\n系統會記錄為漏打上班卡。';
      } else if (twNow() < endStr) {
        tip = `目前還沒到下班時間（${hhmm(item.dtEnd)}），確定要現在打下班卡嗎？`;
      }
      if (tip && !window.confirm(tip)) return;
    }

    setLoading(true);
    setMsg('');
    try {
      const pos = await getPosition();
      const result = await punch({
        chRecNo: item.chRecNo,
        dtStart: item.dtStart,   // 原樣送回，不要轉成 Date
        punchType,
        ...pos,
      });
      setMsg(result.message ?? '');
      if (result.ok) onDone?.();
    } catch (err) {
      // GeolocationPositionError 有 code 1~3；其他視為網路問題
      setMsg(err?.code ? (GPS_ERRORS[err.code] ?? '無法取得GPS位置') : '網路或伺服器錯誤，請稍後再試');
    } finally {
      setLoading(false);
    }
  }

  const statusBadge = item.OutTime && !item.InTime
  ? { text: '漏打上班卡', color: 'bg-red-100 text-red-700' }
  : item.OutTime
  ? { text: '已完成', color: 'bg-gray-100 text-gray-600' }
  : item.InTime
  ? { text: '服務中', color: 'bg-blue-100 text-blue-700' }
  : { text: '未打卡', color: 'bg-orange-100 text-orange-700' };

  return (
    <div className="bg-white rounded-2xl shadow-sm border border-gray-100 p-4 mb-3">
      <div className="flex justify-center items-start mb-2 whitespace-pre-line">
        <h3 className="font-bold text-gray-900 text-base">{item.chCaseName}</h3>
      </div>
      <span className={`text-xs px-2 py-1 rounded-full font-medium ${statusBadge.color}`}>
        {statusBadge.text}
      </span>
      <div className="flex justify-between items-start mb-2 whitespace-pre-line mt-3">
        <h3 className="text-gray-900 text-base">{item.chServiceItems}</h3>
      </div>

      <div className="space-y-1 mb-4">
        <p className="text-sm text-gray-500">地址： {item.chServiceAddress}</p>
        <p className="text-sm text-gray-500">
          服務時間： {hhmm(item.dtStart)} - {hhmm(item.dtEnd)}
        </p>

        {/* 實際打卡時間 */}
        {!item.InTime && item.OutTime && (
          <p className="text-sm text-red-600">上班打卡： 未打卡（漏打）</p>
        )}
        {item.InTime && (
          <p className="text-sm text-blue-600">
            上班打卡： {hhmm(item.InTime)}
            {item.InStatus && item.InStatus !== 'N' && `（${STATUS_TEXT[item.InStatus]}）`}
          </p>
        )}
        {item.OutTime && (
          <p className="text-sm text-gray-700">
            下班打卡： {hhmm(item.OutTime)}
            {item.OutStatus && item.OutStatus !== 'N' && `（${STATUS_TEXT[item.OutStatus]}）`}
          </p>
        )}
      </div>

      {isToday && (
        <div className="flex gap-2">
          <button
             disabled={loading || item.InTime || item.OutTime}
            onClick={() => doPunch('I')}
            className="flex-1 py-3 rounded-xl font-medium text-sm
                       bg-blue-500 text-white active:bg-blue-600
                       disabled:bg-gray-100 disabled:text-gray-400"
          >
            {item.InTime ? `已上班打卡 ${hhmm(item.InTime)}` : '上班打卡'}
          </button>
          <button
            disabled={loading }
            onClick={() => doPunch('O')}
            className="flex-1 py-3 rounded-xl font-medium text-sm
                       bg-gray-700 text-white active:bg-gray-800
                       disabled:bg-gray-100 disabled:text-gray-400"
          >
            {item.OutTime ? `重新下班打卡（目前 ${hhmm(item.OutTime)}）` : '下班打卡'}
          </button>
        </div>
      )}

      {msg && <p className="mt-2 text-sm text-center text-gray-600">{msg}</p>}
    </div>
  );
}
