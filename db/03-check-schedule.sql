/* =====================================================================
   檢查班表：畫面上沒有班的時候，用這個腳本找原因
   ---------------------------------------------------------------------
   打卡系統只會顯示「昨天、今天、明天」的班。
   如果畫面顯示「這天沒有排班」，通常是：
     - 還沒在個案管理系統（居服員月班表）排這幾天的班
     - appsettings.Development.json 的 DevEmpNo 不是你排班的那位居服員
   ===================================================================== */
USE DB_BAMBOO;
GO

DECLARE @emp nvarchar(20) = N'066001';   -- ← 換成 appsettings.Development.json 的 DevEmpNo

-- 1. 這位居服員昨天～明天的班（這就是打卡畫面會看到的資料）
SELECT chDate, chEmpNo, chRecNo, chCaseName, dtStart, dtEnd,
       decLatitude, decLongitude,
       CASE WHEN decLatitude IS NULL THEN N'⚠ 沒有座標，不能打卡' ELSE N'' END AS 提醒
FROM dbo.vw_Care_Schedule
WHERE chEmpNo = @emp
  AND chDate BETWEEN dbo.DateToC7(DATEADD(DAY, -1, GETDATE())) AND dbo.DateToC7(DATEADD(DAY, 1, GETDATE()))
ORDER BY dtStart;

-- 2. 最近有排班的居服員（不知道 DevEmpNo 要填什麼時參考）
SELECT TOP 20 chEmpNo, MIN(chDate) AS 最早, MAX(chDate) AS 最晚, COUNT(*) AS 班數
FROM dbo.vw_Care_Schedule
WHERE chDate >= dbo.DateToC7(DATEADD(DAY, -30, GETDATE()))
GROUP BY chEmpNo
ORDER BY MAX(chDate) DESC;
GO
