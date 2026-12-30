-- CẢNH BÁO: Xóa các bảng và dữ liệu của ứng dụng, không xóa database.
-- Chỉ dùng khi chủ động làm lại từ đầu. Điền đúng tên database để xác nhận.
DECLARE @ConfirmDatabase sysname = N'';
IF DB_ID() <= 4 OR NULLIF(@ConfirmDatabase, N'') IS NULL OR @ConfirmDatabase <> DB_NAME()
    THROW 51400, N'Chưa xác nhận đúng database cần xóa bảng.', 1;

SET XACT_ABORT ON;
BEGIN TRY
BEGIN TRANSACTION;

-- 1. Xóa tin nhắn nội bộ và quản lý kho
DROP TABLE IF EXISTS dbo.CAUHINH_HETHONG;
DROP TABLE IF EXISTS dbo.TINNHAN;
DROP TABLE IF EXISTS dbo.CHITIET_NHAPKHO;
DROP TABLE IF EXISTS dbo.PHIEUNHAP_KHO;
DROP TABLE IF EXISTS dbo.BIENDONG_KHO;
DROP TABLE IF EXISTS dbo.DINHLUONG_MONAN;
DROP TABLE IF EXISTS dbo.NGUYENLIEU;

-- 2. Xóa các bảng tầng giao dịch, thanh toán, nhật ký
DROP TABLE IF EXISTS dbo.NHATKY_HOATDONG;
DROP TABLE IF EXISTS dbo.THANHTOAN;
DROP TABLE IF EXISTS dbo.PHUONGTHUCTHANHTOAN;
DROP TABLE IF EXISTS dbo.THONGBAO_DADOC;
DROP TABLE IF EXISTS dbo.LICHSU_DIEUCHINH;

-- 3. Xóa chi tiết hóa đơn và hóa đơn
DROP TABLE IF EXISTS dbo.CHITIET_HOADON;
DROP TABLE IF EXISTS dbo.DON_MANGVE;
DROP TABLE IF EXISTS dbo.HOADON;

-- Database nâng cấp từ main còn giữ hai bảng cũ tham chiếu MONAN và BAN.
DROP TABLE IF EXISTS dbo.CHITIET_GOIMON;
DROP TABLE IF EXISTS dbo.PHIENPHUCVU;

-- 4. Xóa khuyến mãi, món ăn và danh mục món
DROP TABLE IF EXISTS dbo.KHUYENMAI;
DROP TABLE IF EXISTS dbo.MONAN;
DROP TABLE IF EXISTS dbo.DANHMUCMON;

-- 5. Xóa đặt bàn, khách hàng và bàn ăn
DROP TABLE IF EXISTS dbo.DATBAN;
DROP TABLE IF EXISTS dbo.KHACHHANG;
DROP TABLE IF EXISTS dbo.BAN;

-- 6. Xóa phân công ca và ca làm việc
DROP TABLE IF EXISTS dbo.PHANCONG_CA;
DROP TABLE IF EXISTS dbo.CA_LAMVIEC;

-- 7. Xóa tài khoản và nhân viên
DROP TABLE IF EXISTS dbo.REFRESH_TOKENS;
DROP TABLE IF EXISTS dbo.TAIKHOAN;
DROP TABLE IF EXISTS dbo.NHANVIEN;

-- 8. Xóa sequence sinh mã nhân viên, mã bàn và mã món (nếu có)
DROP SEQUENCE IF EXISTS dbo.seq_MaNV;
DROP SEQUENCE IF EXISTS dbo.seq_MaBan;
DROP SEQUENCE IF EXISTS dbo.seq_MaMon;

COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

PRINT N'Đã xóa các bảng và sequence của ứng dụng.';
