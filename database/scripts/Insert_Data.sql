-- Chọn đúng database trước khi chạy. Mỗi lần chỉ thực hiện một chế độ.
-- DEMO    : Nạp toàn bộ dữ liệu mẫu, cả 29 món và định lượng. Chỉ chạy trên schema trống.
-- MENU    : Chỉ thêm món còn thiếu trong nhóm M008–M029 theo tên, giữ giá và mã hiện có.
-- RECIPES : Chỉ bổ sung kho và định lượng mẫu cho thực đơn chuẩn. Xem phần tách thùng Tiger.
DECLARE @Mode varchar(16) = 'DEMO';

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_ID() <= 4 OR OBJECT_ID(N'dbo.DINHLUONG_MONAN',N'U') IS NULL
    THROW 51200, N'Hãy chọn database đã chạy Create_Table.sql.', 1;
IF @Mode IS NULL OR @Mode NOT IN ('DEMO','MENU','RECIPES')
    THROW 51210, N'Chọn DEMO, MENU hoặc RECIPES.', 1;

-- Danh sách dùng chung cho cả ba chế độ.
DECLARE @Menu TABLE
(
    MaMon varchar(10) PRIMARY KEY,
    TenMon nvarchar(100) NOT NULL UNIQUE,
    DonGia decimal(18,2) NOT NULL,
    DonViTinh nvarchar(30) NOT NULL,
    MoTa nvarchar(500) NOT NULL,
    TenDanhMuc nvarchar(100) NOT NULL
);
INSERT INTO @Menu (MaMon, TenMon, DonGia, DonViTinh, MoTa, TenDanhMuc)
VALUES
    ('M001', N'Đậu Phộng Rang Tỏi Ớt', 35000, N'Dĩa', N'Đậu phộng rang thơm cay giòn', N'Món Khai Vị'),
    ('M002', N'Chả Ram Tôm Đất', 79000, N'Phần', N'Chả ram giòn rụm cuốn rau sống', N'Món Khai Vị'),
    ('M003', N'Bò Nướng Sa Tế', 149000, N'Phần', N'Bò ướp sa tế nướng than hoa', N'Món Nướng - Chiên'),
    ('M004', N'Sụn Gà Chiên Nước Mắm', 119000, N'Dĩa', N'Sụn gà giòn đậm đà', N'Món Nướng - Chiên'),
    ('M005', N'Lẩu Thái Hải Sản', 299000, N'Nồi', N'Lẩu chua cay tôm mực bò nấm', N'Lẩu & Nước Dùng'),
    ('M006', N'Bia Tiger Bạc', 25000, N'Lon', N'Bia Tiger lon 330ml', N'Đồ Uống'),
    ('M007', N'Nước Suối Aquafina', 15000, N'Chai', N'Nước tinh khiết 500ml', N'Đồ Uống'),
    ('M008', N'Khoai Tây Lắc Phô Mai', 59000, N'Dĩa', N'Khoai tây chiên giòn, lắc bột phô mai ngay khi còn nóng.', N'Món Khai Vị'),
    ('M009', N'Đậu Hũ Chiên Giòn', 59000, N'Dĩa', N'Đậu hũ chiên vàng, vỏ giòn ruột mềm, ăn kèm tương ớt.', N'Món Khai Vị'),
    ('M010', N'Gỏi Xoài Tôm Khô', 99000, N'Dĩa', N'Xoài xanh bào sợi trộn tôm khô, rau răm và nước mắm chua ngọt.', N'Món Khai Vị'),
    ('M011', N'Gỏi Bò Bóp Thấu', 119000, N'Dĩa', N'Thịt bò trộn khế chua, chuối chát, hành tây và rau thơm.', N'Món Khai Vị'),
    ('M012', N'Chân Gà Nướng Muối Ớt', 89000, N'Phần', N'Chân gà ướp muối ớt, nướng vàng, chấm muối tắc.', N'Món Nướng - Chiên'),
    ('M013', N'Ba Rọi Nướng Mật Ong', 129000, N'Phần', N'Ba rọi heo ướp mật ong và tỏi, nướng xém cạnh.', N'Món Nướng - Chiên'),
    ('M014', N'Ếch Xào Sả Ớt', 119000, N'Dĩa', N'Thịt ếch xào săn với sả băm, tỏi và ớt tươi.', N'Món Nướng - Chiên'),
    ('M015', N'Tôm Nướng Muối Ớt', 159000, N'Phần', N'Tôm nguyên vỏ ướp muối ớt, nướng trên than hồng.', N'Món Nướng - Chiên'),
    ('M016', N'Mực Chiên Giòn', 149000, N'Dĩa', N'Mực cắt khoanh tẩm bột chiên giòn, ăn kèm sốt chấm.', N'Món Nướng - Chiên'),
    ('M017', N'Bạch Tuộc Nướng Sa Tế', 159000, N'Phần', N'Bạch tuộc ướp sa tế cay, nướng thơm, dùng kèm dưa leo.', N'Món Nướng - Chiên'),
    ('M018', N'Lẩu Bò Nhúng Mẻ', 269000, N'Nồi', N'Nước lẩu chua dịu từ cơm mẻ, dùng với bò thái mỏng, rau và bún.', N'Lẩu & Nước Dùng'),
    ('M019', N'Mì Xào Hải Sản', 99000, N'Dĩa', N'Mì xào tôm, mực và cải thìa, rắc tiêu xay.', N'Món No'),
    ('M020', N'Mì Xào Bò', 89000, N'Dĩa', N'Mì xào thịt bò, hành tây và rau cải với dầu hào.', N'Món No'),
    ('M021', N'Cơm Chiên Hải Sản', 109000, N'Dĩa', N'Cơm chiên tơi với tôm, mực, trứng và rau củ thái hạt lựu.', N'Món No'),
    ('M022', N'Bò Lúc Lắc Khoai Tây', 149000, N'Phần', N'Bò cắt khối áp chảo với ớt chuông, ăn kèm khoai tây chiên.', N'Món No'),
    ('M023', N'7UP', 18000, N'Lon', N'Nước ngọt có ga vị chanh, dùng lạnh.', N'Đồ Uống'),
    ('M024', N'Coca-Cola', 18000, N'Lon', N'Nước ngọt có ga vị cola nguyên bản.', N'Đồ Uống'),
    ('M025', N'Coca-Cola Zero Sugar', 18000, N'Lon', N'Coca-Cola không đường, dùng lạnh.', N'Đồ Uống'),
    ('M026', N'Pepsi', 18000, N'Lon', N'Pepsi vị cola truyền thống, dùng kèm đá.', N'Đồ Uống'),
    ('M027', N'Pepsi Không Calo Vị Chanh', 18000, N'Lon', N'Pepsi không calo với hương chanh, dùng lạnh.', N'Đồ Uống'),
    ('M028', N'Sting Dâu', 20000, N'Lon', N'Nước tăng lực vị dâu, dùng lạnh.', N'Đồ Uống'),
    ('M029', N'Soju', 89000, N'Chai', N'Rượu soju vị truyền thống, chai 360 ml, dùng lạnh.', N'Đồ Uống');

BEGIN TRY
BEGIN TRANSACTION;

IF @Mode = 'DEMO'
BEGIN
    -- Ưu tiên hash BCrypt của phiên SQL, nếu không có thì dùng hash demo có sẵn.
    DECLARE @DemoPasswordHash varchar(255) = COALESCE(
        TRY_CONVERT(varchar(255), SESSION_CONTEXT(N'DemoPasswordHash')),
        '$2b$12$YHdw.of1K39O95qnaUEQFetSYWkjdMy8X.KUa1yxKzdcexmCVLjdu');
    IF @DemoPasswordHash IS NULL OR LEN(@DemoPasswordHash) <> 60
       OR LEFT(@DemoPasswordHash,4) NOT IN ('$2a$','$2b$','$2y$')
        THROW 51201, N'Hãy cung cấp hash BCrypt cho tài khoản demo trong cùng phiên SQL.', 1;

    IF EXISTS (SELECT 1 FROM dbo.NHANVIEN) OR EXISTS (SELECT 1 FROM dbo.BAN)
       OR EXISTS (SELECT 1 FROM dbo.MONAN) OR EXISTS (SELECT 1 FROM dbo.NGUYENLIEU)
       OR EXISTS (SELECT 1 FROM dbo.PHUONGTHUCTHANHTOAN)
        THROW 51202, N'Script seed chỉ dùng cho schema demo còn trống.', 1;

    -- 1. Thêm nhân viên mẫu
    INSERT INTO dbo.NHANVIEN (MaNV, HoTen, NgaySinh, GioiTinh, SoDienThoai, DiaChi, VaiTro, TrangThai)
    VALUES
    ('NV001', N'Trần Quốc Huy', '1995-03-15', N'Nam', '0981234567', N'Hà Nội', N'Quản lý', N'Đang làm'),
    ('NV002', N'Nguyễn Thu Hà', '1998-07-20', N'Nữ', '0972345678', N'Hà Nội', N'Thu ngân', N'Đang làm'),
    ('NV003', N'Lê Hoàng Long', '2001-11-05', N'Nam', '0963456789', N'Hà Nội', N'Phục vụ', N'Đang làm');

    -- Đồng bộ sequence nhân viên sau khi nạp dữ liệu mẫu
    ALTER SEQUENCE dbo.seq_MaNV RESTART WITH 4;

    -- 2. Tài khoản demo dùng chung hash BCrypt đã kiểm tra ở trên.
    INSERT INTO dbo.TAIKHOAN (NhanVienID, TenDangNhap, MatKhau, Email, TrangThai)
    SELECT nv.NhanVienID, v.Username, @DemoPasswordHash, v.Email, N'Hoạt động'
    FROM (VALUES ('NV001','admin','admin@nhau.vn'),
                 ('NV002','thungan','thungan@nhau.vn'),
                 ('NV003','phucvu','phucvu@nhau.vn')) v(MaNV, Username, Email)
    JOIN dbo.NHANVIEN nv ON nv.MaNV=v.MaNV;

    -- 3. Thêm ca làm việc
    INSERT INTO dbo.CA_LAMVIEC (TenCa, GioBatDau, GioKetThuc)
    VALUES
    (N'Ca Sáng', '08:00:00', '16:00:00'),
    (N'Ca Tối', '16:00:00', '23:30:00');

    -- 4. Phân công theo mã nhân viên và tên ca, không dựa vào giá trị IDENTITY.
    INSERT INTO dbo.PHANCONG_CA (NhanVienID, CaID, NgayLam, GioVao)
    SELECT nv.NhanVienID, ca.CaID, CAST(GETDATE() AS date),
           CASE WHEN v.DaVao=1 THEN GETDATE() END
    FROM (VALUES ('NV001',N'Ca Sáng',1), ('NV002',N'Ca Sáng',1), ('NV003',N'Ca Tối',0)) v(MaNV,TenCa,DaVao)
    JOIN dbo.NHANVIEN nv ON nv.MaNV=v.MaNV
    JOIN dbo.CA_LAMVIEC ca ON ca.TenCa=v.TenCa;

    -- 5. Thêm bàn
    INSERT INTO dbo.BAN (MaBan, TenBan, SucChua, TrangThai)
    VALUES
    ('B01', N'Bàn 01', 4, N'Có Khách'),
    ('B02', N'Bàn 02', 4, N'Trống'),
    ('B03', N'Bàn 03', 6, N'Trống'),
    ('B04', N'Bàn 04', 8, N'Đã Đặt'),
    ('VIP01', N'Phòng VIP 1', 12, N'Trống');

    -- Đồng bộ sequence bàn ăn sau khi nạp dữ liệu mẫu
    ALTER SEQUENCE dbo.seq_MaBan RESTART WITH 6;

    -- 6. Thêm khách hàng mẫu
    INSERT INTO dbo.KHACHHANG (HoTen, SoDienThoai, NgaySinh, DiemTichLuy, HangThanhVien)
    VALUES
    (N'Phạm Minh Tuấn', '0912345678', '1992-05-10', 120, N'Thân thiết'),
    (N'Đặng Thị Lan', '0909876543', '1996-11-22', 450, N'VIP');

    -- 7. Thêm đặt bàn mẫu
    INSERT INTO dbo.DATBAN (BanID, KhachHangID, NhanVienID, TenKhachHang, SoDienThoai, SoLuongKhach, ThoiGianDat, TienCoc, TrangThai, GhiChu)
    SELECT b.BanID, kh.KhachHangID, nv.NhanVienID, kh.HoTen, kh.SoDienThoai, 6,
           DATEADD(HOUR, 2, GETDATE()), 200000, N'Chờ nhận', N'Khách đặt tiệc sinh nhật'
    FROM dbo.BAN b CROSS JOIN dbo.KHACHHANG kh CROSS JOIN dbo.NHANVIEN nv
    WHERE b.MaBan='B04' AND kh.SoDienThoai='0912345678' AND nv.MaNV='NV002';

    -- 8. Thêm danh mục món
    INSERT INTO dbo.DANHMUCMON (TenDanhMuc)
    VALUES
    (N'Món Khai Vị'),
    (N'Món Nướng - Chiên'),
    (N'Lẩu & Nước Dùng'),
    (N'Đồ Uống'),
    (N'Món No');

    -- 9. Tạo đủ 29 món với mã khớp định lượng.
    INSERT INTO dbo.MONAN (MaMon, TenMon, DonGia, DonViTinh, MoTa, DanhMucID, TrangThai)
    SELECT v.MaMon,v.TenMon,v.DonGia,v.DonViTinh,v.MoTa,d.DanhMucID,N'Đang bán'
    FROM @Menu v JOIN dbo.DANHMUCMON d ON d.TenDanhMuc=v.TenDanhMuc;

    -- Đồng bộ sequence món ăn sau khi nạp dữ liệu mẫu
    ALTER SEQUENCE dbo.seq_MaMon RESTART WITH 30;

    -- 10. Thêm khuyến mãi mẫu
    INSERT INTO dbo.KHUYENMAI (MaKM, TenKM, LoaiKM, GiaTri, DieuKienToiThieu, MoTa, SoLuongToiDa, NgayBatDau, NgayKetThuc, TrangThai)
    VALUES
    ('KM10', N'Giảm 10% tổng hóa đơn', N'Phần trăm', 10, 500000, N'Áp dụng cho hóa đơn từ 500.000đ', 100, '2026-01-01', '2026-12-31', N'Đang áp dụng'),
    ('TRUANHAU', N'Giảm 50.000đ giờ vàng trưa', N'Tiền mặt', 50000, 300000, N'Khung giờ 11:00 - 13:00', NULL, '2026-01-01', '2026-12-31', N'Đang áp dụng');

    -- 11. Thêm phương thức thanh toán
    INSERT INTO dbo.PHUONGTHUCTHANHTOAN (TenPTTT, MoTa)
    VALUES
    (N'Tiền mặt', N'Thanh toán trực tiếp tại quầy'),
    (N'Chuyển khoản ngân hàng (VietQR)', N'Quét mã QR ngân hàng'),
    (N'Thẻ tín dụng / Ghi nợ', N'Quẹt thẻ qua máy POS');

    -- 12. Thêm hóa đơn của bàn đang phục vụ.
    INSERT INTO dbo.HOADON (MaHoaDon, BanID, NhanVienID, ThoiGianVao, TrangThai)
    SELECT 'HD0001', b.BanID, nv.NhanVienID, DATEADD(MINUTE,-45,GETDATE()), N'Chưa thanh toán'
    FROM dbo.BAN b CROSS JOIN dbo.NHANVIEN nv
    WHERE b.MaBan='B01' AND nv.MaNV='NV002';

    -- 13. Ghi đơn giá tại thời điểm gọi, tính tổng từ chi tiết.
    INSERT INTO dbo.CHITIET_HOADON (HoaDonID, MonID, SoLuong, DonGia)
    SELECT hd.HoaDonID, m.MonID, v.SoLuong, m.DonGia
    FROM (VALUES ('M001',1),('M003',1),('M004',1),('M006',3),('M007',1)) v(MaMon,SoLuong)
    JOIN dbo.MONAN m ON m.MaMon=v.MaMon
    JOIN dbo.HOADON hd ON hd.MaHoaDon='HD0001';

    UPDATE hd SET TongTienHang=x.Tong, TongThanhToan=x.Tong
    FROM dbo.HOADON hd
    CROSS APPLY (SELECT SUM(ct.SoLuong * ct.DonGia) AS Tong
                 FROM dbo.CHITIET_HOADON ct WHERE ct.HoaDonID=hd.HoaDonID) x
    WHERE hd.MaHoaDon='HD0001';

    -- 14. Thêm nguyên liệu tồn kho mẫu
    INSERT INTO dbo.NGUYENLIEU (MaNL, TenNL, DonViTinh, SoLuongTon, DinhMucToiThieu, TrangThai)
    VALUES
    ('NL01', N'Thịt Bò Mỹ Ba Chỉ', N'kg', 18.5, 5.0, N'Đủ tồn kho'),
    ('NL02', N'Mực Lá Tươi Phú Quốc', N'kg', 3.2, 5.0, N'Cảnh báo hết'),
    ('NL03', N'Tôm Sú Biển Loại 1', N'kg', 12.0, 4.0, N'Đủ tồn kho'),
    ('NL04', N'Bia Tiger Bạc 24 lon/thùng', N'Thùng', 45.0, 10.0, N'Đủ tồn kho'),
    ('NL05', N'Nước Cốt Lẩu Thái Đậm Đà', N'Lít', 8.0, 10.0, N'Cảnh báo hết');
END
ELSE IF @Mode = 'MENU'
BEGIN
    DECLARE @SoDanhMucMoi int, @SoMonMoi int;
    INSERT INTO dbo.DANHMUCMON (TenDanhMuc, TrangThai)
    SELECT DISTINCT v.TenDanhMuc, N'Đang bán'
    FROM @Menu v
    WHERE v.MaMon >= 'M008' AND NOT EXISTS (
        SELECT 1 FROM dbo.DANHMUCMON d WITH (UPDLOCK, HOLDLOCK)
        WHERE d.TenDanhMuc = v.TenDanhMuc
    );
    SET @SoDanhMucMoi = @@ROWCOUNT;

    -- Dùng cùng sequence với DishRepository. Chỉ cấp mã cho các dòng thực sự cần thêm.
    INSERT INTO dbo.MONAN (MaMon, TenMon, DonGia, DonViTinh, MoTa, DanhMucID, TrangThai)
    SELECT 'M' + FORMAT(NEXT VALUE FOR dbo.seq_MaMon OVER (ORDER BY v.MaMon), '000'),
           v.TenMon, v.DonGia, v.DonViTinh, v.MoTa, d.DanhMucID, N'Đang bán'
    FROM @Menu v
    JOIN dbo.DANHMUCMON d ON d.TenDanhMuc = v.TenDanhMuc
    WHERE v.MaMon >= 'M008' AND NOT EXISTS (
        SELECT 1 FROM dbo.MONAN m WITH (UPDLOCK, HOLDLOCK)
        WHERE m.TenMon = v.TenMon
    );
    SET @SoMonMoi = @@ROWCOUNT;
END;

IF @Mode IN ('DEMO','RECIPES')
BEGIN
    -- 15. Kho và định lượng theo mã món. Giữ công thức đã cấu hình.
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

    DECLARE @CT TABLE (MaMon varchar(10), MaNL varchar(10), Luong decimal(12,2) CHECK (Luong > 0),
                       PRIMARY KEY (MaMon, MaNL));
    INSERT @CT VALUES
        ('M001', 'NL06', 0.15),
        ('M002', 'NL07', 10),
        ('M003', 'NL01', 0.30),
        ('M004', 'NL08', 0.30),
        ('M005', 'NL03', 0.25),
        ('M005', 'NL02', 0.20),
        ('M005', 'NL01', 0.15),
        ('M005', 'NL30', 0.15),
        ('M005', 'NL05', 0.25),
        ('M006', 'NL09', 1),
        ('M007', 'NL10', 1),
        ('M008', 'NL11', 0.30),
        ('M009', 'NL12', 3),
        ('M010', 'NL13', 0.25),
        ('M010', 'NL14', 0.05),
        ('M011', 'NL01', 0.20),
        ('M012', 'NL15', 0.50),
        ('M013', 'NL16', 0.35),
        ('M014', 'NL17', 0.40),
        ('M015', 'NL03', 0.50),
        ('M016', 'NL02', 0.30),
        ('M017', 'NL18', 0.30),
        ('M018', 'NL01', 0.50),
        ('M018', 'NL19', 0.50),
        ('M019', 'NL03', 0.15),
        ('M019', 'NL02', 0.10),
        ('M019', 'NL20', 2),
        ('M020', 'NL01', 0.15),
        ('M020', 'NL20', 2),
        ('M021', 'NL21', 0.15),
        ('M021', 'NL03', 0.10),
        ('M021', 'NL02', 0.10),
        ('M021', 'NL22', 2),
        ('M022', 'NL31', 0.25),
        ('M022', 'NL11', 0.20),
        ('M023', 'NL23', 1),
        ('M024', 'NL24', 1),
        ('M025', 'NL25', 1),
        ('M026', 'NL26', 1),
        ('M027', 'NL27', 1),
        ('M028', 'NL28', 1),
        ('M029', 'NL29', 1);

    IF EXISTS (SELECT 1 FROM @Menu c LEFT JOIN dbo.MONAN m WITH (UPDLOCK,HOLDLOCK) ON m.MaMon=c.MaMon
               WHERE m.MonID IS NULL OR m.TenMon<>c.TenMon OR ISNULL(m.DonViTinh,N'')<>c.DonViTinh)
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
END;

COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

IF @Mode = 'MENU'
    SELECT @SoDanhMucMoi AS SoDanhMucMoi, @SoMonMoi AS SoMonMoi,
           (SELECT COUNT(*) FROM @Menu WHERE MaMon >= 'M008') - @SoMonMoi AS SoMonDaCo;
ELSE
    SELECT COUNT(*) AS NguyenLieuMoi, @SoDong AS DongDinhLuongMoi FROM @Moi;
IF @Mode = 'DEMO'
    SELECT TenDangNhap, TrangThai FROM dbo.TAIKHOAN;
