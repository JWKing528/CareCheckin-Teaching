import { useCallback, useEffect, useState } from 'react';
import { getSchedule } from '../api';
import ScheduleCard from './ScheduleCard';

const TABS = [
  { key: 'yesterday', label: '昨天' },
  { key: 'today', label: '今天' },
  { key: 'tomorrow', label: '明天' },
];

export default function ScheduleTabs() {
  const [data, setData] = useState([]);
  const [tab, setTab] = useState('today');
  const [loading, setLoading] = useState(true);

  // 打卡成功後 ScheduleCard 會呼叫 onDone → 重新抓班表，畫面上的打卡時間就會更新
  const reload = useCallback(async () => {
    const res = await getSchedule();
    if (res.ok) setData(res.data);
  }, []);

  useEffect(() => {
    reload().finally(() => setLoading(false));
  }, [reload]);

  const today = new Intl.DateTimeFormat('sv-SE', { timeZone: 'Asia/Taipei' }).format(new Date());
  const groups = { yesterday: [], today: [], tomorrow: [] };

  data.forEach((s) => {
    const d = s.dtSchedule.slice(0, 10);
    if (d === today) groups.today.push(s);
    else if (d < today) groups.yesterday.push(s);
    else groups.tomorrow.push(s);
  });

  const list = groups[tab];

  return (
    <div>
      <div className="flex bg-white rounded-xl p-1 mb-4 shadow-sm border border-gray-100">
        {TABS.map((t) => (
          <button
            key={t.key}
            onClick={() => setTab(t.key)}
            className={`flex-1 py-2 rounded-lg text-sm font-medium transition-colors
              ${tab === t.key ? 'bg-blue-500 text-white' : 'text-gray-500'}`}
          >
            {t.label}
          </button>
        ))}
      </div>

      {loading ? (
        <div className="flex items-center justify-center py-16">
          <p className="text-gray-400 text-sm">載入排班中...</p>
        </div>
      ) : list.length === 0 ? (
        <div className="flex flex-col items-center justify-center py-16">
          <p className="text-gray-400 text-sm">這天沒有排班</p>
        </div>
      ) : (
        list.map((item) => (
          <ScheduleCard
            key={`${item.chRecNo}_${item.dtStart}`}
            item={item}
            isToday={tab === 'today'}
            onDone={reload}
          />
        ))
      )}
    </div>
  );
}
