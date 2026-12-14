# 03 LINE Bot 與 Webhook（第 3 堂）

目標：用手機傳「今日紀錄」給你自己的 LINE Bot，Bot 會回覆今天的班表。

> 圖解請看 [05 圖解前後端](05-圖解前後端.md) 的第 5 節。

## 先懂一件事：Webhook 是「LINE 打電話給你」

前兩堂都是**你**（瀏覽器）去呼叫後端。Bot 剛好相反：

```
手機傳訊息給 Bot
      │
      ▼
LINE 平台 ──(主動 POST 到你設定的網址)──▶ 你的後端 /api/line/webhook
                                              │ 查資料庫，組好要回的文字
LINE 平台 ◀──(呼叫 LINE 的 Reply API)─────────┘
      │
      ▼
手機收到 Bot 的回覆
```

這個「LINE 主動呼叫的網址」就叫 **Webhook URL**。

問題是：LINE 在網路上，你的後端在自己的筆電上（`localhost`），LINE 連不到。
所以要用 **ngrok** 開一條通道，給你的筆電一個網路上的網址：

```
https://你的名字.ngrok-free.app  ──ngrok 通道──▶  你筆電的 localhost:5173 ──▶ 後端 :6785
```

---

## 步驟 1：建立 Provider 和 Messaging API channel

1. 打開 <https://developers.line.biz/console/>，用你的 LINE 帳號登入
2. **Create a new provider**：名稱隨意，例如 `小明的打卡練習`
3. 在這個 provider 裡選 **Create a Messaging API channel**
   - 畫面會帶你去建立「LINE 官方帳號」。填寫帳號名稱（例如 `小明打卡 Bot`）、類別隨意選
   - 建好後到 **LINE Official Account Manager** → 右上 **設定** → **Messaging API** → **啟用 Messaging API** → 選擇剛剛建立的 provider
4. 回到 LINE Developers Console，在你的 provider 裡會看到這個 channel

> ⚠️ 第 4 堂的 LINE Login channel **一定要建在同一個 provider 底下**。同一個人在不同 provider 拿到的 LINE userId 不一樣，綁定會對不上。

## 步驟 2：把兩個機密填進後端

在 channel 頁面找到：

| 要找的東西 | 位置 | 填到 |
|---|---|---|
| Channel secret | **Basic settings** 分頁，最下面 | `MessagingChannelSecret` |
| Channel access token | **Messaging API** 分頁最下面 → **Issue** | `MessagingAccessToken` |

打開 `backend/CareCheckinApi/appsettings.Development.json`，填入：

```json
  "Line": {
    "LoginChannelId": "",
    "MessagingChannelSecret": "貼上 Channel secret",
    "MessagingAccessToken": "貼上 Channel access token"
  }
```

> 🔒 這兩個值是機密。有了它們，別人就可以假冒你的 Bot 發訊息。不要貼到群組，也不要上傳到網路上。

改完後，**把後端停掉（Visual Studio 按 Shift + F5）再重新按 F5**，新的設定才會生效。前端也要啟動。

| 用途 | 機密 |
|---|---|
| 驗證「這個請求真的是 LINE 送來的」 | Channel secret |
| 呼叫 LINE 的 API 回覆訊息 | Channel access token |

## 步驟 3：啟動 ngrok

1. 安裝 ngrok（PowerShell）：
   ```powershell
   winget install ngrok.ngrok
   ```
   裝完把 PowerShell 關掉重開。
2. 登入 <https://dashboard.ngrok.com>：
   - 左邊 **Your Authtoken** → 複製指令，在 PowerShell 執行：
     ```powershell
     ngrok config add-authtoken 你的authtoken
     ```
   - 左邊 **Domains** → 建立一個免費網域，例如 `xxxx.ngrok-free.app`。**這個網域以後都不會變**
> [!CAUTION]
> **🆕 開 ngrok 之前先確認 Vite 版本**：在 `frontend` 資料夾執行 `npm ls vite`，版本要是 **8.2.5 以上**。
> 如果不是，先照 [02 第一次執行](02-第一次執行.md) 最後的「🆕 更新程式碼（安全性更新）」更新。舊版 Vite 開到網路上會有安全漏洞。

3. 在 VS Code 再開**一個新的終端機**（按終端機右上角的 **+**；前端那個終端機和 Visual Studio 的後端都不要關）：
   ```powershell
   ngrok http 5173 --url=https://你的網域.ngrok-free.app
   ```
4. ✅ 用瀏覽器打開 `https://你的網域.ngrok-free.app`，會先看到 ngrok 的提醒頁，按 **Visit Site**，就會看到班表頁面

> 注意 ngrok 是接到 **5173（前端）**，不是後端。前端的 Vite 會把 `/api` 開頭的請求轉給後端，所以只要開一條通道就夠了。

## 步驟 4：設定 Webhook URL

1. LINE Developers Console → 你的 Messaging API channel → **Messaging API** 分頁
2. **Webhook URL** → Edit → 填入：
   ```
   https://你的網域.ngrok-free.app/api/line/webhook
   ```
3. 按 **Verify** → ✅ 顯示 **Success**
4. 打開 **Use webhook**

再到 **LINE Official Account Manager** → **設定** → **回應設定**：

- **自動回應訊息**：關閉
- **加入好友的歡迎訊息**：關閉

這兩個不關的話，官方帳號會自己多回一則罐頭訊息。

> Verify 失敗？
> - 顯示 401：Channel secret 填錯，或改完沒有重新啟動後端
> - 顯示 404 或連不到：ngrok、前端或後端其中一個沒開，或網址打錯（結尾是 `/api/line/webhook`）

## 步驟 5：加 Bot 好友、綁定

1. Messaging API 分頁上方有 **QR code**，用手機 LINE 掃描，加入好友
2. ✅ Bot 會回兩則訊息：歡迎詞，以及一串 `U` 開頭的代碼，也就是你的 **LINE userId**

這時候資料庫已經多了一筆「還沒綁定」的資料。在 SSMS 執行：

```sql
USE DB_BAMBOO;
SELECT * FROM Care_LineBind;
```

`chEmpNo` 是 `NULL`，表示系統還不知道這個 LINE 帳號是哪一位居服員。

3. 你現在是「管理員」，幫自己綁定成第 1 堂排班的那位居服員（就是 `appsettings.Development.json` 的 `DevEmpNo`）：

```sql
UPDATE Care_LineBind
SET chEmpNo = '你的居服員編號', chEmpName = N'你的名字'
WHERE chLineUserId = '貼上你的U開頭代碼';
```

4. 在 LINE 傳 `綁定` → ✅ 回覆「您已綁定員工編號 xxxxxx…」
5. 傳 `今日紀錄` → ✅ 回覆今天的班表和打卡狀態
6. 隨便傳一句話 → 回覆可以使用的指令

## 步驟 6：看看 LINE 到底送了什麼過來

打開 `backend/CareCheckinApi/Controllers/LineWebhookController.cs`，看 `Webhook()` 這個方法：

1. **讀原始內容**：`ReadToEndAsync()`
2. **驗證簽章**：`IsValidSignature()`。用 Channel secret 算出一個值，和 LINE 放在 header 的 `X-Line-Signature` 比對。對不上就回 401。
   - 為什麼要驗證？Webhook 網址是公開的，任何人都可以 POST 假訊息過來。只有 LINE 知道 Channel secret，所以簽章對得上才代表訊息真的是 LINE 送的。
3. **處理事件**：`HandleEventAsync()`。把 `follow`（加好友）、文字訊息、postback 都轉成「指令」，再用 `switch` 決定要做什麼
4. **回覆**：`_line.ReplyAsync()`，用 `replyToken` 呼叫 LINE 的 Reply API

### 下中斷點（用 Visual Studio 2022）

和 WinForm 除錯的方式一樣：

1. 在 Visual Studio 打開 `Controllers\LineWebhookController.cs`，在 `using var doc = JsonDocument.Parse(body);` 那一行按 **F9**，出現紅點
2. 確認後端是用 **F5**（偵錯模式）啟動的
3. 用手機傳一句話給 Bot → Visual Studio 停在中斷點
4. 把滑鼠移到 `body` 上，看 LINE 送來的 JSON：裡面有 `type`、`message.text`、`source.userId`、`replyToken`
5. 按 **F10** 一行一行往下走，或按 **F5** 繼續執行

> 中斷點停太久，LINE 會判定逾時。`replyToken` 也有使用期限，所以這次 Bot 可能不會回覆，這是正常的。

## 常見問題

| 狀況 | 原因和解法 |
|---|---|
| Bot 完全沒反應 | 檢查 ngrok、前端、後端三個終端機都開著；Webhook 的 **Use webhook** 有打開 |
| Bot 回了兩則，其中一則是罐頭訊息 | 去關掉 Official Account Manager 的「自動回應訊息」 |
| 傳「今日紀錄」回覆「尚未綁定」 | `UPDATE` 的 userId 貼錯，或還沒執行 `UPDATE` |
| 今日紀錄沒有班 | 今天還沒排班。到個案管理系統排今天的班，再用 `db\03-check-schedule.sql` 確認 |
| ngrok 顯示 `ERR_NGROK_3200` 或類似錯誤 | 網域打錯，或沒有執行 `add-authtoken` |
