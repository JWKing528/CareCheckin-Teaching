/* =====================================================================
   居服員打卡系統：教學用資料庫
   執行一次即可（重複執行也沒關係，不會刪掉資料表）
   執行完請接著執行 02-reset-demo.sql 產生示範班表
   ===================================================================== */

-- sqlcmd 預設會關掉這兩個設定，但建立 filtered index（只限制上班卡不能重複）需要開啟
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID('CareTeach') IS NULL
    CREATE DATABASE CareTeach;
GO

USE CareTeach;
GO

/* ---------------------------------------------------------------------
   1. 日期轉民國 7 碼：2026-12-08 → '1151208'
      （和正式環境的函式相同）
   --------------------------------------------------------------------- */
CREATE OR ALTER FUNCTION dbo.DateToC7 (@tDate datetime)
RETURNS char(7) AS
BEGIN
    RETURN (RIGHT('000' + CONVERT(varchar, CONVERT(int, DATEPART(yy, @tDate)) - 1911), 3)
          + RIGHT('00'  + CONVERT(varchar, DATEPART(mm, @tDate)), 2)
          + RIGHT('00'  + CONVERT(varchar, DATEPART(d,  @tDate)), 2));
END
GO

/* ---------------------------------------------------------------------
   2. 班表
      正式環境的 vw_Care_Schedule 是從「居服員月班表」和「個案資料」
      計算出來的 view，比較複雜。教學版直接用一張資料表存班表，
      再包一層同名的 view，所以後端程式完全不用改。
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Care_Schedule', 'U') IS NULL
CREATE TABLE dbo.Care_Schedule (
    Id               int IDENTITY(1,1) PRIMARY KEY,
    chDate           char(7)        NOT NULL,   -- 民國日期，例如 1151208
    dtSchedule       date           NULL,       -- 西元日期
    chEmpNo          nvarchar(10)   NULL,       -- 居服員編號
    chRecNo          nvarchar(21)   NULL,       -- 個案案號
    chCaseName       nvarchar(20)   NULL,       -- 個案姓名
    dtStart          datetime       NULL,       -- 服務開始時間
    dtEnd            datetime       NULL,       -- 服務結束時間
    chServiceAddress nvarchar(70)   NULL,       -- 服務地址
    chServiceItems   nvarchar(4000) NULL,       -- 服務項目（多項用換行分隔）
    decLatitude      decimal(8,6)   NULL,       -- 案家緯度
    decLongitude     decimal(9,6)   NULL        -- 案家經度
);
GO

CREATE OR ALTER VIEW dbo.vw_Care_Schedule
AS
SELECT chDate, dtSchedule, chEmpNo, chRecNo, chCaseName, dtStart, dtEnd,
       chServiceAddress, chServiceItems, decLatitude, decLongitude
FROM dbo.Care_Schedule;
GO

/* ---------------------------------------------------------------------
   3. 打卡紀錄（欄位和正式環境相同）
      chPunchType：I = 上班、O = 下班
      chStatus   ：N = 正常、L = 遲到、E = 早退
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Care_Punch', 'U') IS NULL
CREATE TABLE dbo.Care_Punch (
    Id             int IDENTITY(1,1) PRIMARY KEY,
    chRecNo        nchar(10)      NOT NULL,
    chEmpNo        char(10)       NOT NULL,
    dtSchStart     datetime       NOT NULL,   -- 這一班的開始時間（和班表的 dtStart 對應）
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
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_Care_Punch_In')
    CREATE UNIQUE INDEX UX_Care_Punch_In
        ON dbo.Care_Punch (chRecNo, chEmpNo, dtSchStart)
        WHERE chPunchType = 'I';
GO

/* ---------------------------------------------------------------------
   4. LINE 帳號和居服員的對照
      使用者加 Bot 好友時，程式會先新增一筆只有 chLineUserId 的資料（chEmpNo 是 NULL = 還沒綁定）
      管理員再手動把 chEmpNo、chEmpName 填進去，就完成綁定
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Care_LineBind', 'U') IS NULL
CREATE TABLE dbo.Care_LineBind (
    chLineUserId varchar(50)  NOT NULL PRIMARY KEY,
    chEmpNo      varchar(20)  NULL,
    chEmpName    nvarchar(50) NULL,
    dtCreated    datetime     NOT NULL DEFAULT GETDATE()
);
GO

/* ---------------------------------------------------------------------
   5. 重設示範資料：清掉班表和打卡紀錄，依「今天」重新產生
      後端只查「昨天～明天」的班，所以每次上課前都要執行一次
   --------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.sp_ResetDemo
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @emp   nvarchar(10) = N'066001';
    DECLARE @today datetime     = CAST(CAST(GETDATE() AS date) AS datetime);
    DECLARE @yday  datetime     = DATEADD(DAY, -1, @today);
    DECLARE @tmr   datetime     = DATEADD(DAY,  1, @today);
    -- 「現在」無條件捨去到 10 分鐘，例如 14:37 → 14:30
    DECLARE @now10 datetime     = DATEADD(MINUTE, DATEDIFF(MINUTE, 0, GETDATE()) / 10 * 10, 0);

    -- 案家座標：前端假 GPS 是 (23.993600, 121.601200)
    DECLARE @nearLat decimal(8,6) = 23.993700, @nearLng decimal(9,6) = 121.601300;  -- 約 15 公尺，可以打卡
    DECLARE @farLat  decimal(8,6) = 23.980000, @farLng  decimal(9,6) = 121.610000;  -- 約 1.7 公里，會被擋下

    DECLARE @items1 nvarchar(4000) =
        N'BA04   協助進食或管灌餵食' + CHAR(10) +
        N'BA01   基本身體清潔' + CHAR(10) +
        N'BA15-1   家務協助-每次30分鐘' + CHAR(10) +
        N'BA03   測量生命徵象(血壓、體溫、脈博、呼吸)';
    DECLARE @items2 nvarchar(4000) =
        N'BA07   協助沐浴及洗頭' + CHAR(10) +
        N'BA15-1   家務協助-每次30分鐘';

    DELETE FROM dbo.Care_Punch;
    DELETE FROM dbo.Care_Schedule;

    DECLARE @s TABLE (chRecNo nvarchar(21), chCaseName nvarchar(20), dtStart datetime, dtEnd datetime,
                      addr nvarchar(70), items nvarchar(4000), lat decimal(8,6), lng decimal(9,6));

    INSERT INTO @s VALUES
    -- 昨天：已經做完的班（下面會補上打卡紀錄）
    (N'11101001', N'趙個案', DATEADD(HOUR,  9, @yday), DATEADD(HOUR, 11, @yday), N'花蓮縣花蓮市示範路1號', @items1, @nearLat, @nearLng),
    -- 昨天：忘記打卡的班
    (N'11101002', N'錢個案', DATEADD(HOUR, 14, @yday), DATEADD(HOUR, 16, @yday), N'花蓮縣花蓮市示範路2號', @items2, @nearLat, @nearLng),
    -- 今天：馬上就能打上班卡的班（10 分鐘內開始）
    (N'11101001', N'趙個案', DATEADD(MINUTE, 10, @now10), DATEADD(MINUTE, 130, @now10), N'花蓮縣花蓮市示範路1號', @items1, @nearLat, @nearLng),
    -- 今天：示範「距離太遠」（時間沒問題，但案家在 1.7 公里外）
    (N'11101003', N'孫個案', DATEADD(MINUTE, -60, @now10), DATEADD(MINUTE, 60, @now10), N'花蓮縣花蓮市遠方路3號', @items2, @farLat, @farLng),
    -- 明天：還沒到的班
    (N'11101002', N'錢個案', DATEADD(HOUR,  9, @tmr), DATEADD(HOUR, 12, @tmr), N'花蓮縣花蓮市示範路2號', @items2, @nearLat, @nearLng);

    INSERT INTO dbo.Care_Schedule (chDate, dtSchedule, chEmpNo, chRecNo, chCaseName, dtStart, dtEnd,
                                   chServiceAddress, chServiceItems, decLatitude, decLongitude)
    SELECT dbo.DateToC7(dtStart), CAST(dtStart AS date), @emp, chRecNo, chCaseName, dtStart, dtEnd,
           addr, items, lat, lng
    FROM @s;

    -- 另一位居服員的班：用來說明「每個人只看得到自己的班」
    INSERT INTO dbo.Care_Schedule (chDate, dtSchedule, chEmpNo, chRecNo, chCaseName, dtStart, dtEnd,
                                   chServiceAddress, chServiceItems, decLatitude, decLongitude)
    VALUES (dbo.DateToC7(@today), CAST(@today AS date), N'066005', N'11101004', N'李個案',
            DATEADD(HOUR, 10, @today), DATEADD(HOUR, 12, @today), N'花蓮縣花蓮市示範路4號', @items2, @nearLat, @nearLng);

    -- 昨天第一班的打卡紀錄：準時上班、準時下班
    INSERT INTO dbo.Care_Punch (chRecNo, chEmpNo, dtSchStart, dtSchEnd, chPunchType, dtPunchTime,
                                decLatitude, decLongitude, decDistance, intDiffMinutes, chStatus)
    VALUES
    (N'11101001', '066001', DATEADD(HOUR, 9, @yday), DATEADD(HOUR, 11, @yday), 'I', DATEADD(MINUTE, 535, @yday),
     23.993600, 121.601200, 15, -5, 'N'),
    (N'11101001', '066001', DATEADD(HOUR, 9, @yday), DATEADD(HOUR, 11, @yday), 'O', DATEADD(MINUTE, 662, @yday),
     23.993600, 121.601200, 15, 2, 'N');

    SELECT chDate, chEmpNo, chCaseName, dtStart, dtEnd FROM dbo.vw_Care_Schedule ORDER BY dtStart;
END
GO
