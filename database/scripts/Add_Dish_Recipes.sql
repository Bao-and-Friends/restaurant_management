-- Chạy trên database hiện tại. Không gán công thức hoặc điều chỉnh số dư cũ.
SET XACT_ABORT ON;
BEGIN TRY
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.DINHLUONG_MONAN', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DINHLUONG_MONAN (
        MonID int NOT NULL REFERENCES dbo.MONAN(MonID),
        NguyenLieuID int NOT NULL REFERENCES dbo.NGUYENLIEU(NguyenLieuID),
        SoLuongCan decimal(12,2) NOT NULL CHECK (SoLuongCan > 0),
        CONSTRAINT PK_DINHLUONG_MONAN PRIMARY KEY (MonID, NguyenLieuID)
    );
END;

IF OBJECT_ID(N'dbo.BIENDONG_KHO', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BIENDONG_KHO (
        BienDongID bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
        MaLan uniqueidentifier NOT NULL,
        ThoiGian datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
        NguyenLieuID int NOT NULL REFERENCES dbo.NGUYENLIEU(NguyenLieuID),
        HoaDonID int NULL REFERENCES dbo.HOADON(HoaDonID),
        ChiTietID int NULL REFERENCES dbo.CHITIET_HOADON(ChiTietID) ON DELETE SET NULL,
        MonID int NULL REFERENCES dbo.MONAN(MonID),
        ThayDoi decimal(18,2) NOT NULL CHECK (ThayDoi <> 0),
        -- Khoảng (TuPhan, DenPhan] còn có thể hoàn. ThayDoi luôn giữ nguyên.
        DinhLuong decimal(12,2) NULL,
        TuPhan int NULL,
        DenPhan int NULL,
        CONSTRAINT CK_BIENDONG_KHO_PHAN CHECK (
            (ThayDoi > 0 AND DinhLuong IS NULL AND TuPhan IS NULL AND DenPhan IS NULL)
            OR (ThayDoi < 0 AND DinhLuong IS NOT NULL AND DinhLuong > 0
                AND TuPhan IS NOT NULL AND DenPhan IS NOT NULL AND TuPhan >= 0 AND DenPhan >= TuPhan))
    );
    CREATE INDEX IX_BIENDONG_KHO_CHITIET ON dbo.BIENDONG_KHO(ChiTietID, DenPhan);
    CREATE INDEX IX_BIENDONG_KHO_LAN ON dbo.BIENDONG_KHO(MaLan, NguyenLieuID) INCLUDE (ThayDoi);
END;
COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
