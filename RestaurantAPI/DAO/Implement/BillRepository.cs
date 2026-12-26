using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class BillRepository(DbSession session) : IBillRepository
    {
        private const string BillSelectSql = @"
            SELECT 
                hd.HoaDonID,
                hd.MaHoaDon,
                ISNULL(hd.BanID, 0) AS BanID,
                hd.LoaiDon,
                hd.KhachHangID,
                b.MaBan,
                CASE WHEN hd.LoaiDon = N'Mang về' THEN CONCAT(N'Mang về · ', hd.MaHoaDon) ELSE b.TenBan END AS TenBan,
                hd.NhanVienID,
                nv.HoTen AS TenNhanVien,
                pt.NhanVienID AS ThuNganID,
                tn.HoTen AS TenThuNgan,
                hd.KhuyenMaiID,
                hd.KhuyenMaiTangID,
                km.TenKM,
                gift.TenKM AS TenKMTang,
                hd.ThoiGianVao,
                hd.ThoiGianRa,
                hd.TongTienHang,
                hd.PhuThu,
                hd.GiamGia,
                hd.ThueVAT,
                hd.TongThanhToan,
                hd.TrangThai,
                hd.GhiChu,
                pt.TenPTTT AS PhuongThucThanhToan
            FROM HOADON hd
            LEFT JOIN BAN b ON hd.BanID = b.BanID
            LEFT JOIN NHANVIEN nv ON hd.NhanVienID = nv.NhanVienID
            LEFT JOIN KHUYENMAI km ON hd.KhuyenMaiID = km.KhuyenMaiID
            LEFT JOIN KHUYENMAI gift ON hd.KhuyenMaiTangID = gift.KhuyenMaiID
            OUTER APPLY (
                SELECT TOP 1 p.TenPTTT, tt.NhanVienID
                FROM THANHTOAN tt
                JOIN PHUONGTHUCTHANHTOAN p ON tt.PhuongThucID = p.PhuongThucID
                WHERE hd.TrangThai = N'Đã thanh toán'
                  AND tt.HoaDonID = hd.HoaDonID AND tt.TrangThai = N'Thành công'
                ORDER BY tt.ThoiGianThanhToan DESC, tt.ThanhToanID DESC
            ) pt
            LEFT JOIN NHANVIEN tn ON pt.NhanVienID = tn.NhanVienID";

        public async Task<IEnumerable<BillDATA>> GetAllBillAsync()
        {
            string query = $"{BillSelectSql} ORDER BY hd.ThoiGianVao DESC";
            return await session.Connect.QueryAsync<BillDATA>(query, transaction: session.Transaction);
        }

        public async Task<BillDATA?> GetActiveBillByTableIdAsync(int banId)
        {
            string query = $"{BillSelectSql} WHERE hd.BanID = @BanID AND hd.TrangThai = N'Chưa thanh toán'";
            return await session.Connect.QueryFirstOrDefaultAsync<BillDATA>(
                query, new { BanID = banId }, session.Transaction);
        }

        public async Task<BillDATA?> GetBillByIdAsync(int hoaDonId, bool lockForUpdate = false)
        {
            string projection = lockForUpdate
                ? BillSelectSql.Replace("FROM HOADON hd", "FROM HOADON hd WITH (UPDLOCK, HOLDLOCK)", StringComparison.Ordinal)
                : BillSelectSql;
            string query = $"{projection} WHERE hd.HoaDonID = @HoaDonID";
            return await session.Connect.QueryFirstOrDefaultAsync<BillDATA>(
                query, new { HoaDonID = hoaDonId }, session.Transaction);
        }

        public async Task<int> CreateEmptyBillAsync(int? banId, int nhanVienId, string? ghiChu, decimal phuThu = 0)
        {
            // Chèn mã tạm bằng NEWID() để đảm bảo UNIQUE trước khi sinh MaHoaDon từ IDENTITY
            string query = @"
                DECLARE @TempCode varchar(20) = LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 20);

                INSERT INTO HOADON (
                    MaHoaDon, BanID, NhanVienID, LoaiDon, ThoiGianVao,
                    TongTienHang, PhuThu, GiamGia, ThueVAT, TongThanhToan, TrangThai, GhiChu
                )
                VALUES (
                    @TempCode, @BanID, @NhanVienID, IIF(@BanID IS NULL, N'Mang về', N'Tại bàn'), GETDATE(),
                    0, @PhuThu, 0, 0, 0, N'Chưa thanh toán', @GhiChu
                );

                DECLARE @NewId int = CAST(SCOPE_IDENTITY() AS int);
                DECLARE @MaHoaDon varchar(20) = CASE
                    WHEN @BanID IS NULL THEN 'MV' + IIF(@NewId < 1000, RIGHT('000' + CAST(@NewId AS varchar(16)), 3), CAST(@NewId AS varchar(16)))
                    WHEN @NewId < 10000 THEN 'HD' + RIGHT('0000' + CAST(@NewId AS varchar(16)), 4)
                    ELSE 'HD' + CAST(@NewId AS varchar(16))
                END;

                UPDATE HOADON SET MaHoaDon = @MaHoaDon WHERE HoaDonID = @NewId;
                SELECT @NewId;";

            return await session.Connect.ExecuteScalarAsync<int>(
                query,
                new { BanID = banId, NhanVienID = nhanVienId, GhiChu = ghiChu, PhuThu = phuThu },
                session.Transaction);
        }

        public async Task CancelBillAsync(int hoaDonId, string? ghiChu)
        {
            string query = @"
                UPDATE HOADON
                SET TrangThai = N'Đã hủy',
                    ThoiGianRa = GETDATE(),
                    GhiChu = COALESCE(@GhiChu, GhiChu)
                WHERE HoaDonID = @HoaDonID";
            await session.Connect.ExecuteAsync(
                query, new { HoaDonID = hoaDonId, GhiChu = ghiChu }, session.Transaction);
        }

        public async Task RecalculateBillTotalsAsync(int hoaDonId)
        {
            string query = @"
                DECLARE @TongTienHang decimal(18, 2) = (
                    SELECT ISNULL(SUM(CAST(SoLuong AS decimal(18, 2)) * DonGia), 0)
                    FROM CHITIET_HOADON
                    WHERE HoaDonID = @HoaDonID
                );

                UPDATE HOADON
                SET TongTienHang = @TongTienHang,
                    TongThanhToan = CASE
                        WHEN (@TongTienHang + PhuThu + ThueVAT - GiamGia) < 0 THEN 0
                        ELSE (@TongTienHang + PhuThu + ThueVAT - GiamGia)
                    END
                WHERE HoaDonID = @HoaDonID;";

            await session.Connect.ExecuteAsync(query, new { HoaDonID = hoaDonId }, session.Transaction);
        }

        public async Task<int> ResolvePaymentMethodIdAsync(string methodName)
        {
            string normalized = methodName?.Trim().ToLowerInvariant() ?? string.Empty;
            string pattern = normalized.Contains("chuyển khoản") || normalized.Contains("vietqr") || normalized.Contains("qr")
                ? "%Chuyển khoản%"
                : normalized.Contains("thẻ") || normalized.Contains("card")
                    ? "%Thẻ%"
                    : "%Tiền mặt%";

            string findSql = @"
                SELECT TOP 1 PhuongThucID
                FROM PHUONGTHUCTHANHTOAN
                WHERE TenPTTT LIKE @Pattern
                ORDER BY PhuongThucID ASC;";

            var foundId = await session.Connect.ExecuteScalarAsync<int?>(findSql, new { Pattern = pattern }, session.Transaction);
            if (foundId.HasValue && foundId.Value > 0)
                return foundId.Value;

            var anyId = await session.Connect.ExecuteScalarAsync<int?>(
                "SELECT TOP 1 PhuongThucID FROM PHUONGTHUCTHANHTOAN ORDER BY PhuongThucID ASC;",
                transaction: session.Transaction);

            if (anyId.HasValue && anyId.Value > 0)
                return anyId.Value;

            string defaultName = string.IsNullOrWhiteSpace(methodName) ? "Tiền mặt" : methodName.Trim();
            return await session.Connect.ExecuteScalarAsync<int>(
                "INSERT INTO PHUONGTHUCTHANHTOAN (TenPTTT) VALUES (@TenPTTT); SELECT CAST(SCOPE_IDENTITY() AS int);",
                new { TenPTTT = defaultName },
                session.Transaction);
        }

        public async Task<int?> GetLatestShiftAssignmentIdAsync(int nhanVienId)
        {
            string sql = @"
                SELECT TOP 1 PhanCongID
                FROM PHANCONG_CA
                WHERE NhanVienID = @NhanVienID
                ORDER BY NgayLam DESC, PhanCongID DESC;";

            return await session.Connect.ExecuteScalarAsync<int?>(
                sql, new { NhanVienID = nhanVienId }, session.Transaction);
        }

        public Task<IEnumerable<PromotionDto>> GetPromotionsAsync(string? code = null)
        {
            // Khi thanh toán, giữ khóa đến hết transaction để hai máy không dùng chung lượt cuối.
            var source = code == null ? "dbo.KHUYENMAI km" : "dbo.KHUYENMAI km WITH (UPDLOCK, HOLDLOCK)";
            var usage = code == null ? $"CASE WHEN {Unreferenced} THEN 0 ELSE 1 END" : "0";
            var sql = $@"
                DECLARE @now datetime2 = DATEADD(hour, 7, SYSUTCDATETIME());
                SELECT KhuyenMaiID, MaKM, TenKM, LoaiKM, GiaTri, ISNULL(DieuKienToiThieu,0) AS DieuKienToiThieu,
                       NgayBatDau, NgayKetThuc, SoLuongToiDa, DaSuDung, CAST({usage} AS bit) AS HasBills,
                       MonTangID, SoLuongTang, gift.TenMonTang,
                       (SELECT FLOOR(MIN(n.SoLuongTon / r.SoLuongCan))
                        FROM dbo.DINHLUONG_MONAN r JOIN dbo.NGUYENLIEU n ON n.NguyenLieuID = r.NguyenLieuID
                        WHERE r.MonID = MonTangID) AS SoPhanTangConLai, CASE
                         WHEN TrangThai <> N'Đang áp dụng' THEN TrangThai
                         WHEN CONVERT(date,@now) < NgayBatDau THEN N'Chưa bắt đầu'
                         WHEN CONVERT(date,@now) > NgayKetThuc THEN N'Hết hạn'
                         WHEN DaSuDung >= SoLuongToiDa THEN N'Hết lượt'
                         WHEN MonTangID IS NOT NULL AND ISNULL(gift.TrangThaiMon, N'') <> N'Đang bán' THEN N'Hết món'
                         WHEN LoaiKM = N'Tặng món' AND MonTangID IS NULL THEN N'Thiếu món tặng'
                         -- Khung giờ của mã mẫu hiện chỉ có trong MoTa (Insert_Data.sql).
                         WHEN MaKM = 'TRUANHAU' AND (CONVERT(time,@now) < '11:00' OR CONVERT(time,@now) >= '13:00')
                           THEN N'Ngoài giờ'
                         ELSE TrangThai END AS TrangThai
                FROM {source}
                OUTER APPLY (
                    SELECT m.TenMon AS TenMonTang, m.TrangThai AS TrangThaiMon
                    FROM dbo.MONAN m WITH (HOLDLOCK) WHERE m.MonID = MonTangID
                ) gift " + (code == null ? "ORDER BY MaKM" : "WHERE MaKM = @Code");
            return session.Connect.QueryAsync<PromotionDto>(sql, new { Code = new DbString
                { Value = code, IsAnsi = true, Length = 10 } }, session.Transaction);
        }

        public async Task<bool> TryCreatePromotionAsync(CreatePromotionRequest request)
        {
            const string sql = @"
                INSERT INTO dbo.KHUYENMAI (MaKM, TenKM, LoaiKM, GiaTri, DieuKienToiThieu,
                    NgayBatDau, NgayKetThuc, SoLuongToiDa, MonTangID, SoLuongTang)
                SELECT @MaKM, @TenKM, @LoaiKM, @GiaTri, @DieuKienToiThieu,
                    @NgayBatDau, @NgayKetThuc, @SoLuongToiDa, @MonTangID, @SoLuongTang
                WHERE NOT EXISTS (SELECT 1 FROM dbo.KHUYENMAI WITH (UPDLOCK, HOLDLOCK) WHERE MaKM = @MaKM);";
            return await session.Connect.ExecuteAsync(sql, PromotionArgs(request), session.Transaction) == 1;
        }

        private const string Unreferenced = @"NOT EXISTS (SELECT 1 FROM dbo.HOADON h
            WHERE h.KhuyenMaiID = km.KhuyenMaiID OR h.KhuyenMaiTangID = km.KhuyenMaiID)";

        private static DynamicParameters PromotionArgs(CreatePromotionRequest request)
        {
            var args = new DynamicParameters(request);
            args.Add("MaKM", request.MaKM, System.Data.DbType.AnsiString, size: 10);
            args.Add("NgayBatDau", request.NgayBatDau.Date, System.Data.DbType.Date);
            args.Add("NgayKetThuc", request.NgayKetThuc.Date, System.Data.DbType.Date);
            return args;
        }

        public async Task<bool> TryUpdatePromotionAsync(int id, CreatePromotionRequest request)
        {
            var args = PromotionArgs(request);
            args.Add("id", id);
            return await session.Connect.ExecuteAsync($@"
                UPDATE km SET MaKM=@MaKM, TenKM=@TenKM, LoaiKM=@LoaiKM, GiaTri=@GiaTri,
                    DieuKienToiThieu=@DieuKienToiThieu, NgayBatDau=@NgayBatDau, NgayKetThuc=@NgayKetThuc,
                    SoLuongToiDa=@SoLuongToiDa, MonTangID=@MonTangID, SoLuongTang=@SoLuongTang
                FROM dbo.KHUYENMAI km WITH (UPDLOCK, HOLDLOCK)
                WHERE km.KhuyenMaiID=@id AND km.DaSuDung=0 AND {Unreferenced}
                    AND (km.MaKM <> 'TRUANHAU' OR @MaKM = km.MaKM)
                    AND NOT EXISTS (SELECT 1 FROM dbo.KHUYENMAI WITH (UPDLOCK, HOLDLOCK)
                                    WHERE MaKM=@MaKM AND KhuyenMaiID<>@id)",
                args, session.Transaction) == 1;
        }

        public async Task<string?> TryDeletePromotionAsync(int id) =>
            await session.Connect.QuerySingleOrDefaultAsync<string>($@"
                DELETE km OUTPUT DELETED.MaKM FROM dbo.KHUYENMAI km WITH (UPDLOCK, HOLDLOCK)
                WHERE km.KhuyenMaiID=@id AND km.DaSuDung=0 AND {Unreferenced}",
                new { id }, session.Transaction);

        public async Task<string?> SetPromotionPausedAsync(int id, bool paused)
        {
            return await session.Connect.QuerySingleOrDefaultAsync<string>(@"
                UPDATE dbo.KHUYENMAI SET TrangThai = CASE WHEN @paused=1 THEN N'Tạm ngưng' ELSE N'Đang áp dụng' END
                OUTPUT INSERTED.MaKM
                WHERE KhuyenMaiID=@id AND ((@paused=1 AND TrangThai=N'Đang áp dụng')
                    OR (@paused=0 AND TrangThai=N'Tạm ngưng' AND NgayKetThuc>=CONVERT(date, DATEADD(hour,7,SYSUTCDATETIME()))
                        AND (SoLuongToiDa IS NULL OR DaSuDung<SoLuongToiDa)))",
                new { id, paused }, session.Transaction);
        }

        public async Task<bool> TryRedeemPromotionAsync(int id) =>
            await session.Connect.ExecuteAsync(@"
                UPDATE dbo.KHUYENMAI SET DaSuDung = DaSuDung + 1
                WHERE KhuyenMaiID = @id AND (SoLuongToiDa IS NULL OR DaSuDung < SoLuongToiDa)",
                new { id }, session.Transaction) == 1;

        public async Task MarkBillAsPaidAsync(
            int hoaDonId,
            decimal tongTienHang,
            decimal phuThu,
            decimal giamGia,
            decimal thueVat,
            decimal tongThanhToan,
            string? ghiChu, int? khuyenMaiId, int? khuyenMaiTangId)
        {
            string sql = @"
                UPDATE HOADON
                SET KhuyenMaiID = @KhuyenMaiID,
                    KhuyenMaiTangID = @KhuyenMaiTangID,
                    TongTienHang = @TongTienHang,
                    PhuThu = @PhuThu,
                    GiamGia = @GiamGia,
                    ThueVAT = @ThueVAT,
                    TongThanhToan = @TongThanhToan,
                    ThoiGianRa = GETDATE(),
                    TrangThai = N'Đã thanh toán',
                    GhiChu = COALESCE(@GhiChu, GhiChu)
                WHERE HoaDonID = @HoaDonID;";

            await session.Connect.ExecuteAsync(sql, new
            {
                HoaDonID = hoaDonId,
                TongTienHang = tongTienHang,
                PhuThu = phuThu,
                KhuyenMaiID = khuyenMaiId,
                KhuyenMaiTangID = khuyenMaiTangId,
                GiamGia = giamGia,
                ThueVAT = thueVat,
                TongThanhToan = tongThanhToan,
                GhiChu = ghiChu
            }, session.Transaction);
        }

        public async Task InsertPaymentTransactionAsync(
            int hoaDonId,
            int phuongThucId,
            int? phanCongId,
            int nhanVienId,
            decimal soTien,
            decimal tienKhachDua,
            decimal tienThua,
            string? maGiaoDich,
            string? ghiChu)
        {
            string sql = @"
                INSERT INTO THANHTOAN (
                    HoaDonID, PhuongThucID, PhanCongID, NhanVienID,
                    SoTien, TienKhachDua, TienThua, MaGiaoDich, GhiChu, ThoiGianThanhToan, TrangThai
                )
                VALUES (
                    @HoaDonID, @PhuongThucID, @PhanCongID, @NhanVienID,
                    @SoTien, @TienKhachDua, @TienThua, @MaGiaoDich, @GhiChu, GETDATE(), N'Thành công'
                );";

            await session.Connect.ExecuteAsync(sql, new
            {
                HoaDonID = hoaDonId,
                PhuongThucID = phuongThucId,
                PhanCongID = phanCongId,
                NhanVienID = nhanVienId,
                SoTien = soTien,
                TienKhachDua = tienKhachDua,
                TienThua = tienThua,
                MaGiaoDich = maGiaoDich,
                GhiChu = ghiChu
            }, session.Transaction);
        }

        // Trong checkout giữ khóa đọc đến khi chốt giao dịch, kể cả khi quản lý đổi VAT đồng thời.
        public Task<VatSettings> GetVatSettingsAsync() => session.Connect.QuerySingleAsync<VatSettings>(@"
            SELECT BatVAT AS Enabled, ThueSuatVAT AS RatePercent, PhienBan AS Version
            FROM dbo.CAUHINH_HETHONG WITH (HOLDLOCK) WHERE CauHinhID=1", transaction: session.Transaction);

        public Task<VatSettings?> UpdateVatSettingsAsync(VatSettings settings) =>
            session.Connect.QuerySingleOrDefaultAsync<VatSettings>(@"
                UPDATE dbo.CAUHINH_HETHONG
                SET BatVAT=@Enabled, ThueSuatVAT=@RatePercent, PhienBan=PhienBan+1
                OUTPUT INSERTED.BatVAT AS Enabled, INSERTED.ThueSuatVAT AS RatePercent, INSERTED.PhienBan AS Version
                WHERE CauHinhID=1 AND PhienBan=@Version", settings, session.Transaction);

        public Task InsertTakeawayAsync(int hoaDonId, CreateTakeawayRequest request) =>
            session.Connect.ExecuteAsync(@"
                INSERT dbo.DON_MANGVE (HoaDonID, MaYeuCau, TenKhach, SoDienThoai, GhiChuBep)
                VALUES (@hoaDonId, @MaYeuCau, NULLIF(@name, N''), NULLIF(@phone, ''), NULLIF(@note, N''))",
                new { hoaDonId, request.MaYeuCau, name = request.TenKhach?.Trim(),
                    phone = request.NormalizedPhone(), note = request.GhiChuBep?.Trim() }, session.Transaction);

        public async Task<List<TakeawayDto>> GetTakeawaysAsync()
        {
            // Ngày kinh doanh theo giờ Việt Nam, kể cả khi SQL Server chạy UTC.
            var query = $@"
                SELECT h.*, t.TenKhach, t.SoDienThoai, t.GhiChuBep, t.TrangThaiGiao, t.TaoLuc, t.KetThucLuc,
                       d.ChiTietID, d.HoaDonID, d.MonID, m.TenMon, d.SoLuong, d.DonGia, d.SoLuong * d.DonGia AS ThanhTien
                FROM ({BillSelectSql}) h
                JOIN dbo.DON_MANGVE t ON t.HoaDonID = h.HoaDonID
                JOIN CHITIET_HOADON d ON d.HoaDonID = h.HoaDonID
                JOIN MONAN m ON m.MonID = d.MonID
                WHERE h.LoaiDon = N'Mang về' AND (t.KetThucLuc IS NULL OR t.KetThucLuc >=
                    TODATETIMEOFFSET(CONVERT(datetime2, CONVERT(date, SWITCHOFFSET(SYSDATETIMEOFFSET(), '+07:00'))), '+07:00'))
                ORDER BY t.TaoLuc, h.HoaDonID, d.ChiTietID";
            var orders = new Dictionary<int, TakeawayDto>();
            await session.Connect.QueryAsync<TakeawayDto, BillDetailDATA, TakeawayDto>(query, (order, item) =>
            {
                orders.TryAdd(order.HoaDonID, order);
                var current = orders[order.HoaDonID];
                current.Items.Add(item);
                return current;
            }, transaction: session.Transaction, splitOn: "ChiTietID");
            return orders.Values.ToList();
        }

        public async Task<bool> TransitionTakeawayAsync(int hoaDonId, string status) =>
            await session.Connect.ExecuteAsync(@"
                UPDATE dbo.DON_MANGVE SET TrangThaiGiao = @status,
                    KetThucLuc = CASE WHEN @status = N'Sẵn sàng nhận' THEN NULL ELSE SYSDATETIMEOFFSET() END
                WHERE HoaDonID = @hoaDonId AND KetThucLuc IS NULL AND
                    ((@status = N'Sẵn sàng nhận' AND TrangThaiGiao = N'Đang chuẩn bị')
                     OR (@status = N'Đã giao' AND TrangThaiGiao = N'Sẵn sàng nhận')
                     OR @status = N'Đã hủy')", new { hoaDonId, status }, session.Transaction) == 1;

    }
}
