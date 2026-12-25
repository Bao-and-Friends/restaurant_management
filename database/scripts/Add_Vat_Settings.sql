-- Chạy một lần trên database ứng dụng. Chạy lại không ghi đè cấu hình hiện có.
SET XACT_ABORT ON;
IF DB_ID() <= 4 OR OBJECT_ID(N'dbo.HOADON', N'U') IS NULL
    THROW 51000, N'Hãy chọn database nhà hàng.', 1;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.CAUHINH_HETHONG', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CAUHINH_HETHONG
    (
        CauHinhID tinyint NOT NULL CONSTRAINT PK_CAUHINH_HETHONG PRIMARY KEY,
        BatVAT bit NOT NULL,
        ThueSuatVAT decimal(5,2) NOT NULL,
        PhienBan bigint NOT NULL DEFAULT 1,
        CONSTRAINT CK_CAUHINH_HETHONG_ID CHECK (CauHinhID = 1),
        CONSTRAINT CK_CAUHINH_HETHONG_VAT CHECK (ThueSuatVAT > 0 AND ThueSuatVAT <= 100)
    );
    -- Lưu theo đơn vị phần trăm. Mặc định bật 8% cho hóa đơn chưa thanh toán.
    INSERT dbo.CAUHINH_HETHONG (CauHinhID, BatVAT, ThueSuatVAT) VALUES (1, 1, 8.00);
END;
COMMIT TRANSACTION;
