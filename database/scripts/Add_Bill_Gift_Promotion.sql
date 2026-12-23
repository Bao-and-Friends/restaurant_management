-- Chạy sau Add_Promotion_Gift.sql trên database hiện tại. Giữ nguyên hóa đơn cũ.
SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.HOADON', N'U') IS NULL OR COL_LENGTH(N'dbo.KHUYENMAI', N'MonTangID') IS NULL
        THROW 50001, N'Thiếu HOADON hoặc chưa cập nhật KHUYENMAI cho món tặng.', 1;

    IF COL_LENGTH(N'dbo.HOADON', N'KhuyenMaiTangID') IS NULL
        ALTER TABLE dbo.HOADON ADD KhuyenMaiTangID int NULL;
    IF OBJECT_ID(N'dbo.FK_HOADON_KHUYENMAITANG', N'F') IS NULL
        EXEC sys.sp_executesql N'ALTER TABLE dbo.HOADON WITH CHECK ADD CONSTRAINT FK_HOADON_KHUYENMAITANG
            FOREIGN KEY (KhuyenMaiTangID) REFERENCES dbo.KHUYENMAI(KhuyenMaiID);';
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK;
    THROW;
END CATCH;
