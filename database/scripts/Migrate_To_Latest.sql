-- Nâng cấp schema main/Add_features cũ hoặc bản đã khởi tạo một phần.
-- Chọn đúng database, xác nhận bảo trì và tạo bản sao lưu trước khi chạy.
-- Với hóa đơn/phiên cũ thiếu người phụ trách, khai báo LegacyNhanVienID
-- qua SESSION_CONTEXT trong cùng kết nối, dựa trên quyết định nghiệp vụ.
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
    THROW 51100, N'Hãy chọn database của dự án.', 1;

DECLARE @LegacyNhanVienID int = TRY_CONVERT(int, SESSION_CONTEXT(N'LegacyNhanVienID'));

BEGIN TRY
BEGIN TRANSACTION;

IF EXISTS (
    SELECT 1
    FROM (VALUES (N'NHANVIEN'), (N'TAIKHOAN'), (N'CA_LAMVIEC'), (N'PHANCONG_CA'),
                 (N'BAN'), (N'DANHMUCMON'), (N'MONAN')) b(TableName)
    WHERE OBJECT_ID(N'dbo.' + b.TableName, N'U') IS NULL
)
    THROW 51101, N'Thiếu bảng cốt lõi. Dùng Create_Table.sql cho database trống.', 1;

IF @LegacyNhanVienID IS NOT NULL AND NOT EXISTS
    (SELECT 1 FROM dbo.NHANVIEN WHERE NhanVienID = @LegacyNhanVienID)
    THROW 51102, N'LegacyNhanVienID phải trỏ đến nhân viên hợp lệ.', 1;

-- Tài khoản mới dùng Email. Giữ MaTaiKhoan và mã cũ nếu database còn cột này.
IF COL_LENGTH(N'dbo.TAIKHOAN', N'Email') IS NULL
    ALTER TABLE dbo.TAIKHOAN ADD Email varchar(255) NULL;

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.TAIKHOAN')
           AND name=N'MaTaiKhoan' AND is_nullable=0)
BEGIN
    IF OBJECT_ID(N'dbo.UQ_TAIKHOAN_MATAIKHOAN', N'UQ') IS NOT NULL
        ALTER TABLE dbo.TAIKHOAN DROP CONSTRAINT UQ_TAIKHOAN_MATAIKHOAN;
    EXEC sys.sp_executesql N'ALTER TABLE dbo.TAIKHOAN ALTER COLUMN MaTaiKhoan varchar(10) NULL;';
END;
IF COL_LENGTH(N'dbo.TAIKHOAN', N'MaTaiKhoan') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TAIKHOAN') AND name=N'UQ_TAIKHOAN_MATAIKHOAN')
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UQ_TAIKHOAN_MATAIKHOAN ON dbo.TAIKHOAN(MaTaiKhoan) WHERE MaTaiKhoan IS NOT NULL;';

IF COL_LENGTH(N'dbo.NHANVIEN', N'TrangThai') IS NULL
    ALTER TABLE dbo.NHANVIEN ADD TrangThai nvarchar(30) NULL;
IF COL_LENGTH(N'dbo.DANHMUCMON', N'TrangThai') IS NULL
    ALTER TABLE dbo.DANHMUCMON ADD TrangThai nvarchar(30) NULL;

IF OBJECT_ID(N'dbo.KHACHHANG', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.KHACHHANG
(
    KhachHangID int IDENTITY(1,1) NOT NULL,
    HoTen nvarchar(100) NOT NULL,
    SoDienThoai varchar(15) NOT NULL,
    NgaySinh date NULL,
    DiemTichLuy int NOT NULL DEFAULT 0,
    HangThanhVien nvarchar(30) NOT NULL DEFAULT N''Thường'',
    NgayTao datetime NOT NULL DEFAULT GETDATE(),

    CONSTRAINT PK_KHACHHANG PRIMARY KEY (KhachHangID),
    CONSTRAINT UQ_KHACHHANG_SODIENTHOAI UNIQUE (SoDienThoai),
    CONSTRAINT CK_KHACHHANG_DIEM CHECK (DiemTichLuy >= 0)
);';
IF OBJECT_ID(N'dbo.DATBAN', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.DATBAN
(
    DatBanID int IDENTITY(1,1) NOT NULL,
    BanID int NULL,
    KhachHangID int NULL,
    NhanVienID int NULL,
    TenKhachHang nvarchar(100) NOT NULL,
    SoDienThoai varchar(15) NOT NULL,
    SoLuongKhach int NOT NULL,
    ThoiGianDat datetime NOT NULL,
    TienCoc decimal(18, 2) NOT NULL DEFAULT 0,
    TrangThai nvarchar(30) NOT NULL DEFAULT N''Chờ nhận'',
    GhiChu nvarchar(500) NULL,

    CONSTRAINT PK_DATBAN PRIMARY KEY (DatBanID),
    CONSTRAINT FK_DATBAN_BAN FOREIGN KEY (BanID) REFERENCES dbo.BAN(BanID),
    CONSTRAINT FK_DATBAN_KHACHHANG FOREIGN KEY (KhachHangID) REFERENCES dbo.KHACHHANG(KhachHangID),
    CONSTRAINT FK_DATBAN_NHANVIEN FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID),
    CONSTRAINT CK_DATBAN_SOKHACH CHECK (SoLuongKhach > 0),
    CONSTRAINT CK_DATBAN_TIENCOC CHECK (TienCoc >= 0),
    CONSTRAINT CK_DATBAN_TRANGTHAI CHECK (TrangThai IN (N''Chờ nhận'', N''Đã nhận bàn'', N''Đã hủy''))
);';
IF OBJECT_ID(N'dbo.KHUYENMAI', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.KHUYENMAI
(
    KhuyenMaiID int IDENTITY(1,1) NOT NULL,
    MaKM varchar(10) NOT NULL,
    TenKM nvarchar(100) NOT NULL,
    LoaiKM nvarchar(30) NOT NULL,
    GiaTri decimal(18, 2) NOT NULL,
    DieuKienToiThieu decimal(18, 2),
    MoTa nvarchar(500) NULL,
    SoLuongToiDa int NULL,
    DaSuDung int NOT NULL DEFAULT 0,
    NgayBatDau date NOT NULL,
    NgayKetThuc date NOT NULL,
    TrangThai nvarchar(30) NOT NULL DEFAULT N''Đang áp dụng'',

    CONSTRAINT PK_KHUYENMAI PRIMARY KEY (KhuyenMaiID),
    CONSTRAINT UQ_KHUYENMAI_MAKM UNIQUE (MaKM),
    CONSTRAINT CK_KHUYENMAI_LOAIKM CHECK (LoaiKM IN (N''Phần trăm'', N''Tiền mặt'', N''Tặng món'')),
    CONSTRAINT CK_KHUYENMAI_GIATRI CHECK (GiaTri >= 0 AND (LoaiKM <> N''Phần trăm'' OR GiaTri <= 100)),
    CONSTRAINT CK_KHUYENMAI_NGAY CHECK (NgayKetThuc >= NgayBatDau),
    CONSTRAINT CK_KHUYENMAI_SOLUONG CHECK (SoLuongToiDa IS NULL OR SoLuongToiDa >= DaSuDung),
    CONSTRAINT CK_KHUYENMAI_TRANGTHAI CHECK (TrangThai IN (N''Đang áp dụng'', N''Hết hạn'', N''Tạm ngưng''))
);';
IF OBJECT_ID(N'dbo.HOADON', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.HOADON
(
    HoaDonID int IDENTITY(1,1) NOT NULL,
    MaHoaDon varchar(20) NOT NULL,
    BanID int NULL,
    NhanVienID int NOT NULL,
    KhuyenMaiID int NULL,
    KhuyenMaiTangID int NULL,
    KhachHangID int NULL,
    LoaiDon nvarchar(30) NOT NULL DEFAULT N''Tại bàn'',

    ThoiGianVao datetime NOT NULL DEFAULT GETDATE(),
    ThoiGianRa datetime NULL,

    TongTienHang decimal(18, 2) NOT NULL DEFAULT 0,
    PhuThu decimal(18, 2) NOT NULL DEFAULT 0,
    GiamGia decimal(18, 2) NOT NULL DEFAULT 0,
    ThueVAT decimal(18, 2) NOT NULL DEFAULT 0,
    TongThanhToan decimal(18, 2) NOT NULL DEFAULT 0,

    TrangThai nvarchar(30) NOT NULL DEFAULT N''Chưa thanh toán'',
    GhiChu nvarchar(500) NULL,

    CONSTRAINT PK_HOADON PRIMARY KEY (HoaDonID),
    CONSTRAINT UQ_HOADON_MAHOADON UNIQUE (MaHoaDon),
    CONSTRAINT FK_HOADON_BAN FOREIGN KEY (BanID) REFERENCES dbo.BAN(BanID),
    CONSTRAINT FK_HOADON_NHANVIEN FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID),
    CONSTRAINT FK_HOADON_KHUYENMAI FOREIGN KEY (KhuyenMaiID) REFERENCES dbo.KHUYENMAI(KhuyenMaiID),
    CONSTRAINT FK_HOADON_KHUYENMAITANG FOREIGN KEY (KhuyenMaiTangID) REFERENCES dbo.KHUYENMAI(KhuyenMaiID),
    CONSTRAINT FK_HOADON_KHACHHANG FOREIGN KEY (KhachHangID) REFERENCES dbo.KHACHHANG(KhachHangID),
    CONSTRAINT CK_HOADON_LOAIDON CHECK (LoaiDon IN (N''Tại bàn'', N''Mang về'')),
    CONSTRAINT CK_HOADON_LOAIDON_BAN CHECK (
        (LoaiDon = N''Tại bàn'' AND BanID IS NOT NULL) OR
        (LoaiDon = N''Mang về'' AND BanID IS NULL)
    ),
    CONSTRAINT CK_HOADON_TRANGTHAI CHECK (TrangThai IN (N''Chưa thanh toán'', N''Đã thanh toán'', N''Đã hủy'')),
    CONSTRAINT CK_HOADON_TIEN CHECK (TongTienHang >= 0 AND PhuThu >= 0 AND GiamGia >= 0 AND ThueVAT >= 0 AND TongThanhToan >= 0)
);';
IF OBJECT_ID(N'dbo.CHITIET_HOADON', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.CHITIET_HOADON
(
    ChiTietID int IDENTITY(1,1) NOT NULL,
    HoaDonID int NOT NULL,
    MonID int NOT NULL,
    SoLuong int NOT NULL,
    DonGia decimal(18, 2) NOT NULL,
    GhiChu nvarchar(500),
    ThoiGianGoi datetime NOT NULL DEFAULT GETDATE(),

    CONSTRAINT PK_CHITIET_HOADON PRIMARY KEY (ChiTietID),
    CONSTRAINT FK_CHITIET_HOADON_HOADON FOREIGN KEY (HoaDonID) REFERENCES dbo.HOADON(HoaDonID) ON DELETE CASCADE,
    CONSTRAINT FK_CHITIET_HOADON_MONAN FOREIGN KEY (MonID) REFERENCES dbo.MONAN(MonID),
    CONSTRAINT CK_CHITIET_HOADON_SOLUONG CHECK (SoLuong > 0),
    CONSTRAINT CK_CHITIET_HOADON_DONGIA CHECK (DonGia >= 0)
);';
IF OBJECT_ID(N'dbo.LICHSU_DIEUCHINH', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.LICHSU_DIEUCHINH
(
    LichSuID int IDENTITY(1,1) NOT NULL,
    HoaDonID int NOT NULL,
    NhanVienID int NOT NULL,
    ThoiGian datetime DEFAULT GETDATE(),
    HanhDong nvarchar(100) NOT NULL,
    NoiDungCu nvarchar(MAX),
    NoiDungMoi nvarchar(MAX),
    LyDo nvarchar(500),

    CONSTRAINT PK_LICHSU_DIEUCHINH PRIMARY KEY (LichSuID),
    CONSTRAINT FK_LICHSU_DIEUCHINH_HOADON FOREIGN KEY (HoaDonID) REFERENCES dbo.HOADON(HoaDonID),
    CONSTRAINT FK_LICHSU_DIEUCHINH_NHANVIEN FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)
);';
IF OBJECT_ID(N'dbo.PHUONGTHUCTHANHTOAN', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.PHUONGTHUCTHANHTOAN
(
    PhuongThucID int IDENTITY(1,1) NOT NULL,
    TenPTTT nvarchar(100) NOT NULL,
    TrangThai nvarchar(30) NOT NULL DEFAULT N''Hoạt động'',
    MoTa nvarchar(255) NULL,

    CONSTRAINT PK_PHUONGTHUCTHANHTOAN PRIMARY KEY (PhuongThucID),
    CONSTRAINT UQ_PHUONGTHUCTHANHTOAN_TEN UNIQUE (TenPTTT),
    CONSTRAINT CK_PTTT_TRANGTHAI CHECK (TrangThai IN (N''Hoạt động'', N''Ngừng sử dụng''))
);';
IF OBJECT_ID(N'dbo.THANHTOAN', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.THANHTOAN
(
    ThanhToanID int IDENTITY(1,1) NOT NULL,
    HoaDonID int NOT NULL,
    PhuongThucID int NOT NULL,
    PhanCongID int NULL,
    NhanVienID int NOT NULL,
    SoTien decimal(18, 2) NOT NULL,
    TienKhachDua decimal(18, 2),
    TienThua decimal(18, 2),
    MaGiaoDich varchar(100) NULL,
    GhiChu nvarchar(255) NULL,
    ThoiGianThanhToan datetime DEFAULT GETDATE(),
    TrangThai nvarchar(30) NOT NULL DEFAULT N''Thành công'',

    CONSTRAINT PK_THANHTOAN PRIMARY KEY (ThanhToanID),
    CONSTRAINT FK_THANHTOAN_HOADON FOREIGN KEY (HoaDonID) REFERENCES dbo.HOADON(HoaDonID),
    CONSTRAINT FK_THANHTOAN_PHUONGTHUCTHANHTOAN FOREIGN KEY (PhuongThucID) REFERENCES dbo.PHUONGTHUCTHANHTOAN(PhuongThucID),
    CONSTRAINT FK_THANHTOAN_PHANCONG_CA FOREIGN KEY (PhanCongID) REFERENCES dbo.PHANCONG_CA(PhanCongID),
    CONSTRAINT FK_THANHTOAN_NHANVIEN FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID),
    CONSTRAINT CK_THANHTOAN_SOTIEN CHECK (SoTien > 0),
    CONSTRAINT CK_THANHTOAN_TRANGTHAI CHECK (TrangThai IN (N''Thành công'', N''Thất bại'', N''Hoàn tiền''))
);';
IF OBJECT_ID(N'dbo.NHATKY_HOATDONG', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.NHATKY_HOATDONG
(
    NhatKyID int IDENTITY(1,1) NOT NULL,
    TaiKhoanID int NOT NULL,
    ChucNang nvarchar(50) NULL,
    HanhDong nvarchar(100) NOT NULL,
    KetQua nvarchar(30) NOT NULL DEFAULT N''Thành công'',
    ThoiGian datetime DEFAULT GETDATE(),
    MoTa nvarchar(500),

    CONSTRAINT PK_NHATKY_HOATDONG PRIMARY KEY (NhatKyID),
    CONSTRAINT FK_NHATKY_HOATDONG_TAIKHOAN FOREIGN KEY (TaiKhoanID) REFERENCES dbo.TAIKHOAN(TaiKhoanID),
    CONSTRAINT CK_NHATKY_KETQUA CHECK (KetQua IN (N''Thành công'', N''Thất bại''))
);';
IF OBJECT_ID(N'dbo.NGUYENLIEU', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.NGUYENLIEU
(
    NguyenLieuID int IDENTITY(1,1) NOT NULL,
    MaNL varchar(10) NOT NULL,
    TenNL nvarchar(100) NOT NULL,
    DonViTinh nvarchar(30) NOT NULL,
    SoLuongTon decimal(18, 2) NOT NULL DEFAULT 0,
    DinhMucToiThieu decimal(18, 2) NOT NULL DEFAULT 0,
    TrangThai nvarchar(30) NOT NULL DEFAULT N''Đủ tồn kho'',

    CONSTRAINT PK_NGUYENLIEU PRIMARY KEY (NguyenLieuID),
    CONSTRAINT UQ_NGUYENLIEU_MANL UNIQUE (MaNL),
    CONSTRAINT UQ_NGUYENLIEU_TENNL UNIQUE (TenNL),
    CONSTRAINT CK_NGUYENLIEU_SOLUONG CHECK (SoLuongTon >= 0 AND DinhMucToiThieu >= 0),
    CONSTRAINT CK_NGUYENLIEU_TRANGTHAI CHECK (TrangThai IN (N''Đủ tồn kho'', N''Cảnh báo hết'', N''Hết hàng''))
);';
IF OBJECT_ID(N'dbo.PHIEUNHAP_KHO', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.PHIEUNHAP_KHO
(
    PhieuNhapID int IDENTITY(1,1) NOT NULL,
    MaPhieu varchar(20) NOT NULL,
    NhanVienID int NOT NULL,
    NgayNhap datetime NOT NULL DEFAULT GETDATE(),
    TongTien decimal(18, 2) NOT NULL DEFAULT 0,
    GhiChu nvarchar(500) NULL,

    CONSTRAINT PK_PHIEUNHAP_KHO PRIMARY KEY (PhieuNhapID),
    CONSTRAINT UQ_PHIEUNHAP_MAPHIEU UNIQUE (MaPhieu),
    CONSTRAINT FK_PHIEUNHAP_NHANVIEN FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID),
    CONSTRAINT CK_PHIEUNHAP_TONGTIEN CHECK (TongTien >= 0)
);';
IF OBJECT_ID(N'dbo.CHITIET_NHAPKHO', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.CHITIET_NHAPKHO
(
    ChiTietNhapID int IDENTITY(1,1) NOT NULL,
    PhieuNhapID int NOT NULL,
    NguyenLieuID int NOT NULL,
    SoLuong decimal(18, 2) NOT NULL,
    DonGiaNhap decimal(18, 2) NOT NULL,

    CONSTRAINT PK_CHITIET_NHAPKHO PRIMARY KEY (ChiTietNhapID),
    CONSTRAINT FK_CHITIET_NHAPKHO_PHIEUNHAP FOREIGN KEY (PhieuNhapID) REFERENCES dbo.PHIEUNHAP_KHO(PhieuNhapID) ON DELETE CASCADE,
    CONSTRAINT FK_CHITIET_NHAPKHO_NGUYENLIEU FOREIGN KEY (NguyenLieuID) REFERENCES dbo.NGUYENLIEU(NguyenLieuID),
    CONSTRAINT CK_CHITIET_NHAPKHO_SOLUONG CHECK (SoLuong > 0),
    CONSTRAINT CK_CHITIET_NHAPKHO_DONGIA CHECK (DonGiaNhap >= 0)
);';
IF OBJECT_ID(N'dbo.TINNHAN', N'U') IS NULL
    EXEC sys.sp_executesql N'CREATE TABLE dbo.TINNHAN
(
    TinNhanID int IDENTITY(1,1) NOT NULL,
    NguoiGuiID int NOT NULL,
    NguoiNhanID int NOT NULL,
    NoiDung nvarchar(MAX) NOT NULL,
    ThoiGianGui datetime NOT NULL DEFAULT GETDATE(),
    DaDoc bit NOT NULL DEFAULT 0,

    CONSTRAINT PK_TINNHAN PRIMARY KEY (TinNhanID),
    CONSTRAINT FK_TINNHAN_NGUOIGUI FOREIGN KEY (NguoiGuiID) REFERENCES dbo.NHANVIEN(NhanVienID),
    CONSTRAINT FK_TINNHAN_NGUOINHAN FOREIGN KEY (NguoiNhanID) REFERENCES dbo.NHANVIEN(NhanVienID)
);';

-- Bổ sung những cột mà repository mới truy vấn hoặc ghi.
IF COL_LENGTH(N'dbo.HOADON', N'KhuyenMaiTangID') IS NULL
    ALTER TABLE dbo.HOADON ADD KhuyenMaiTangID int NULL;
IF COL_LENGTH(N'dbo.KHUYENMAI', N'MonTangID') IS NULL
    ALTER TABLE dbo.KHUYENMAI ADD MonTangID int NULL;
IF COL_LENGTH(N'dbo.KHUYENMAI', N'SoLuongTang') IS NULL
    ALTER TABLE dbo.KHUYENMAI ADD SoLuongTang int NULL;
IF COL_LENGTH(N'dbo.KHUYENMAI', N'MoTa') IS NULL
    ALTER TABLE dbo.KHUYENMAI ADD MoTa nvarchar(500) NULL;
IF COL_LENGTH(N'dbo.KHUYENMAI', N'SoLuongToiDa') IS NULL
    ALTER TABLE dbo.KHUYENMAI ADD SoLuongToiDa int NULL;
IF COL_LENGTH(N'dbo.KHUYENMAI', N'DaSuDung') IS NULL
    ALTER TABLE dbo.KHUYENMAI ADD DaSuDung int NOT NULL CONSTRAINT DF_KHUYENMAI_DASUDUNG DEFAULT 0;
IF COL_LENGTH(N'dbo.HOADON', N'BanID') IS NULL
    ALTER TABLE dbo.HOADON ADD BanID int NULL;
IF COL_LENGTH(N'dbo.HOADON', N'NhanVienID') IS NULL
    ALTER TABLE dbo.HOADON ADD NhanVienID int NULL;
IF COL_LENGTH(N'dbo.HOADON', N'KhachHangID') IS NULL
    ALTER TABLE dbo.HOADON ADD KhachHangID int NULL;
IF COL_LENGTH(N'dbo.HOADON', N'LoaiDon') IS NULL
    ALTER TABLE dbo.HOADON ADD LoaiDon nvarchar(30) NULL;
IF COL_LENGTH(N'dbo.HOADON', N'ThoiGianVao') IS NULL
    ALTER TABLE dbo.HOADON ADD ThoiGianVao datetime NULL;
IF COL_LENGTH(N'dbo.HOADON', N'ThoiGianRa') IS NULL
    ALTER TABLE dbo.HOADON ADD ThoiGianRa datetime NULL;
IF COL_LENGTH(N'dbo.HOADON', N'PhuThu') IS NULL
    ALTER TABLE dbo.HOADON ADD PhuThu decimal(18, 2) NOT NULL CONSTRAINT DF_HOADON_PHUTHU DEFAULT 0;
IF COL_LENGTH(N'dbo.HOADON', N'ThueVAT') IS NULL
    ALTER TABLE dbo.HOADON ADD ThueVAT decimal(18, 2) NOT NULL CONSTRAINT DF_HOADON_THUEVAT DEFAULT 0;
IF COL_LENGTH(N'dbo.HOADON', N'GhiChu') IS NULL
    ALTER TABLE dbo.HOADON ADD GhiChu nvarchar(500) NULL;
IF COL_LENGTH(N'dbo.HOADON', N'MaHoaDon') = 10
    EXEC sys.sp_executesql N'ALTER TABLE dbo.HOADON ALTER COLUMN MaHoaDon varchar(20) NOT NULL;';
IF COL_LENGTH(N'dbo.CHITIET_HOADON', N'ThoiGianGoi') IS NULL
    ALTER TABLE dbo.CHITIET_HOADON ADD ThoiGianGoi datetime NULL;
IF COL_LENGTH(N'dbo.LICHSU_DIEUCHINH', N'HoaDonID') IS NULL
    ALTER TABLE dbo.LICHSU_DIEUCHINH ADD HoaDonID int NULL;
IF COL_LENGTH(N'dbo.PHUONGTHUCTHANHTOAN', N'TrangThai') IS NULL
    ALTER TABLE dbo.PHUONGTHUCTHANHTOAN ADD TrangThai nvarchar(30) NULL;
IF COL_LENGTH(N'dbo.PHUONGTHUCTHANHTOAN', N'MoTa') IS NULL
    ALTER TABLE dbo.PHUONGTHUCTHANHTOAN ADD MoTa nvarchar(255) NULL;
IF COL_LENGTH(N'dbo.THANHTOAN', N'NhanVienID') IS NULL
    ALTER TABLE dbo.THANHTOAN ADD NhanVienID int NULL;
IF COL_LENGTH(N'dbo.THANHTOAN', N'MaGiaoDich') IS NULL
    ALTER TABLE dbo.THANHTOAN ADD MaGiaoDich varchar(100) NULL;
IF COL_LENGTH(N'dbo.THANHTOAN', N'GhiChu') IS NULL
    ALTER TABLE dbo.THANHTOAN ADD GhiChu nvarchar(255) NULL;
IF COL_LENGTH(N'dbo.NHATKY_HOATDONG', N'ChucNang') IS NULL
    ALTER TABLE dbo.NHATKY_HOATDONG ADD ChucNang nvarchar(50) NULL;
IF COL_LENGTH(N'dbo.NHATKY_HOATDONG', N'KetQua') IS NULL
    ALTER TABLE dbo.NHATKY_HOATDONG ADD KetQua nvarchar(30) NOT NULL CONSTRAINT DF_NHATKY_KETQUA DEFAULT N'Thành công';
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.THANHTOAN')
           AND name=N'PhanCongID' AND is_nullable=0)
    ALTER TABLE dbo.THANHTOAN ALTER COLUMN PhanCongID int NULL;

-- Giữ PHIENPHUCVU/CHITIET_GOIMON và khóa nguồn để tra cứu và chống sao chép lặp.
IF OBJECT_ID(N'dbo.PHIENPHUCVU', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.extended_properties
       WHERE class=1 AND major_id=OBJECT_ID(N'dbo.HOADON') AND minor_id=0
         AND name=N'Nhau_LegacySessionsImported'
   )
BEGIN
    IF COL_LENGTH(N'dbo.HOADON', N'PhienID') IS NULL
        ALTER TABLE dbo.HOADON ADD PhienID int NULL;
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.HOADON')
               AND name=N'PhienID' AND is_nullable=0)
    BEGIN
        IF OBJECT_ID(N'dbo.UQ_HOADON_PHIENID', N'UQ') IS NOT NULL
            ALTER TABLE dbo.HOADON DROP CONSTRAINT UQ_HOADON_PHIENID;
        EXEC sys.sp_executesql N'ALTER TABLE dbo.HOADON ALTER COLUMN PhienID int NULL;';
    END;

    DECLARE @LegacyDate nvarchar(100) = CASE WHEN COL_LENGTH(N'dbo.HOADON', N'NgayLap') IS NULL
         THEN N'hd.ThoiGianVao' ELSE N'hd.NgayLap' END;
    DECLARE @BackfillBills nvarchar(max) = N'
        UPDATE hd SET
            BanID = COALESCE(hd.BanID, p.BanID),
            ThoiGianVao = COALESCE(hd.ThoiGianVao, p.ThoiGianMo, ' + @LegacyDate + N'),
            ThoiGianRa = COALESCE(hd.ThoiGianRa, p.ThoiGianDong),
            LoaiDon = COALESCE(hd.LoaiDon, N''Tại bàn''),
            NhanVienID = COALESCE(hd.NhanVienID, @Owner)
        FROM dbo.HOADON hd JOIN dbo.PHIENPHUCVU p ON p.PhienID = hd.PhienID
        WHERE hd.BanID IS NULL OR hd.ThoiGianVao IS NULL OR hd.LoaiDon IS NULL
           OR hd.NhanVienID IS NULL OR (hd.ThoiGianRa IS NULL AND p.ThoiGianDong IS NOT NULL);

        IF EXISTS (
            SELECT 1 FROM dbo.PHIENPHUCVU p JOIN dbo.BAN b ON b.BanID=p.BanID
            WHERE p.ThoiGianDong IS NULL AND b.TrangThai=N''Có Khách''
              AND NOT EXISTS (SELECT 1 FROM dbo.HOADON hd WHERE hd.PhienID=p.PhienID)
            GROUP BY p.BanID HAVING COUNT(*) > 1
        ) THROW 51103, N''Có nhiều phiên cũ đang mở cho một bàn. Hãy đối chiếu dữ liệu nguồn.'', 1;

        IF @Owner IS NULL AND EXISTS (
            SELECT 1 FROM dbo.PHIENPHUCVU p JOIN dbo.BAN b ON b.BanID=p.BanID
            WHERE p.ThoiGianDong IS NULL AND b.TrangThai=N''Có Khách''
              AND NOT EXISTS (SELECT 1 FROM dbo.HOADON hd WHERE hd.PhienID=p.PhienID)
        ) THROW 51104, N''Cần LegacyNhanVienID để chuyển phiên đang mở chưa có hóa đơn.'', 1;

        INSERT INTO dbo.HOADON (MaHoaDon, BanID, NhanVienID, LoaiDon, ThoiGianVao,
                               TongTienHang, GiamGia, TongThanhToan, TrangThai, PhienID)
        SELECT CONCAT(''HD-P'',p.PhienID), p.BanID, @Owner, N''Tại bàn'', p.ThoiGianMo,
               0, 0, 0, N''Chưa thanh toán'', p.PhienID
        FROM dbo.PHIENPHUCVU p JOIN dbo.BAN b ON b.BanID=p.BanID
        WHERE p.ThoiGianDong IS NULL AND b.TrangThai=N''Có Khách''
          AND NOT EXISTS (SELECT 1 FROM dbo.HOADON hd WHERE hd.PhienID=p.PhienID);';
    EXEC sys.sp_executesql @BackfillBills, N'@Owner int', @LegacyNhanVienID;

    IF OBJECT_ID(N'dbo.FK_HOADON_PHIENPHUCVU', N'F') IS NULL
        EXEC sys.sp_executesql N'ALTER TABLE dbo.HOADON WITH CHECK ADD CONSTRAINT FK_HOADON_PHIENPHUCVU FOREIGN KEY (PhienID) REFERENCES dbo.PHIENPHUCVU(PhienID);';
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.HOADON') AND name=N'UQ_HOADON_PHIENID')
        EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UQ_HOADON_PHIENID ON dbo.HOADON(PhienID) WHERE PhienID IS NOT NULL;';

    IF OBJECT_ID(N'dbo.CHITIET_GOIMON', N'U') IS NOT NULL
    BEGIN
        IF COL_LENGTH(N'dbo.CHITIET_HOADON', N'ChiTietGoiMonID') IS NULL
        BEGIN
            EXEC sys.sp_executesql N'
                IF EXISTS (
                    SELECT 1 FROM dbo.CHITIET_HOADON ct
                    JOIN dbo.HOADON hd ON hd.HoaDonID=ct.HoaDonID
                    JOIN dbo.CHITIET_GOIMON old ON old.PhienID=hd.PhienID
                ) THROW 51105, N''Chi tiết hóa đơn đã có dữ liệu nhưng thiếu liên kết nguồn. Cần đối chiếu trước khi sao chép.'', 1;';
            ALTER TABLE dbo.CHITIET_HOADON ADD ChiTietGoiMonID int NULL;
            EXEC sys.sp_executesql N'ALTER TABLE dbo.CHITIET_HOADON WITH CHECK ADD CONSTRAINT FK_CHITIETHOADON_CHITIETGOIMON FOREIGN KEY (ChiTietGoiMonID) REFERENCES dbo.CHITIET_GOIMON(ChiTietID);';
            EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_CHITIETHOADON_CHITIETGOIMON ON dbo.CHITIET_HOADON(ChiTietGoiMonID) WHERE ChiTietGoiMonID IS NOT NULL;';
        END;

        EXEC sys.sp_executesql N'
            DECLARE @Imported table (HoaDonID int NOT NULL);
            INSERT INTO dbo.CHITIET_HOADON (HoaDonID, MonID, SoLuong, DonGia, GhiChu, ThoiGianGoi, ChiTietGoiMonID)
            OUTPUT inserted.HoaDonID INTO @Imported
            SELECT hd.HoaDonID, old.MonID, old.SoLuong, old.DonGia, old.GhiChu, COALESCE(hd.ThoiGianVao,p.ThoiGianMo), old.ChiTietID
            FROM dbo.CHITIET_GOIMON old JOIN dbo.HOADON hd ON hd.PhienID=old.PhienID
            JOIN dbo.PHIENPHUCVU p ON p.PhienID=old.PhienID
            WHERE NOT EXISTS (SELECT 1 FROM dbo.CHITIET_HOADON ct WHERE ct.ChiTietGoiMonID=old.ChiTietID);

            UPDATE hd SET TongTienHang=x.TongTien,
                TongThanhToan=CASE WHEN x.TongTien+hd.PhuThu+hd.ThueVAT-hd.GiamGia>0
                    THEN x.TongTien+hd.PhuThu+hd.ThueVAT-hd.GiamGia ELSE 0 END
            FROM dbo.HOADON hd
            CROSS APPLY (SELECT SUM(CONVERT(decimal(18,2),ct.SoLuong)*ct.DonGia) AS TongTien
                         FROM dbo.CHITIET_HOADON ct WHERE ct.HoaDonID=hd.HoaDonID) x
            WHERE hd.TrangThai=N''Chưa thanh toán'' AND EXISTS (SELECT 1 FROM @Imported i WHERE i.HoaDonID=hd.HoaDonID);';
    END;

    IF COL_LENGTH(N'dbo.LICHSU_DIEUCHINH', N'PhienID') IS NOT NULL
    BEGIN
        EXEC sys.sp_executesql N'
            UPDATE ls SET HoaDonID=hd.HoaDonID
            FROM dbo.LICHSU_DIEUCHINH ls JOIN dbo.HOADON hd ON hd.PhienID=ls.PhienID
            WHERE ls.HoaDonID IS NULL;';
        IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.LICHSU_DIEUCHINH')
                   AND name=N'PhienID' AND is_nullable=0)
            EXEC sys.sp_executesql N'ALTER TABLE dbo.LICHSU_DIEUCHINH ALTER COLUMN PhienID int NULL;';
    END;

    EXEC sys.sp_addextendedproperty @name=N'Nhau_LegacySessionsImported', @value=1,
        @level0type=N'SCHEMA', @level0name=N'dbo', @level1type=N'TABLE', @level1name=N'HOADON';
END;

-- Bổ sung từ dữ liệu nguồn xác định được, rồi mới siết NOT NULL.
EXEC sys.sp_executesql N'
    UPDATE hd SET LoaiDon = CASE WHEN hd.BanID IS NULL THEN N''Mang về'' ELSE N''Tại bàn'' END
    FROM dbo.HOADON hd WHERE hd.LoaiDon IS NULL;
    UPDATE hd SET TrangThai=N''Đã thanh toán''
    FROM dbo.HOADON hd WHERE hd.TrangThai IS NULL
    AND EXISTS (SELECT 1 FROM dbo.THANHTOAN tt WHERE tt.HoaDonID=hd.HoaDonID AND tt.TrangThai=N''Thành công'');
    IF EXISTS (SELECT 1 FROM dbo.HOADON WHERE NhanVienID IS NULL OR ThoiGianVao IS NULL OR TrangThai IS NULL)
        THROW 51106, N''Hóa đơn cũ thiếu người phụ trách, thời gian vào hoặc trạng thái xác định.'', 1;

    UPDATE ct SET ThoiGianGoi=hd.ThoiGianVao
    FROM dbo.CHITIET_HOADON ct JOIN dbo.HOADON hd ON hd.HoaDonID=ct.HoaDonID WHERE ct.ThoiGianGoi IS NULL;
    -- Không suy ra thu ngân từ ca làm hoặc người lập hóa đơn.
    -- Chỉ siết NOT NULL khi tất cả giao dịch cũ đều có người thu tiền.
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N''dbo.THANHTOAN'')
               AND name=N''NhanVienID'' AND is_nullable=1)
       AND NOT EXISTS (SELECT 1 FROM dbo.THANHTOAN WHERE NhanVienID IS NULL)
        ALTER TABLE dbo.THANHTOAN ALTER COLUMN NhanVienID int NOT NULL;
    IF EXISTS (SELECT 1 FROM dbo.LICHSU_DIEUCHINH WHERE HoaDonID IS NULL)
        THROW 51107, N''Lịch sử điều chỉnh cũ thiếu hóa đơn tương ứng. Cần xác minh quan hệ nguồn.'', 1;
';

-- Đồng bộ DEFAULT và NULL theo hợp đồng mới. Các trạng thái lạ sẽ bị CHECK từ chối.
DECLARE @RequiredColumns table
(
    TableName sysname NOT NULL, ColumnName sysname NOT NULL, SqlType nvarchar(50) NOT NULL,
    DefaultValue nvarchar(100) NULL, FillValue nvarchar(100) NULL
);
INSERT INTO @RequiredColumns VALUES
    (N'NHANVIEN',N'TrangThai',N'nvarchar(30)',N'N''Đang làm''',N'N''Đang làm'''),
    (N'TAIKHOAN',N'TrangThai',N'nvarchar(30)',N'N''Hoạt động''',N'N''Hoạt động'''),
    (N'BAN',N'TrangThai',N'nvarchar(30)',N'N''Trống''',N'N''Trống'''),
    (N'DANHMUCMON',N'TrangThai',N'nvarchar(30)',N'N''Đang bán''',N'N''Đang bán'''),
    (N'MONAN',N'TrangThai',N'nvarchar(30)',N'N''Đang bán''',N'N''Đang bán'''),
    (N'KHUYENMAI',N'TrangThai',N'nvarchar(30)',N'N''Đang áp dụng''',N'N''Đang áp dụng'''),
    (N'HOADON',N'LoaiDon',N'nvarchar(30)',N'N''Tại bàn''',NULL),
    (N'HOADON',N'NhanVienID',N'int',NULL,NULL),
    (N'HOADON',N'ThoiGianVao',N'datetime',N'GETDATE()',NULL),
    (N'HOADON',N'TongTienHang',N'decimal(18,2)',N'0',NULL),
    (N'HOADON',N'GiamGia',N'decimal(18,2)',N'0',NULL),
    (N'HOADON',N'TongThanhToan',N'decimal(18,2)',N'0',NULL),
    (N'HOADON',N'TrangThai',N'nvarchar(30)',N'N''Chưa thanh toán''',NULL),
    (N'CHITIET_HOADON',N'ThoiGianGoi',N'datetime',N'GETDATE()',NULL),
    (N'LICHSU_DIEUCHINH',N'HoaDonID',N'int',NULL,NULL),
    (N'PHUONGTHUCTHANHTOAN',N'TrangThai',N'nvarchar(30)',N'N''Hoạt động''',N'N''Hoạt động'''),
    (N'THANHTOAN',N'TrangThai',N'nvarchar(30)',N'N''Thành công''',NULL),
    (N'NHATKY_HOATDONG',N'KetQua',N'nvarchar(30)',N'N''Thành công''',N'N''Thành công''');

UPDATE dbo.BAN SET TrangThai=N'Chờ Dọn' WHERE TrangThai=N'Chưa dọn';

DECLARE @Table sysname, @Column sysname, @Type nvarchar(50), @Default nvarchar(100), @Fill nvarchar(100);
DECLARE @Sql nvarchar(max), @QualifiedTable nvarchar(261);
DECLARE required_columns CURSOR LOCAL FAST_FORWARD FOR
    SELECT TableName,ColumnName,SqlType,DefaultValue,FillValue FROM @RequiredColumns;
OPEN required_columns;
FETCH NEXT FROM required_columns INTO @Table,@Column,@Type,@Default,@Fill;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @QualifiedTable=N'dbo.'+QUOTENAME(@Table);
    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(@QualifiedTable) AND name=@Column AND is_nullable=1)
    BEGIN
        IF @Fill IS NOT NULL
        BEGIN
            SET @Sql=N'UPDATE '+@QualifiedTable+N' SET '+QUOTENAME(@Column)+N'='+@Fill+N' WHERE '+QUOTENAME(@Column)+N' IS NULL;';
            EXEC sys.sp_executesql @Sql;
        END;
        SET @Sql=N'ALTER TABLE '+@QualifiedTable+N' ALTER COLUMN '+QUOTENAME(@Column)+N' '+@Type+N' NOT NULL;';
        EXEC sys.sp_executesql @Sql;
    END;
    IF @Default IS NOT NULL AND EXISTS (
        SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(@QualifiedTable) AND name=@Column AND default_object_id=0
    )
    BEGIN
        SET @Sql=N'ALTER TABLE '+@QualifiedTable+N' ADD CONSTRAINT '+QUOTENAME(N'DF_'+@Table+N'_'+@Column)
            +N' DEFAULT '+@Default+N' FOR '+QUOTENAME(@Column)+N';';
        EXEC sys.sp_executesql @Sql;
    END;
    FETCH NEXT FROM required_columns INTO @Table,@Column,@Type,@Default,@Fill;
END;
CLOSE required_columns;
DEALLOCATE required_columns;

-- Các khóa/ràng buộc hiện hành. WITH CHECK phát hiện dữ liệu cũ không hợp lệ.
DECLARE @Constraints table (TableName sysname NOT NULL, ConstraintName sysname NOT NULL, Definition nvarchar(600) NOT NULL);
INSERT INTO @Constraints VALUES
    (N'NHANVIEN',N'UQ_NHANVIEN_MANV',N'UNIQUE (MaNV)'),
    (N'NHANVIEN',N'CK_NHANVIEN_VAITRO',N'CHECK (VaiTro IN (N''Quản lý'', N''Phục vụ'', N''Thu ngân''))'),
    (N'NHANVIEN',N'CK_NHANVIEN_TRANGTHAI',N'CHECK (TrangThai IN (N''Đang làm'', N''Đã nghỉ''))'),
    (N'NHANVIEN',N'CK_NHANVIEN_GIOITINH',N'CHECK (GioiTinh IS NULL OR GioiTinh IN (N''Nam'', N''Nữ'', N''Khác''))'),
    (N'TAIKHOAN',N'FK_TAIKHOAN_NHANVIEN',N'FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'TAIKHOAN',N'UQ_TAIKHOAN_NHANVIENID',N'UNIQUE (NhanVienID)'),
    (N'TAIKHOAN',N'UQ_TAIKHOAN_TENDANGNHAP',N'UNIQUE (TenDangNhap)'),
    (N'TAIKHOAN',N'CK_TAIKHOAN_TRANGTHAI',N'CHECK (TrangThai IN (N''Hoạt động'', N''Bị khóa''))'),
    (N'PHANCONG_CA',N'FK_PHANCONG_CA_NHANVIEN',N'FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'PHANCONG_CA',N'FK_PHANCONG_CA_CA_LAMVIEC',N'FOREIGN KEY (CaID) REFERENCES dbo.CA_LAMVIEC(CaID)'),
    (N'PHANCONG_CA',N'UQ_PHANCONG_CA',N'UNIQUE (NhanVienID, CaID, NgayLam)'),
    (N'BAN',N'UQ_BAN_MABAN',N'UNIQUE (MaBan)'),
    (N'BAN',N'UQ_BAN_TENBAN',N'UNIQUE (TenBan)'),
    (N'BAN',N'CK_BAN_SUCCHUA',N'CHECK (SucChua > 0)'),
    (N'BAN',N'CK_BAN_TRANGTHAI',N'CHECK (TrangThai IN (N''Trống'', N''Có Khách'', N''Đã Đặt'', N''Chờ Dọn''))'),
    (N'KHACHHANG',N'UQ_KHACHHANG_SODIENTHOAI',N'UNIQUE (SoDienThoai)'),
    (N'KHACHHANG',N'CK_KHACHHANG_DIEM',N'CHECK (DiemTichLuy >= 0)'),
    (N'DATBAN',N'FK_DATBAN_BAN',N'FOREIGN KEY (BanID) REFERENCES dbo.BAN(BanID)'),
    (N'DATBAN',N'FK_DATBAN_KHACHHANG',N'FOREIGN KEY (KhachHangID) REFERENCES dbo.KHACHHANG(KhachHangID)'),
    (N'DATBAN',N'FK_DATBAN_NHANVIEN',N'FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'DATBAN',N'CK_DATBAN_SOKHACH',N'CHECK (SoLuongKhach > 0)'),
    (N'DATBAN',N'CK_DATBAN_TIENCOC',N'CHECK (TienCoc >= 0)'),
    (N'DATBAN',N'CK_DATBAN_TRANGTHAI',N'CHECK (TrangThai IN (N''Chờ nhận'', N''Đã nhận bàn'', N''Đã hủy''))'),
    (N'DANHMUCMON',N'UQ_DANHMUCMON_TENDANHMUC',N'UNIQUE (TenDanhMuc)'),
    (N'DANHMUCMON',N'CK_DANHMUCMON_TRANGTHAI',N'CHECK (TrangThai IN (N''Đang bán'', N''Ngừng bán''))'),
    (N'MONAN',N'UQ_MONAN_MAMON',N'UNIQUE (MaMon)'),
    (N'MONAN',N'UQ_MONAN_TENMON',N'UNIQUE (TenMon)'),
    (N'MONAN',N'FK_MONAN_DANHMUCMON',N'FOREIGN KEY (DanhMucID) REFERENCES dbo.DANHMUCMON(DanhMucID)'),
    (N'MONAN',N'CK_MONAN_DONGIA',N'CHECK (DonGia >= 0)'),
    (N'MONAN',N'CK_MONAN_TRANGTHAI',N'CHECK (TrangThai IN (N''Đang bán'', N''Hết món'', N''Ngừng bán''))'),
    (N'KHUYENMAI',N'FK_KHUYENMAI_MONTANG',N'FOREIGN KEY (MonTangID) REFERENCES dbo.MONAN(MonID)'),
    (N'KHUYENMAI',N'CK_KHUYENMAI_MONTANG',N'CHECK ((MonTangID IS NULL AND SoLuongTang IS NULL) OR (MonTangID IS NOT NULL AND SoLuongTang IS NOT NULL AND SoLuongTang > 0))'),
    (N'KHUYENMAI',N'UQ_KHUYENMAI_MAKM',N'UNIQUE (MaKM)'),
    (N'KHUYENMAI',N'CK_KHUYENMAI_LOAIKM',N'CHECK (LoaiKM IN (N''Phần trăm'', N''Tiền mặt'', N''Tặng món''))'),
    (N'KHUYENMAI',N'CK_KHUYENMAI_GIATRI',N'CHECK (GiaTri >= 0 AND (LoaiKM <> N''Phần trăm'' OR GiaTri <= 100))'),
    (N'KHUYENMAI',N'CK_KHUYENMAI_NGAY',N'CHECK (NgayKetThuc >= NgayBatDau)'),
    (N'KHUYENMAI',N'CK_KHUYENMAI_SOLUONG',N'CHECK (SoLuongToiDa IS NULL OR SoLuongToiDa >= DaSuDung)'),
    (N'KHUYENMAI',N'CK_KHUYENMAI_TRANGTHAI',N'CHECK (TrangThai IN (N''Đang áp dụng'', N''Hết hạn'', N''Tạm ngưng''))'),
    (N'HOADON',N'UQ_HOADON_MAHOADON',N'UNIQUE (MaHoaDon)'),
    (N'HOADON',N'FK_HOADON_BAN',N'FOREIGN KEY (BanID) REFERENCES dbo.BAN(BanID)'),
    (N'HOADON',N'FK_HOADON_NHANVIEN',N'FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'HOADON',N'FK_HOADON_KHUYENMAI',N'FOREIGN KEY (KhuyenMaiID) REFERENCES dbo.KHUYENMAI(KhuyenMaiID)'),
    (N'HOADON',N'FK_HOADON_KHUYENMAITANG',N'FOREIGN KEY (KhuyenMaiTangID) REFERENCES dbo.KHUYENMAI(KhuyenMaiID)'),
    (N'HOADON',N'FK_HOADON_KHACHHANG',N'FOREIGN KEY (KhachHangID) REFERENCES dbo.KHACHHANG(KhachHangID)'),
    (N'HOADON',N'CK_HOADON_LOAIDON',N'CHECK (LoaiDon IN (N''Tại bàn'', N''Mang về''))'),
    (N'HOADON',N'CK_HOADON_LOAIDON_BAN',N'CHECK ( (LoaiDon = N''Tại bàn'' AND BanID IS NOT NULL) OR (LoaiDon = N''Mang về'' AND BanID IS NULL) )'),
    (N'HOADON',N'CK_HOADON_TRANGTHAI',N'CHECK (TrangThai IN (N''Chưa thanh toán'', N''Đã thanh toán'', N''Đã hủy''))'),
    (N'HOADON',N'CK_HOADON_TIEN',N'CHECK (TongTienHang >= 0 AND PhuThu >= 0 AND GiamGia >= 0 AND ThueVAT >= 0 AND TongThanhToan >= 0)'),
    (N'CHITIET_HOADON',N'FK_CHITIET_HOADON_HOADON',N'FOREIGN KEY (HoaDonID) REFERENCES dbo.HOADON(HoaDonID) ON DELETE CASCADE'),
    (N'CHITIET_HOADON',N'FK_CHITIET_HOADON_MONAN',N'FOREIGN KEY (MonID) REFERENCES dbo.MONAN(MonID)'),
    (N'CHITIET_HOADON',N'CK_CHITIET_HOADON_SOLUONG',N'CHECK (SoLuong > 0)'),
    (N'CHITIET_HOADON',N'CK_CHITIET_HOADON_DONGIA',N'CHECK (DonGia >= 0)'),
    (N'LICHSU_DIEUCHINH',N'FK_LICHSU_DIEUCHINH_HOADON',N'FOREIGN KEY (HoaDonID) REFERENCES dbo.HOADON(HoaDonID)'),
    (N'LICHSU_DIEUCHINH',N'FK_LICHSU_DIEUCHINH_NHANVIEN',N'FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'PHUONGTHUCTHANHTOAN',N'UQ_PHUONGTHUCTHANHTOAN_TEN',N'UNIQUE (TenPTTT)'),
    (N'PHUONGTHUCTHANHTOAN',N'CK_PTTT_TRANGTHAI',N'CHECK (TrangThai IN (N''Hoạt động'', N''Ngừng sử dụng''))'),
    (N'THANHTOAN',N'FK_THANHTOAN_HOADON',N'FOREIGN KEY (HoaDonID) REFERENCES dbo.HOADON(HoaDonID)'),
    (N'THANHTOAN',N'FK_THANHTOAN_PHUONGTHUCTHANHTOAN',N'FOREIGN KEY (PhuongThucID) REFERENCES dbo.PHUONGTHUCTHANHTOAN(PhuongThucID)'),
    (N'THANHTOAN',N'FK_THANHTOAN_PHANCONG_CA',N'FOREIGN KEY (PhanCongID) REFERENCES dbo.PHANCONG_CA(PhanCongID)'),
    (N'THANHTOAN',N'FK_THANHTOAN_NHANVIEN',N'FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'THANHTOAN',N'CK_THANHTOAN_SOTIEN',N'CHECK (SoTien > 0)'),
    (N'THANHTOAN',N'CK_THANHTOAN_TRANGTHAI',N'CHECK (TrangThai IN (N''Thành công'', N''Thất bại'', N''Hoàn tiền''))'),
    (N'NHATKY_HOATDONG',N'FK_NHATKY_HOATDONG_TAIKHOAN',N'FOREIGN KEY (TaiKhoanID) REFERENCES dbo.TAIKHOAN(TaiKhoanID)'),
    (N'NHATKY_HOATDONG',N'CK_NHATKY_KETQUA',N'CHECK (KetQua IN (N''Thành công'', N''Thất bại''))'),
    (N'NGUYENLIEU',N'UQ_NGUYENLIEU_MANL',N'UNIQUE (MaNL)'),
    (N'NGUYENLIEU',N'UQ_NGUYENLIEU_TENNL',N'UNIQUE (TenNL)'),
    (N'NGUYENLIEU',N'CK_NGUYENLIEU_SOLUONG',N'CHECK (SoLuongTon >= 0 AND DinhMucToiThieu >= 0)'),
    (N'NGUYENLIEU',N'CK_NGUYENLIEU_TRANGTHAI',N'CHECK (TrangThai IN (N''Đủ tồn kho'', N''Cảnh báo hết'', N''Hết hàng''))'),
    (N'PHIEUNHAP_KHO',N'UQ_PHIEUNHAP_MAPHIEU',N'UNIQUE (MaPhieu)'),
    (N'PHIEUNHAP_KHO',N'FK_PHIEUNHAP_NHANVIEN',N'FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'PHIEUNHAP_KHO',N'CK_PHIEUNHAP_TONGTIEN',N'CHECK (TongTien >= 0)'),
    (N'CHITIET_NHAPKHO',N'FK_CHITIET_NHAPKHO_PHIEUNHAP',N'FOREIGN KEY (PhieuNhapID) REFERENCES dbo.PHIEUNHAP_KHO(PhieuNhapID) ON DELETE CASCADE'),
    (N'CHITIET_NHAPKHO',N'FK_CHITIET_NHAPKHO_NGUYENLIEU',N'FOREIGN KEY (NguyenLieuID) REFERENCES dbo.NGUYENLIEU(NguyenLieuID)'),
    (N'CHITIET_NHAPKHO',N'CK_CHITIET_NHAPKHO_SOLUONG',N'CHECK (SoLuong > 0)'),
    (N'CHITIET_NHAPKHO',N'CK_CHITIET_NHAPKHO_DONGIA',N'CHECK (DonGiaNhap >= 0)'),
    (N'TINNHAN',N'FK_TINNHAN_NGUOIGUI',N'FOREIGN KEY (NguoiGuiID) REFERENCES dbo.NHANVIEN(NhanVienID)'),
    (N'TINNHAN',N'FK_TINNHAN_NGUOINHAN',N'FOREIGN KEY (NguoiNhanID) REFERENCES dbo.NHANVIEN(NhanVienID)');

DECLARE @Constraint sysname, @Definition nvarchar(600);
DECLARE missing_constraints CURSOR LOCAL FAST_FORWARD FOR
    SELECT TableName,ConstraintName,Definition FROM @Constraints c
    WHERE OBJECT_ID(N'dbo.'+QUOTENAME(c.ConstraintName)) IS NULL;
OPEN missing_constraints;
FETCH NEXT FROM missing_constraints INTO @Table,@Constraint,@Definition;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @Sql=N'ALTER TABLE dbo.'+QUOTENAME(@Table)
        +CASE WHEN @Definition LIKE N'UNIQUE%' THEN N' ADD CONSTRAINT ' ELSE N' WITH CHECK ADD CONSTRAINT ' END
        +QUOTENAME(@Constraint)+N' '+@Definition+N';';
    EXEC sys.sp_executesql @Sql;
    FETCH NEXT FROM missing_constraints INTO @Table,@Constraint,@Definition;
END;
CLOSE missing_constraints;
DEALLOCATE missing_constraints;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.NHANVIEN') AND name=N'UQ_NHANVIEN_SODIENTHOAI')
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UQ_NHANVIEN_SODIENTHOAI
    ON dbo.NHANVIEN(SoDienThoai)
    WHERE SoDienThoai IS NOT NULL;';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TAIKHOAN') AND name=N'UQ_TAIKHOAN_EMAIL')
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UQ_TAIKHOAN_EMAIL
    ON dbo.TAIKHOAN(Email)
    WHERE Email IS NOT NULL;';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.HOADON') AND name=N'IX_HOADON_TRANGTHAI_THOIGIAN')
    EXEC sys.sp_executesql N'CREATE INDEX IX_HOADON_TRANGTHAI_THOIGIAN ON dbo.HOADON(TrangThai, ThoiGianVao);';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.CHITIET_HOADON') AND name=N'IX_CHITIET_HOADON_HOADONID')
    EXEC sys.sp_executesql N'CREATE INDEX IX_CHITIET_HOADON_HOADONID ON dbo.CHITIET_HOADON(HoaDonID);';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.PHANCONG_CA') AND name=N'IX_PHANCONG_CA_NV_NGAY')
    EXEC sys.sp_executesql N'CREATE INDEX IX_PHANCONG_CA_NV_NGAY ON dbo.PHANCONG_CA(NhanVienID, NgayLam);';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TINNHAN') AND name=N'IX_TINNHAN_NGUOIGUI_NHAN')
    EXEC sys.sp_executesql N'CREATE INDEX IX_TINNHAN_NGUOIGUI_NHAN ON dbo.TINNHAN(NguoiGuiID, NguoiNhanID);';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.HOADON') AND name=N'UX_HOADON_BAN_DANGMO')
    EXEC sys.sp_executesql N'CREATE UNIQUE INDEX UX_HOADON_BAN_DANGMO ON dbo.HOADON(BanID)
    WHERE BanID IS NOT NULL AND TrangThai = N''Chưa thanh toán'';';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.THANHTOAN') AND name=N'IX_THANHTOAN_HOADON_THANHCONG')
    EXEC sys.sp_executesql N'CREATE INDEX IX_THANHTOAN_HOADON_THANHCONG ON dbo.THANHTOAN(HoaDonID, ThoiGianThanhToan DESC, ThanhToanID DESC)
    INCLUDE (PhuongThucID) WHERE TrangThai = N''Thành công'';';

-- Chỉ nâng sequence khi hậu tố số đã dùng chạm/vượt giá trị tiếp theo.
-- Không hạ sequence đang chạy, kể cả khi các số cũ đã bị xóa.
DECLARE @Sequences table (SequenceName sysname, TableName sysname, CodeColumn sysname, Prefix varchar(2), MaxValue bigint);
INSERT INTO @Sequences VALUES
    (N'seq_MaNV',N'NHANVIEN',N'MaNV','NV',99999999),
    (N'seq_MaBan',N'BAN',N'MaBan','B',999999999),
    (N'seq_MaMon',N'MONAN',N'MaMon','M',999999999);

DECLARE @Sequence sysname, @Prefix varchar(2), @MaxValue bigint, @Used bigint, @Current bigint, @LastUsed bigint, @Next bigint;
DECLARE business_codes CURSOR LOCAL FAST_FORWARD FOR SELECT * FROM @Sequences;
OPEN business_codes;
FETCH NEXT FROM business_codes INTO @Sequence,@Table,@Column,@Prefix,@MaxValue;
WHILE @@FETCH_STATUS=0
BEGIN
    SET @Sql=N'SELECT @Used=MAX(TRY_CONVERT(bigint,SUBSTRING('+QUOTENAME(@Column)+N',LEN(@Prefix)+1,10)))
              FROM dbo.'+QUOTENAME(@Table)+N' WHERE '+QUOTENAME(@Column)+N' LIKE @Prefix+''[0-9]%''
                AND SUBSTRING('+QUOTENAME(@Column)+N',LEN(@Prefix)+1,10) NOT LIKE ''%[^0-9]%'';';
    EXEC sys.sp_executesql @Sql,N'@Prefix varchar(2),@Used bigint OUTPUT',@Prefix,@Used OUTPUT;
    SET @Current=NULL;
    SET @LastUsed=NULL;
    SELECT @Current=CONVERT(bigint,current_value), @LastUsed=CONVERT(bigint,last_used_value)
    FROM sys.sequences WHERE schema_id=SCHEMA_ID(N'dbo') AND name=@Sequence;
    SET @Next=COALESCE(@Used,0)+1;
    IF @Next>@MaxValue
        THROW 51108, N'Đã hết dải mã theo độ dài cột hiện tại.',1;

    IF @Current IS NULL
    BEGIN
        SET @Sql=N'CREATE SEQUENCE dbo.'+QUOTENAME(@Sequence)+N' AS bigint START WITH '+CONVERT(nvarchar(30),@Next)
            +N' INCREMENT BY 1 MAXVALUE '+CONVERT(nvarchar(30),@MaxValue)+N' NO CYCLE;';
        EXEC sys.sp_executesql @Sql;
    END
    ELSE IF @Next > CASE WHEN @LastUsed=@Current THEN @Current+1 ELSE @Current END
    BEGIN
        SET @Sql=N'ALTER SEQUENCE dbo.'+QUOTENAME(@Sequence)+N' RESTART WITH '+CONVERT(nvarchar(30),@Next)+N';';
        EXEC sys.sp_executesql @Sql;
    END;
    FETCH NEXT FROM business_codes INTO @Sequence,@Table,@Column,@Prefix,@MaxValue;
END;
CLOSE business_codes;
DEALLOCATE business_codes;

-- Chỉ nạp dữ liệu tham chiếu cần để checkout hoạt động, giữ mọi phương thức đã có.
EXEC sys.sp_executesql N'
    INSERT INTO dbo.PHUONGTHUCTHANHTOAN (TenPTTT,MoTa)
    SELECT v.Ten,v.MoTa
    FROM (VALUES (N''Tiền mặt'',N''Thanh toán tại quầy''),
                 (N''Chuyển khoản ngân hàng (VietQR)'',N''Thanh toán chuyển khoản'')) v(Ten,MoTa)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.PHUONGTHUCTHANHTOAN p
        WHERE (v.Ten=N''Tiền mặt'' AND p.TenPTTT LIKE N''%mặt%'')
           OR (v.Ten<>N''Tiền mặt'' AND (p.TenPTTT LIKE N''%chuyển khoản%'' OR p.TenPTTT LIKE N''%VietQR%''))
    );';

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

IF OBJECT_ID(N'dbo.THONGBAO_DADOC', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.THONGBAO_DADOC
    (
        NhanVienID int NOT NULL,
        LichSuID int NOT NULL,
        DocLuc datetime2 NOT NULL CONSTRAINT DF_THONGBAO_DADOC_DocLuc DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_THONGBAO_DADOC PRIMARY KEY (NhanVienID, LichSuID),
        CONSTRAINT FK_THONGBAO_DADOC_NHANVIEN FOREIGN KEY (NhanVienID) REFERENCES dbo.NHANVIEN(NhanVienID),
        CONSTRAINT FK_THONGBAO_DADOC_LICHSU FOREIGN KEY (LichSuID) REFERENCES dbo.LICHSU_DIEUCHINH(LichSuID)
    );
END;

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
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
