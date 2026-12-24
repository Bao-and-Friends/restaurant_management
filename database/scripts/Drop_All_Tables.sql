-- ========================================================
-- SCRIPT XÓA TOÀN BỘ CÁC BẢNG CŨ (DROP TABLES)
-- Thứ tự: Xóa từ bảng con (chứa khóa ngoại) lên bảng cha
-- ========================================================

-- 1. Xóa tin nhắn nội bộ và quản lý kho
DROP TABLE IF EXISTS TINNHAN;
DROP TABLE IF EXISTS CHITIET_NHAPKHO;
DROP TABLE IF EXISTS PHIEUNHAP_KHO;
DROP TABLE IF EXISTS BIENDONG_KHO;
DROP TABLE IF EXISTS DINHLUONG_MONAN;
DROP TABLE IF EXISTS NGUYENLIEU;

-- 2. Xóa các bảng tầng giao dịch, thanh toán, nhật ký
DROP TABLE IF EXISTS NHATKY_HOATDONG;
DROP TABLE IF EXISTS THANHTOAN;
DROP TABLE IF EXISTS PHUONGTHUCTHANHTOAN;
DROP TABLE IF EXISTS LICHSU_DIEUCHINH;

-- 3. Xóa chi tiết hóa đơn và hóa đơn
DROP TABLE IF EXISTS CHITIET_HOADON;
DROP TABLE IF EXISTS HOADON;

-- 4. Xóa khuyến mãi, món ăn và danh mục món
DROP TABLE IF EXISTS KHUYENMAI;
DROP TABLE IF EXISTS MONAN;
DROP TABLE IF EXISTS DANHMUCMON;

-- 5. Xóa đặt bàn, khách hàng và bàn ăn
DROP TABLE IF EXISTS DATBAN;
DROP TABLE IF EXISTS KHACHHANG;
DROP TABLE IF EXISTS BAN;

-- 6. Xóa phân công ca và ca làm việc
DROP TABLE IF EXISTS PHANCONG_CA;
DROP TABLE IF EXISTS CA_LAMVIEC;

-- 7. Xóa tài khoản và nhân viên
DROP TABLE IF EXISTS TAIKHOAN;
DROP TABLE IF EXISTS NHANVIEN;

-- 8. Xóa sequence sinh mã nhân viên, mã bàn và mã món (nếu có)
DROP SEQUENCE IF EXISTS seq_MaNV;
DROP SEQUENCE IF EXISTS seq_MaBan;
DROP SEQUENCE IF EXISTS seq_MaMon;

PRINT N'>>> ĐÃ XÓA TOÀN BỘ CÁC BẢNG CŨ THÀNH CÔNG!';
