-- Dữ liệu minh họa cho schema vừa được khởi tạo. Chạy trong database test/demo.
-- Database đã có dữ liệu thì chỉ chạy Add_Menu_Items.sql để bổ sung thực đơn.
-- SESSION_CONTEXT(N'DemoPasswordHash') phải chứa hash BCrypt được tạo riêng cho demo.
USE RestaurantManagement;
GO

--Password: Admin
EXEC sys.sp_set_session_context
    @key = N'DemoPasswordHash',
    @value = N'$2b$12$YHdw.of1K39O95qnaUEQFetSYWkjdMy8X.KUa1yxKzdcexmCVLjdu';
SET XACT_ABORT ON;
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_ID() <= 4
    THROW 51200, N'Hãy chọn database demo.', 1;

DECLARE @DemoPasswordHash varchar(255) = TRY_CONVERT(varchar(255), SESSION_CONTEXT(N'DemoPasswordHash'));
IF @DemoPasswordHash IS NULL OR LEN(@DemoPasswordHash) <> 60
   OR LEFT(@DemoPasswordHash,4) NOT IN ('$2a$','$2b$','$2y$')
    THROW 51201, N'Hãy cung cấp hash BCrypt cho tài khoản demo trong cùng phiên SQL.', 1;

BEGIN TRY
BEGIN TRANSACTION;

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

-- 2. Tài khoản demo dùng hash BCrypt do người chạy cung cấp trong phiên SQL.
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

-- 9. Thêm món ăn theo khóa danh mục đã tạo.
INSERT INTO dbo.MONAN (MaMon, TenMon, DonGia, DonViTinh, MoTa, DanhMucID, TrangThai)
SELECT v.MaMon,v.TenMon,v.DonGia,v.DonViTinh,v.MoTa,d.DanhMucID,N'Đang bán'
FROM (VALUES
    ('M001', N'Đậu Phộng Rang Tỏi Ớt', 35000, N'Dĩa', N'Đậu phộng rang thơm cay giòn', N'Món Khai Vị'),
    ('M002', N'Chả Ram Tôm Đất', 79000, N'Phần', N'Chả ram giòn rụm cuốn rau sống', N'Món Khai Vị'),
    ('M003', N'Bò Nướng Sa Tế', 149000, N'Phần', N'Bò ướp sa tế nướng than hoa', N'Món Nướng - Chiên'),
    ('M004', N'Sụn Gà Chiên Nước Mắm', 119000, N'Dĩa', N'Sụn gà giòn đậm đà', N'Món Nướng - Chiên'),
    ('M005', N'Lẩu Thái Hải Sản', 299000, N'Nồi', N'Lẩu chua cay tôm mực bò nấm', N'Lẩu & Nước Dùng'),
    ('M006', N'Bia Tiger Bạc', 25000, N'Lon', N'Bia Tiger lon 330ml', N'Đồ Uống'),
    ('M007', N'Nước Suối Aquafina', 15000, N'Chai', N'Nước tinh khiết 500ml', N'Đồ Uống'),
    -- M008–M029 cũng có trong Add_Menu_Items.sql dành cho database đã khởi tạo.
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
    ('M029', N'Soju', 89000, N'Chai', N'Rượu soju vị truyền thống, chai 360 ml, dùng lạnh.', N'Đồ Uống')
) v(MaMon, TenMon, DonGia, DonViTinh, MoTa, TenDanhMuc)
JOIN dbo.DANHMUCMON d ON d.TenDanhMuc=v.TenDanhMuc;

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

COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

SELECT TenDangNhap, TrangThai
FROM dbo.TAIKHOAN;
