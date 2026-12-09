/* =====================================================================
   設定案家座標
   ---------------------------------------------------------------------
   打卡時，後端會計算「手機位置」和「案家座標」的距離，超過 30 公尺就不能打卡。
   原本的個案管理系統沒有座標，所以要用這個腳本手動設定。
   沒有設定座標的個案，打卡時會顯示「此個案尚未設定座標」。

   步驟：
     1. 先執行第 1 段，找到要設定的個案案號（recno）
     2. 修改第 2 段的案號和座標，再執行
   ===================================================================== */
USE DB_BAMBOO;
GO

-- 1. 查詢個案和目前的座標
SELECT recno, RTRIM(name) AS 姓名,
       RTRIM(ISNULL(address1,'')) + RTRIM(ISNULL(address2,'')) + RTRIM(ISNULL(address3,'')) AS 地址,
       decLatitude AS 緯度, decLongitude AS 經度
FROM dbo.Hcare_object
ORDER BY recno;
GO

-- 2. 設定座標（把 recno 和座標換成你要的值）
--
--    第 1、2 堂（電腦用假 GPS）：
--      座標填 frontend/.env.development 裡的假座標 23.993600, 121.601200
--
--    第 4 堂（手機真的 GPS）：
--      手機打開 Google 地圖 → 長按目前位置 → 上方會出現座標，例如 23.97xxxx, 121.60xxxx
UPDATE dbo.Hcare_object
SET decLatitude  = 23.993600,
    decLongitude = 121.601200
WHERE recno = N'請填個案案號';
GO
