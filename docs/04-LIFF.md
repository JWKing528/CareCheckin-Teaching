# 04 LIFF：在 LINE 裡開網頁（第 4 堂）

目標：在手機 LINE 裡打開打卡網頁，用**你自己的 LINE 身分**登入，用**手機真正的 GPS** 打卡。

## LIFF 是什麼

**LIFF**（LINE Front-end Framework）就是「在 LINE 裡面開的網頁」。和一般網頁比起來，它多了一個重要的能力：**知道現在是誰在用**。

前三堂的身分是假的：後端 `DevMode` 直接把你當成 066001。真正上線時，後端要知道「按打卡的是哪一位居服員」。流程是：

```
① 手機 LINE 打開 LIFF 網址
② 前端 liff.init() → 使用者已經登入 LINE → 取得 ID Token（一串加密過的身分證明）
③ 前端呼叫 API 時，在 header 帶上：Authorization: Bearer <ID Token>
④ 後端把 ID Token 送去 LINE 驗證 → LINE 回答：這是 userId = Uxxxx
⑤ 後端用 userId 查 Care_LineBind → 員工編號 066001
⑥ 用 066001 查班表、打卡
```

重點：**前端不會告訴後端「我是 066001」**，因為前端送什麼都可以造假。後端只相信 LINE 驗證過的身分。

對應的程式：

| 步驟 | 檔案 |
|---|---|
| ② | `frontend/src/hooks/useAuth.js` |
| ③ | `frontend/src/api.js` 的 `request()` |
| ④ | `backend/CareCheckinApi/Services/LineAuthService.cs` |
| ⑤ | `backend/CareCheckinApi/Filters/LineAuthFilter.cs` |

---

## 步驟 1：建立 LINE Login channel

1. LINE Developers Console → **和第 3 堂同一個 provider** → **Create a new channel** → **LINE Login**
2. 填寫：
   - Channel name：例如 `小明打卡登入`
   - App types：勾選 **Web app**
   - 其他必填欄位隨意填
3. 建好後，在 **Basic settings** 找到 **Channel ID**（一串數字）
4. 填進 `backend/CareCheckinApi/appsettings.Development.json`：
   ```json
   "LoginChannelId": "貼上 Channel ID",
   ```

## 步驟 2：建立 LIFF app

1. 同一個 LINE Login channel → **LIFF** 分頁 → **Add**
2. 填寫：

   | 欄位 | 填什麼 |
   |---|---|
   | LIFF app name | `打卡` |
   | Size | **Full** |
   | Endpoint URL | `https://你的網域.ngrok-free.app`（第 3 堂的 ngrok 網域，**結尾不要加 /api**） |
   | Scopes | 勾選 **openid**（一定要勾，才拿得到 ID Token）和 **profile** |
   | Bot link feature | Off |

3. 建好後會得到 **LIFF ID**（格式像 `1234567890-AbCdEfGh`）和 **LIFF URL**（`https://liff.line.me/1234567890-AbCdEfGh`）

## 步驟 3：前端改成 LIFF 模式

1. 在 `frontend` 資料夾，把 `.env.local.example` 複製一份，改名為 `.env.local`
2. 打開 `.env.local`，填入你的 LIFF ID：
   ```
   VITE_USE_LIFF=true
   VITE_LIFF_ID=1234567890-AbCdEfGh
   VITE_FAKE_GPS=false
   ```
3. **重新啟動前端和後端**（前端：終端機按 Ctrl + C 再 `npm run dev`；後端：Visual Studio 按 Shift + F5 再按 F5）
4. 確認 ngrok 也開著

## 步驟 4：用手機打開

1. 在 LINE 把 **LIFF URL** 傳給 Bot，或傳到自己的 Keep 筆記，再點這個網址
2. 第一次會看到 ngrok 的提醒頁 → 按 **Visit Site**
3. LINE 問你是否允許存取 → **允許**
4. ✅ 看到打卡頁面，上方顯示你在第 3 堂綁定時填的名字

### 用真的 GPS 打卡

按「上班打卡」，手機會詢問是否允許取得位置 → 允許。

❌ 你應該會看到「距離案家 xxxx 公尺，超過允許範圍」，因為示範案家的座標不在教室。

把趙個案的案家改到你現在的位置：

1. 手機打開 Google 地圖，長按你目前的位置，上方會出現座標，例如 `23.97xxxx, 121.60xxxx`
2. 在電腦執行（換成你的座標）：
   ```powershell
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d CareTeach -Q "UPDATE Care_Schedule SET decLatitude=23.97xxxx, decLongitude=121.60xxxx WHERE chCaseName=N'趙個案'"
   ```
3. 回到手機再按一次打卡 → ✅ 成功

> 室內 GPS 誤差可能超過 30 公尺。如果還是太遠，可以到窗邊再試，或是把 `appsettings.json` 的 `MaxDistanceMeters` 暫時調大（改完要重新啟動後端）。
> 重新執行 `02-reset-demo.sql` 時，座標會變回示範座標。

## 步驟 5：試試「還沒綁定」的情況

1. 把自己的綁定拿掉：
   ```powershell
   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -d CareTeach -Q "UPDATE Care_LineBind SET chEmpNo=NULL, chEmpName=NULL"
   ```
2. 手機重新打開 LIFF → ✅ 顯示「尚未綁定員工帳號，請把下方代碼提供給管理員」和你的代碼
   - 這是後端回傳 **403**，前端把訊息顯示出來（`App.jsx`）
3. 再用第 3 堂的 `UPDATE` 綁回去 → 重新打開 → 恢復正常

## 步驟 6（有時間再做）：圖文選單

LINE Official Account Manager → **圖文選單** → 建立：

- 版型選兩格
- 左邊動作：**連結**，網址填 LIFF URL，文字寫「簽到退」
- 右邊動作：**文字**，填 `今日紀錄`
- 套用到所有使用者

✅ 和 Bot 的聊天室下方會出現選單：點左邊開打卡頁，點右邊查今日紀錄。這就是一個完整的 LINE 打卡服務。

## 想回到電腦上開發（不用 LINE 登入）

把 `frontend/.env.local` 刪掉或改名，再重新啟動前端，就會回到第 1 堂的 DevMode 模式。

## 常見問題

| 狀況 | 原因和解法 |
|---|---|
| 畫面顯示「登入已失效」或一直跳回 LINE 登入 | 後端的 `LoginChannelId` 沒填或填錯（要填 **LINE Login** channel 的 ID，不是 Messaging API 的），或改完沒重新啟動後端 |
| `liff.init` 失敗 / 畫面顯示 `LIFF ID` 相關錯誤 | `.env.local` 的 LIFF ID 打錯，或改完沒有重新啟動前端 |
| 顯示「尚未綁定」，但第 3 堂已經綁定了 | LINE Login channel 和 Messaging API channel **不在同一個 provider**，userId 不同。把畫面上的代碼重新 `UPDATE` 綁定一次 |
| 一直顯示 ngrok 提醒頁，按了沒反應 | 重新開啟 LIFF 網址 |
| 打卡顯示「無法取得 GPS 位置」 | 手機設定 → LINE → 位置權限，改成「使用 App 期間」 |
| 換了 ngrok 網域 | Webhook URL 和 LIFF 的 Endpoint URL **兩個地方都要改** |
