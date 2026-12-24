-- Dành cho kho demo. Tạo tồn ban đầu cho nguyên liệu mới và tách 1 thùng Tiger thành 24 lon.
-- Định lượng mẫu cho M001–M029, sau Add_Dish_Recipes.sql và dữ liệu thực đơn.
-- Giữ nguyên toàn bộ công thức của món đã cấu hình. Không đổi trạng thái bán.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_ID() <= 4 OR OBJECT_ID('dbo.DINHLUONG_MONAN','U') IS NULL
    THROW 51000, N'Chọn database đã có bảng định lượng.', 1;

DECLARE @NL TABLE (MaNL varchar(10) PRIMARY KEY, TenNL nvarchar(100), DonVi nvarchar(30), TonMoi decimal(18,2));
-- NL01–NL05 đã có trong dữ liệu ban đầu, luôn dùng số dư thực tế.
INSERT @NL VALUES
    ('NL01', N'Thịt Bò Mỹ Ba Chỉ', N'kg', NULL),
    ('NL02', N'Mực Lá Tươi Phú Quốc', N'kg', NULL),
    ('NL03', N'Tôm Sú Biển Loại 1', N'kg', NULL),
    ('NL04', N'Bia Tiger Bạc 24 lon/thùng', N'Thùng', NULL),
    ('NL05', N'Nước Cốt Lẩu Thái Đậm Đà', N'Lít', NULL),
    ('NL06', N'Đậu phộng', N'kg', 3),
    ('NL07', N'Chả ram tôm đất', N'Cái', 200),
    ('NL08', N'Sụn gà', N'kg', 6),
    ('NL09', N'Bia Tiger Bạc 330 ml', N'Lon', 0),
    ('NL10', N'Nước Suối Aquafina 500 ml', N'Chai', 24),
    ('NL11', N'Khoai tây', N'kg', 10),
    ('NL12', N'Đậu hũ', N'Miếng', 60),
    ('NL13', N'Xoài xanh', N'kg', 5),
    ('NL14', N'Tôm khô', N'kg', 1),
    ('NL15', N'Chân gà', N'kg', 10),
    ('NL16', N'Ba rọi heo', N'kg', 7),
    ('NL17', N'Thịt ếch', N'kg', 8),
    ('NL18', N'Bạch tuộc', N'kg', 6),
    ('NL19', N'Bún tươi', N'kg', 10),
    ('NL20', N'Mì', N'Gói', 80),
    ('NL21', N'Gạo', N'kg', 3),
    ('NL22', N'Trứng gà', N'Quả', 40),
    ('NL23', N'7UP', N'Lon', 24),
    ('NL24', N'Coca-Cola', N'Lon', 24),
    ('NL25', N'Coca-Cola Zero Sugar', N'Lon', 24),
    ('NL26', N'Pepsi', N'Lon', 24),
    ('NL27', N'Pepsi Không Calo Vị Chanh', N'Lon', 24),
    ('NL28', N'Sting Dâu', N'Lon', 24),
    ('NL29', N'Soju 360 ml', N'Chai', 24),
    ('NL30', N'Nấm ăn lẩu', N'kg', 3),
    ('NL31', N'Thăn bò', N'kg', 5);

DECLARE @CT TABLE (MaMon varchar(10), TenMon nvarchar(100), DonVi nvarchar(30),
                   MaNL varchar(10), Luong decimal(12,2) CHECK (Luong > 0), PRIMARY KEY (MaMon, MaNL));
INSERT @CT VALUES
    ('M001', N'Đậu Phộng Rang Tỏi Ớt', N'Dĩa', 'NL06', 0.15),
    ('M002', N'Chả Ram Tôm Đất', N'Phần', 'NL07', 10),
    ('M003', N'Bò Nướng Sa Tế', N'Phần', 'NL01', 0.30),
    ('M004', N'Sụn Gà Chiên Nước Mắm', N'Dĩa', 'NL08', 0.30),
    ('M005', N'Lẩu Thái Hải Sản', N'Nồi', 'NL03', 0.25),
    ('M005', N'Lẩu Thái Hải Sản', N'Nồi', 'NL02', 0.20),
    ('M005', N'Lẩu Thái Hải Sản', N'Nồi', 'NL01', 0.15),
    ('M005', N'Lẩu Thái Hải Sản', N'Nồi', 'NL30', 0.15),
    ('M005', N'Lẩu Thái Hải Sản', N'Nồi', 'NL05', 0.25),
    ('M006', N'Bia Tiger Bạc', N'Lon', 'NL09', 1),
    ('M007', N'Nước Suối Aquafina', N'Chai', 'NL10', 1),
    ('M008', N'Khoai Tây Lắc Phô Mai', N'Dĩa', 'NL11', 0.30),
    ('M009', N'Đậu Hũ Chiên Giòn', N'Dĩa', 'NL12', 3),
    ('M010', N'Gỏi Xoài Tôm Khô', N'Dĩa', 'NL13', 0.25),
    ('M010', N'Gỏi Xoài Tôm Khô', N'Dĩa', 'NL14', 0.05),
    ('M011', N'Gỏi Bò Bóp Thấu', N'Dĩa', 'NL01', 0.20),
    ('M012', N'Chân Gà Nướng Muối Ớt', N'Phần', 'NL15', 0.50),
    ('M013', N'Ba Rọi Nướng Mật Ong', N'Phần', 'NL16', 0.35),
    ('M014', N'Ếch Xào Sả Ớt', N'Dĩa', 'NL17', 0.40),
    ('M015', N'Tôm Nướng Muối Ớt', N'Phần', 'NL03', 0.50),
    ('M016', N'Mực Chiên Giòn', N'Dĩa', 'NL02', 0.30),
    ('M017', N'Bạch Tuộc Nướng Sa Tế', N'Phần', 'NL18', 0.30),
    ('M018', N'Lẩu Bò Nhúng Mẻ', N'Nồi', 'NL01', 0.50),
    ('M018', N'Lẩu Bò Nhúng Mẻ', N'Nồi', 'NL19', 0.50),
    ('M019', N'Mì Xào Hải Sản', N'Dĩa', 'NL03', 0.15),
    ('M019', N'Mì Xào Hải Sản', N'Dĩa', 'NL02', 0.10),
    ('M019', N'Mì Xào Hải Sản', N'Dĩa', 'NL20', 2),
    ('M020', N'Mì Xào Bò', N'Dĩa', 'NL01', 0.15),
    ('M020', N'Mì Xào Bò', N'Dĩa', 'NL20', 2),
    ('M021', N'Cơm Chiên Hải Sản', N'Dĩa', 'NL21', 0.15),
    ('M021', N'Cơm Chiên Hải Sản', N'Dĩa', 'NL03', 0.10),
    ('M021', N'Cơm Chiên Hải Sản', N'Dĩa', 'NL02', 0.10),
    ('M021', N'Cơm Chiên Hải Sản', N'Dĩa', 'NL22', 2),
    ('M022', N'Bò Lúc Lắc Khoai Tây', N'Phần', 'NL31', 0.25),
    ('M022', N'Bò Lúc Lắc Khoai Tây', N'Phần', 'NL11', 0.20),
    ('M023', N'7UP', N'Lon', 'NL23', 1),
    ('M024', N'Coca-Cola', N'Lon', 'NL24', 1),
    ('M025', N'Coca-Cola Zero Sugar', N'Lon', 'NL25', 1),
    ('M026', N'Pepsi', N'Lon', 'NL26', 1),
    ('M027', N'Pepsi Không Calo Vị Chanh', N'Lon', 'NL27', 1),
    ('M028', N'Sting Dâu', N'Lon', 'NL28', 1),
    ('M029', N'Soju', N'Chai', 'NL29', 1);

BEGIN TRY
    BEGIN TRANSACTION;
    IF EXISTS (SELECT 1 FROM @CT c LEFT JOIN dbo.MONAN m WITH (UPDLOCK,HOLDLOCK) ON m.MaMon=c.MaMon
               WHERE m.MonID IS NULL OR m.TenMon<>c.TenMon OR ISNULL(m.DonViTinh,N'')<>c.DonVi)
        THROW 51001, N'Thiếu món hoặc mã, tên, đơn vị món đã đổi. Kiểm tra lại thực đơn.', 1;

    IF EXISTS (SELECT 1 FROM @NL v LEFT JOIN dbo.NGUYENLIEU n WITH (UPDLOCK,HOLDLOCK) ON n.MaNL=v.MaNL
               WHERE (n.NguyenLieuID IS NULL AND v.TonMoi IS NULL) OR n.TenNL<>v.TenNL OR n.DonViTinh<>v.DonVi)
        THROW 51002, N'Nguyên liệu gốc bị thiếu hoặc khác tên, đơn vị. Kiểm tra lại kho.', 1;

    DECLARE @Moi TABLE (MaNL varchar(10) PRIMARY KEY);
    INSERT dbo.NGUYENLIEU (MaNL,TenNL,DonViTinh,SoLuongTon,DinhMucToiThieu,TrangThai)
    OUTPUT inserted.MaNL INTO @Moi
    SELECT v.MaNL,v.TenNL,v.DonVi,v.TonMoi,0,IIF(v.TonMoi=0,N'Hết hàng',N'Đủ tồn kho')
    FROM @NL v WHERE v.TonMoi IS NOT NULL AND NOT EXISTS
        (SELECT 1 FROM dbo.NGUYENLIEU n WHERE n.MaNL=v.MaNL);
    -- Chỉ mở một thùng khi tạo mới mã lon. 1/24 không biểu diễn chính xác với 2 chữ số lẻ.
    IF EXISTS (SELECT 1 FROM @Moi WHERE MaNL='NL09')
    BEGIN
        UPDATE dbo.NGUYENLIEU SET SoLuongTon=SoLuongTon-1,
            TrangThai=CASE WHEN SoLuongTon=1 THEN N'Hết hàng'
                           WHEN SoLuongTon-1<=DinhMucToiThieu THEN N'Cảnh báo hết' ELSE N'Đủ tồn kho' END
        WHERE MaNL='NL04' AND SoLuongTon>=1;
        IF @@ROWCOUNT<>1 THROW 51004, N'Không đủ một thùng Tiger để tách lon.', 1;
        UPDATE dbo.NGUYENLIEU SET SoLuongTon=24,TrangThai=N'Đủ tồn kho' WHERE MaNL='NL09';
    END

    INSERT dbo.DINHLUONG_MONAN (MonID,NguyenLieuID,SoLuongCan)
    SELECT m.MonID,n.NguyenLieuID,c.Luong
    FROM @CT c JOIN dbo.MONAN m ON m.MaMon=c.MaMon JOIN dbo.NGUYENLIEU n ON n.MaNL=c.MaNL
    WHERE NOT EXISTS (SELECT 1 FROM dbo.DINHLUONG_MONAN r WITH (UPDLOCK,HOLDLOCK) WHERE r.MonID=m.MonID);
    DECLARE @SoDong int=@@ROWCOUNT;
    IF EXISTS (SELECT 1 FROM @CT c JOIN dbo.MONAN m ON m.MaMon=c.MaMon
               WHERE NOT EXISTS (SELECT 1 FROM dbo.DINHLUONG_MONAN r WHERE r.MonID=m.MonID))
        THROW 51003, N'Còn món mẫu thiếu định lượng.', 1;
    COMMIT TRANSACTION;
    SELECT COUNT(*) AS NguyenLieuMoi, @SoDong AS DongDinhLuongMoi FROM @Moi;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
