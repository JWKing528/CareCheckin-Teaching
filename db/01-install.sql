/* =====================================================================
   居服員打卡系統：安裝到老師專案的 DB_BAMBOO
   ---------------------------------------------------------------------
   這個腳本只會「新增」打卡系統需要的東西，不會刪除或修改原本的資料：
     1. Hcare_object（個案）新增兩個欄位：案家緯度、經度
     2. 新增 view：vw_Care_Schedule（把居服員月班表轉成一班一列）
     3. 新增資料表：Care_Punch（打卡紀錄）
     4. 新增資料表：Care_LineBind（LINE 帳號和居服員的對照）
   重複執行也沒關係，已經存在的東西會跳過。

   執行方式（擇一）：
     - SSMS：連到你的 DB_BAMBOO → 開啟這個檔案 → 執行（F5）
     - 指令：sqlcmd -S "你的伺服器名稱" -E -f 65001 -i 01-install.sql
   ===================================================================== */

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- 建立 filtered index 需要開啟
GO

USE DB_BAMBOO;
GO

/* ---------------------------------------------------------------------
   0. 檢查環境
   --------------------------------------------------------------------- */
IF CONVERT(int, SERVERPROPERTY('ProductMajorVersion')) < 14
BEGIN
    RAISERROR(N'SQL Server 版本太舊：vw_Care_Schedule 用到 STRING_AGG，需要 SQL Server 2017 以上。', 16, 1);
    SET NOEXEC ON;   -- 後面的指令都不執行
END

IF OBJECT_ID('dbo.Hcare_ServantSchDate', 'U') IS NULL
   OR OBJECT_ID('dbo.Hcare_object', 'U') IS NULL
   OR OBJECT_ID('dbo.C7ToDate', 'FN') IS NULL
   OR OBJECT_ID('dbo.DateToC7', 'FN') IS NULL
BEGIN
    RAISERROR(N'找不到 Hcare_ServantSchDate / Hcare_object / C7ToDate / DateToC7，請確認連到的是老師專案的 DB_BAMBOO。', 16, 1);
    SET NOEXEC ON;   -- 後面的指令都不執行
END
GO

/* ---------------------------------------------------------------------
   1. 個案加上案家座標（打卡時用來計算距離）
      原本的系統沒有這兩個欄位，所以要另外用 02-set-coordinates.sql 設定
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.Hcare_object', 'decLatitude') IS NULL
    ALTER TABLE dbo.Hcare_object ADD decLatitude decimal(8,6) NULL;
IF COL_LENGTH('dbo.Hcare_object', 'decLongitude') IS NULL
    ALTER TABLE dbo.Hcare_object ADD decLongitude decimal(9,6) NULL;
GO

/* ---------------------------------------------------------------------
   2. 班表 view
      Hcare_ServantSchDate 是居服員月班表：每天一列，H8～H19 代表 8 點～19 點，
      每一格填的是那個小時要去的個案案號。
      這個 view 把「連續同一個案號的格子」合併成一班，例如 H9、H10 都是 A001
      → A001 這一班 09:00～11:00。
   --------------------------------------------------------------------- */
CREATE OR ALTER VIEW dbo.vw_Care_Schedule
AS
WITH Slots AS (   -- 居服員月班表：H8~H19 轉成一小時一列，格子內容 = 個案案號
    SELECT DISTINCT                                   -- 防萬一同一天有重複資料
           ss.chDate,
           LTRIM(RTRIM(ss.SerCardNo)) AS CardNo,
           LTRIM(RTRIM(v.Cell))       AS recno,
           v.Hh
    FROM dbo.Hcare_ServantSchDate ss
    CROSS APPLY (VALUES
        (8,ss.H8),(9,ss.H9),(10,ss.H10),(11,ss.H11),(12,ss.H12),(13,ss.H13),
        (14,ss.H14),(15,ss.H15),(16,ss.H16),(17,ss.H17),(18,ss.H18),(19,ss.H19)
    ) v(Hh, Cell)
    WHERE LEN(RTRIM(ISNULL(v.Cell,''))) > 1           -- 排除空白與 'T'（有上班、沒指派個案）
),
Grp AS (
    SELECT chDate, CardNo, recno, Hh,
           Hh - ROW_NUMBER() OVER (PARTITION BY chDate, CardNo, recno ORDER BY Hh) AS grp
    FROM Slots
),
Shift AS (
    SELECT chDate, CardNo, recno, MIN(Hh) AS StartHh, MAX(Hh) + 1 AS EndHh
    FROM Grp GROUP BY chDate, CardNo, recno, grp
)
SELECT
    s.chDate,
    x.d                  AS dtSchedule,
    s.CardNo             AS chEmpNo,
    s.recno              AS chRecNo,
    RTRIM(o.name)        AS chCaseName,
    DATEADD(HOUR, s.StartHh, CAST(x.d AS datetime)) AS dtStart,
    DATEADD(HOUR, s.EndHh,   CAST(x.d AS datetime)) AS dtEnd,
    RTRIM(ISNULL(o.address1,'')) + RTRIM(ISNULL(o.address2,'')) + RTRIM(ISNULL(o.address3,'')) AS chServiceAddress,
    it.Items             AS chServiceItems,
    o.decLatitude, o.decLongitude
FROM Shift s
CROSS APPLY (SELECT CAST(dbo.C7ToDate(s.chDate) AS date) AS d) x
INNER JOIN dbo.Hcare_object o ON o.recno = s.recno
OUTER APPLY (
    SELECT STRING_AGG(t.item, CHAR(10)) WITHIN GROUP (ORDER BY t.pos) AS Items
    FROM (
        SELECT RTRIM(c.code) AS item, MIN(c.pos) AS pos
        FROM (VALUES (1,o.servicecode1),(2,o.servicecode2),(3,o.servicecode3),
                     (4,o.servicecode4),(5,o.servicecode5)) c(pos, code)
        WHERE LEN(RTRIM(ISNULL(c.code,''))) > 0
        GROUP BY RTRIM(c.code)
    ) t
) it;
GO

/* ---------------------------------------------------------------------
   3. 打卡紀錄
      chPunchType：I = 上班、O = 下班
      chStatus   ：N = 正常、L = 遲到、E = 早退
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Care_Punch', 'U') IS NULL
CREATE TABLE dbo.Care_Punch (
    Id             int IDENTITY(1,1) PRIMARY KEY,
    chRecNo        nchar(10)      NOT NULL,   -- 個案案號
    chEmpNo        char(10)       NOT NULL,   -- 居服員（SerCardNo）
    dtSchStart     datetime       NOT NULL,   -- 這一班的開始時間（和 view 的 dtStart 對應）
    dtSchEnd       datetime       NOT NULL,
    chPunchType    char(1)        NOT NULL,
    dtPunchTime    datetime       NOT NULL,   -- 實際打卡時間
    decLatitude    decimal(8,6)   NOT NULL,   -- 打卡時手機的位置
    decLongitude   decimal(9,6)   NOT NULL,
    decDistance    decimal(10,2)  NULL,       -- 和案家的距離（公尺）
    intDiffMinutes int            NOT NULL,   -- 和預定時間差幾分鐘（正數 = 比預定晚）
    chStatus       char(1)        NOT NULL,
    chRemark       nvarchar(200)  NULL
);
GO

-- 同一班只能有一筆上班卡（下班卡可以打很多次，所以只限制 I）
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Care_Punch_In' AND object_id = OBJECT_ID('dbo.Care_Punch'))
    CREATE UNIQUE INDEX UX_Care_Punch_In
        ON dbo.Care_Punch (chRecNo, chEmpNo, dtSchStart)
        WHERE chPunchType = 'I';
GO

/* ---------------------------------------------------------------------
   4. LINE 帳號和居服員的對照
      使用者加 Bot 好友時，程式會新增一筆只有 chLineUserId 的資料（chEmpNo 是 NULL = 還沒綁定）
      管理員再把 chEmpNo（SerCardNo）、chEmpName 填進去，就完成綁定
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Care_LineBind', 'U') IS NULL
CREATE TABLE dbo.Care_LineBind (
    chLineUserId varchar(50)  NOT NULL PRIMARY KEY,
    chEmpNo      varchar(20)  NULL,
    chEmpName    nvarchar(50) NULL,
    dtCreated    datetime     NOT NULL DEFAULT GETDATE()
);
GO

-- 一位居服員只能綁一個 LINE 帳號（還沒綁定的 NULL 不受限制）
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Care_LineBind_EmpNo' AND object_id = OBJECT_ID('dbo.Care_LineBind'))
    CREATE UNIQUE INDEX UX_Care_LineBind_EmpNo
        ON dbo.Care_LineBind (chEmpNo)
        WHERE chEmpNo IS NOT NULL;
GO

PRINT N'安裝完成';
GO

SET NOEXEC OFF;
GO
