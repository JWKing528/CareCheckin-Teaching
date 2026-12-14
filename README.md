# 居服員 LINE 打卡系統（教學版）

> [!IMPORTANT]
> **🆕 第 1 堂課後更新（2026-12-11）：第 2 堂課前請先做！**
> 打開 Visual Studio Installer，補裝 **「ASP.NET 與網頁程式開發」**，詳細步驟見 [01 環境安裝](docs/01-環境安裝.md) 第 1 節第 4 步。
> 講義裡標了 🆕 的地方都是這次新增的內容。

> [!CAUTION]
> **🆕 安全性更新（2026-12-14）：第 3 堂課前一定要做！**
> 前端用的 Vite 有一個嚴重的安全漏洞（CVE-2026-140097）。第 3 堂開 ngrok 之後，網路上的人可能透過這個漏洞讀你電腦裡的檔案、執行程式。
> 請照 [02 第一次執行](docs/02-第一次執行.md) 最後的「**🆕 更新程式碼（安全性更新）**」做一次，確認 Vite 版本是 **8.2.5 以上**。

居服員（居家服務員）每天要到不同個案家裡服務。這套系統讓居服員在 LINE 裡打開網頁、看到自己的班表，到了案家用手機 GPS 打上班卡、下班卡。

```
手機 LINE ──▶ 前端網頁（React）──▶ 後端 API（ASP.NET Core）──▶ 資料庫（SQL Server）
                                         ▲
LINE 平台 ── Webhook（有人傳訊息給 Bot）──┘
```

## 資料夾

| 資料夾 | 內容 |
|---|---|
| `frontend/` | 前端網頁：React + Vite |
| `backend/` | 後端 API：ASP.NET Core (.NET 8)，用 Visual Studio 2022 開啟 `CareCheckinApi.sln` |
| `db/` | 建立資料庫的 SQL |
| `docs/` | 講義，照順序做 |

## 講義

1. [環境安裝](docs/01-環境安裝.md)：第 1 堂課前先裝好
2. [第一次執行](docs/02-第一次執行.md)：第 1 堂
3. [LINE Bot 與 Webhook](docs/03-LINE-Bot.md)：第 3 堂
4. [LIFF：在 LINE 裡開網頁](docs/04-LIFF.md)：第 4 堂
5. [圖解前後端](docs/05-圖解前後端.md)：用圖和比喻看懂整套系統（隨時可看）

課程安排請看 [課程大綱](docs/00-課程大綱.md)。

## 快速啟動（環境都裝好之後）

```powershell
# 1. 第一次使用：在 SSMS 對 DB_BAMBOO 執行 db/01-install.sql
#    每堂課開始前：在個案管理系統排好今天的班（居服員的上班時段要在課堂時間內），用 db/03-check-schedule.sql 確認

# 2. 啟動後端：用 Visual Studio 2022 開 backend/CareCheckinApi.sln，選 http 按 F5
#    或用指令：
cd backend
dotnet run --project CareCheckinApi --launch-profile http

# 3. 再開一個終端機視窗：啟動前端
cd frontend
npm run dev
```

用瀏覽器打開 <http://localhost:5173>。
