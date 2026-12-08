import { useAuth } from './hooks/useAuth';
import ScheduleTabs from './components/ScheduleTabs';

function App() {
  const { user, error } = useAuth();

  return (
    <div className="min-h-screen bg-gray-50">
      {/* 頂部標題列 */}
      <header className="bg-white border-b border-gray-100 px-4 py-4 sticky top-0 z-10">
        <h1 className="text-lg font-bold text-gray-900">居服員服務打卡</h1>
        {user && <p className="text-sm text-gray-500 mt-0.5">{user.empName}</p>}
      </header>

      {/* 主要內容 */}
      <main className="px-4 py-4 max-w-md mx-auto">
        {error ? (
          <div className="bg-white rounded-2xl border border-gray-100 p-4 text-center">
            <p className="text-gray-700 text-sm">{error.message}</p>
            {error.lineUserId && (
              <p className="mt-3 text-xs text-gray-500 break-all select-all">
                您的代碼：{error.lineUserId}
              </p>
            )}
          </div>
        ) : user ? (
          <ScheduleTabs />
        ) : (
          <div className="flex items-center justify-center py-20">
            <p className="text-gray-400 text-sm">載入中...</p>
          </div>
        )}
      </main>
    </div>
  );
}

export default App;
