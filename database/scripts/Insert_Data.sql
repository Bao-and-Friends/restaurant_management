-- 1. Thêm nhân viên mẫu
INSERT INTO NHANVIEN (MaNV, HoTen, NgaySinh, GioiTinh, SoDienThoai, DiaChi, VaiTro, TrangThai)
VALUES 
('NV001', N'Trần Quốc Huy', '1995-03-15', N'Nam', '0981234567', N'Hà Nội', N'Quản lý', N'Đang làm'),
('NV002', N'Nguyễn Thu Hà', '1998-07-20', N'Nữ', '0972345678', N'Hà Nội', N'Thu ngân', N'Đang làm'),
('NV003', N'Lê Hoàng Long', '2001-11-05', N'Nam', '0963456789', N'Hà Nội', N'Phục vụ', N'Đang làm');

-- Đồng bộ sequence nhân viên sau khi nạp dữ liệu mẫu
ALTER SEQUENCE seq_MaNV RESTART WITH 4;

-- 2. Thêm tài khoản mẫu (Mật khẩu '123456' băm bằng BCrypt chuẩn)
INSERT INTO TAIKHOAN (NhanVienID, TenDangNhap, MatKhau, Email, TrangThai)
VALUES 
(1, 'admin', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'admin@nhau.vn', N'Hoạt động'),
(2, 'thungan', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'thungan@nhau.vn', N'Hoạt động'),
(3, 'phucvu', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'phucvu@nhau.vn', N'Hoạt động');

-- 3. Thêm ca làm việc
INSERT INTO CA_LAMVIEC (TenCa, GioBatDau, GioKetThuc)
VALUES 
(N'Ca Sáng', '08:00:00', '16:00:00'),
(N'Ca Tối', '16:00:00', '23:30:00');

-- 4. Thêm phân công ca mẫu cho hôm nay
INSERT INTO PHANCONG_CA (NhanVienID, CaID, NgayLam, GioVao)
VALUES
(1, 1, CAST(GETDATE() AS date), GETDATE()),
(2, 1, CAST(GETDATE() AS date), GETDATE()),
(3, 2, CAST(GETDATE() AS date), NULL);

-- 5. Thêm bàn
INSERT INTO BAN (MaBan, TenBan, SucChua, TrangThai)
VALUES 
('B01', N'Bàn 01', 4, N'Có Khách'),
('B02', N'Bàn 02', 4, N'Trống'),
('B03', N'Bàn 03', 6, N'Trống'),
('B04', N'Bàn 04', 8, N'Đã Đặt'),
('VIP01', N'Phòng VIP 1', 12, N'Trống');

-- Đồng bộ sequence bàn ăn sau khi nạp dữ liệu mẫu
ALTER SEQUENCE seq_MaBan RESTART WITH 6;

-- 6. Thêm khách hàng mẫu
INSERT INTO KHACHHANG (HoTen, SoDienThoai, NgaySinh, DiemTichLuy, HangThanhVien)
VALUES
(N'Phạm Minh Tuấn', '0912345678', '1992-05-10', 120, N'Thân thiết'),
(N'Đặng Thị Lan', '0909876543', '1996-11-22', 450, N'VIP');

-- 7. Thêm đặt bàn mẫu
INSERT INTO DATBAN (BanID, KhachHangID, NhanVienID, TenKhachHang, SoDienThoai, SoLuongKhach, ThoiGianDat, TienCoc, TrangThai, GhiChu)
VALUES
(4, 1, 2, N'Phạm Minh Tuấn', '0912345678', 6, DATEADD(HOUR, 2, GETDATE()), 200000, N'Chờ nhận', N'Khách đặt tiệc sinh nhật');

-- 8. Thêm danh mục món
INSERT INTO DANHMUCMON (TenDanhMuc)
VALUES 
(N'Món Khai Vị'),
(N'Món Nướng - Chiên'),
(N'Lẩu & Nước Dùng'),
(N'Đồ Uống');

-- 9. Thêm món ăn
INSERT INTO MONAN (MaMon, TenMon, DonGia, DonViTinh, MoTa, DanhMucID, TrangThai)
VALUES 
('M001', N'Đậu Phộng Rang Tỏi Ớt', 35000, N'Dĩa', N'Đậu phộng rang thơm cay giòn', 1, N'Đang bán'),
('M002', N'Chả Ram Tôm Đất', 79000, N'Phần', N'Chả ram giòn rụm cuốn rau sống', 1, N'Đang bán'),
('M003', N'Bò Nướng Sa Tế', 149000, N'Phần', N'Bò ướp sa tế nướng than hoa', 2, N'Đang bán'),
('M004', N'Sụn Gà Chiên Nước Mắm', 119000, N'Dĩa', N'Sụn gà giòn đậm đà', 2, N'Đang bán'),
('M005', N'Lẩu Thái Hải Sản', 299000, N'Nồi', N'Lẩu chua cay tôm mực bò nấm', 3, N'Đang bán'),
('M006', N'Bia Tiger Bạc', 25000, N'Lon', N'Bia Tiger lon 330ml', 4, N'Đang bán'),
('M007', N'Nước Suối Aquafina', 15000, N'Chai', N'Nước tinh khiết 500ml', 4, N'Đang bán');

-- Đồng bộ sequence món ăn sau khi nạp dữ liệu mẫu
ALTER SEQUENCE seq_MaMon RESTART WITH 8;

-- 10. Thêm khuyến mãi mẫu
INSERT INTO KHUYENMAI (MaKM, TenKM, LoaiKM, GiaTri, DieuKienToiThieu, MoTa, SoLuongToiDa, NgayBatDau, NgayKetThuc, TrangThai)
VALUES
('KM10', N'Giảm 10% tổng hóa đơn', N'Phần trăm', 10, 500000, N'Áp dụng cho hóa đơn từ 500.000đ', 100, '2026-01-01', '2026-12-31', N'Đang áp dụng'),
('TRUANHAU', N'Giảm 50.000đ giờ vàng trưa', N'Tiền mặt', 50000, 300000, N'Khung giờ 11:00 - 13:00', NULL, '2026-01-01', '2026-12-31', N'Đang áp dụng');

-- 11. Thêm phương thức thanh toán
INSERT INTO PHUONGTHUCTHANHTOAN (TenPTTT, MoTa)
VALUES 
(N'Tiền mặt', N'Thanh toán trực tiếp tại quầy'),
(N'Chuyển khoản ngân hàng (VietQR)', N'Quét mã QR ngân hàng'),
(N'Thẻ tín dụng / Ghi nợ', N'Quẹt thẻ qua máy POS');

-- 12. Thêm hóa đơn mẫu (Bàn 1 đang có khách)
INSERT INTO HOADON (MaHoaDon, BanID, NhanVienID, ThoiGianVao, TongTienHang, TongThanhToan, TrangThai)
VALUES 
('HD0001', 1, 2, DATEADD(MINUTE, -45, GETDATE()), 393000, 393000, N'Chưa thanh toán');

-- 13. Thêm chi tiết món của hóa đơn 1
INSERT INTO CHITIET_HOADON (HoaDonID, MonID, SoLuong, DonGia, TrangThaiMon)
VALUES 
(1, 1, 1, 35000, N'Đã phục vụ'),
(1, 3, 1, 149000, N'Đã phục vụ'),
(1, 4, 1, 119000, N'Đã phục vụ'),
(1, 6, 3, 25000, N'Đã phục vụ'),
(1, 7, 1, 15000, N'Đã phục vụ');

-- 14. Thêm nguyên liệu tồn kho mẫu
INSERT INTO NGUYENLIEU (MaNL, TenNL, DonViTinh, SoLuongTon, DinhMucToiThieu, TrangThai)
VALUES
('NL01', N'Thịt Bò Mỹ Ba Chỉ', N'kg', 18.5, 5.0, N'Đủ tồn kho'),
('NL02', N'Mực Lá Tươi Phú Quốc', N'kg', 3.2, 5.0, N'Cảnh báo hết'),
('NL03', N'Tôm Sú Biển Loại 1', N'kg', 12.0, 4.0, N'Đủ tồn kho'),
('NL04', N'Bia Tiger Bạc 24 lon/thùng', N'Thùng', 45.0, 10.0, N'Đủ tồn kho'),
('NL05', N'Nước Cốt Lẩu Thái Đậm Đà', N'Lít', 8.0, 10.0, N'Cảnh báo hết');
