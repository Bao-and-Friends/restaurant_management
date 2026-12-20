-- Bổ sung 15 món ăn và 7 đồ uống vào thực đơn hiện có.
-- Chạy riêng trên RestaurantManagement. Không chạy lại Insert_Data.sql.
-- Đối chiếu theo tên, giữ nguyên giá, trạng thái và mã của những món đã có.
SET XACT_ABORT ON;
SET NOCOUNT ON;

IF DB_NAME() <> N'RestaurantManagement'
    THROW 51210, N'Hãy chọn database RestaurantManagement trước khi bổ sung thực đơn.', 1;

DECLARE @Menu TABLE
(
    STT int PRIMARY KEY,
    TenMon nvarchar(100) NOT NULL UNIQUE,
    DonGia decimal(18,2) NOT NULL,
    DonViTinh nvarchar(30) NOT NULL,
    MoTa nvarchar(500) NOT NULL,
    TenDanhMuc nvarchar(100) NOT NULL
);

-- Cùng dữ liệu với M008–M029 của Insert_Data.sql. STT chỉ quyết định thứ tự cấp mã.
INSERT INTO @Menu (STT, TenMon, DonGia, DonViTinh, MoTa, TenDanhMuc)
VALUES
    (1, N'Khoai Tây Lắc Phô Mai', 59000, N'Dĩa', N'Khoai tây chiên giòn, lắc bột phô mai ngay khi còn nóng.', N'Món Khai Vị'),
    (2, N'Đậu Hũ Chiên Giòn', 59000, N'Dĩa', N'Đậu hũ chiên vàng, vỏ giòn ruột mềm, ăn kèm tương ớt.', N'Món Khai Vị'),
    (3, N'Gỏi Xoài Tôm Khô', 99000, N'Dĩa', N'Xoài xanh bào sợi trộn tôm khô, rau răm và nước mắm chua ngọt.', N'Món Khai Vị'),
    (4, N'Gỏi Bò Bóp Thấu', 119000, N'Dĩa', N'Thịt bò trộn khế chua, chuối chát, hành tây và rau thơm.', N'Món Khai Vị'),
    (5, N'Chân Gà Nướng Muối Ớt', 89000, N'Phần', N'Chân gà ướp muối ớt, nướng vàng, chấm muối tắc.', N'Món Nướng - Chiên'),
    (6, N'Ba Rọi Nướng Mật Ong', 129000, N'Phần', N'Ba rọi heo ướp mật ong và tỏi, nướng xém cạnh.', N'Món Nướng - Chiên'),
    (7, N'Ếch Xào Sả Ớt', 119000, N'Dĩa', N'Thịt ếch xào săn với sả băm, tỏi và ớt tươi.', N'Món Nướng - Chiên'),
    (8, N'Tôm Nướng Muối Ớt', 159000, N'Phần', N'Tôm nguyên vỏ ướp muối ớt, nướng trên than hồng.', N'Món Nướng - Chiên'),
    (9, N'Mực Chiên Giòn', 149000, N'Dĩa', N'Mực cắt khoanh tẩm bột chiên giòn, ăn kèm sốt chấm.', N'Món Nướng - Chiên'),
    (10, N'Bạch Tuộc Nướng Sa Tế', 159000, N'Phần', N'Bạch tuộc ướp sa tế cay, nướng thơm, dùng kèm dưa leo.', N'Món Nướng - Chiên'),
    (11, N'Lẩu Bò Nhúng Mẻ', 269000, N'Nồi', N'Nước lẩu chua dịu từ cơm mẻ, dùng với bò thái mỏng, rau và bún.', N'Lẩu & Nước Dùng'),
    (12, N'Mì Xào Hải Sản', 99000, N'Dĩa', N'Mì xào tôm, mực và cải thìa, rắc tiêu xay.', N'Món No'),
    (13, N'Mì Xào Bò', 89000, N'Dĩa', N'Mì xào thịt bò, hành tây và rau cải với dầu hào.', N'Món No'),
    (14, N'Cơm Chiên Hải Sản', 109000, N'Dĩa', N'Cơm chiên tơi với tôm, mực, trứng và rau củ thái hạt lựu.', N'Món No'),
    (15, N'Bò Lúc Lắc Khoai Tây', 149000, N'Phần', N'Bò cắt khối áp chảo với ớt chuông, ăn kèm khoai tây chiên.', N'Món No'),
    (16, N'7UP', 18000, N'Lon', N'Nước ngọt có ga vị chanh, dùng lạnh.', N'Đồ Uống'),
    (17, N'Coca-Cola', 18000, N'Lon', N'Nước ngọt có ga vị cola nguyên bản.', N'Đồ Uống'),
    (18, N'Coca-Cola Zero Sugar', 18000, N'Lon', N'Coca-Cola không đường, dùng lạnh.', N'Đồ Uống'),
    (19, N'Pepsi', 18000, N'Lon', N'Pepsi vị cola truyền thống, dùng kèm đá.', N'Đồ Uống'),
    (20, N'Pepsi Không Calo Vị Chanh', 18000, N'Lon', N'Pepsi không calo với hương chanh, dùng lạnh.', N'Đồ Uống'),
    (21, N'Sting Dâu', 20000, N'Lon', N'Nước tăng lực vị dâu, dùng lạnh.', N'Đồ Uống'),
    (22, N'Soju', 89000, N'Chai', N'Rượu soju vị truyền thống, chai 360 ml, dùng lạnh.', N'Đồ Uống');

DECLARE @SoDanhMucMoi int, @SoMonMoi int;

BEGIN TRY
    BEGIN TRANSACTION;

    INSERT INTO dbo.DANHMUCMON (TenDanhMuc, TrangThai)
    SELECT DISTINCT v.TenDanhMuc, N'Đang bán'
    FROM @Menu v
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.DANHMUCMON d WITH (UPDLOCK, HOLDLOCK)
        WHERE d.TenDanhMuc = v.TenDanhMuc
    );
    SET @SoDanhMucMoi = @@ROWCOUNT;

    -- Dùng cùng sequence với DishRepository. Chỉ cấp mã cho các dòng thực sự cần thêm.
    INSERT INTO dbo.MONAN (MaMon, TenMon, DonGia, DonViTinh, MoTa, DanhMucID, TrangThai)
    SELECT 'M' + FORMAT(NEXT VALUE FOR dbo.seq_MaMon OVER (ORDER BY v.STT), '000'),
           v.TenMon, v.DonGia, v.DonViTinh, v.MoTa, d.DanhMucID, N'Đang bán'
    FROM @Menu v
    JOIN dbo.DANHMUCMON d ON d.TenDanhMuc = v.TenDanhMuc
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.MONAN m WITH (UPDLOCK, HOLDLOCK)
        WHERE m.TenMon = v.TenMon
    );
    SET @SoMonMoi = @@ROWCOUNT;

    COMMIT TRANSACTION;
    SELECT @SoDanhMucMoi AS SoDanhMucMoi, @SoMonMoi AS SoMonMoi,
           (SELECT COUNT(*) FROM @Menu) - @SoMonMoi AS SoMonDaCo;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
