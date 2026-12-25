-- Kiểm tra chỉ đọc. Trả metadata và số lượng vấn đề, không in bản ghi nghiệp vụ.
SET NOCOUNT ON;
DECLARE @ExpectedTables table (Name sysname PRIMARY KEY);
INSERT INTO @ExpectedTables VALUES
    ('CAUHINH_HETHONG'),('NHANVIEN'),('TAIKHOAN'),('CA_LAMVIEC'),('PHANCONG_CA'),('BAN'),
    ('KHACHHANG'),('DATBAN'),('DANHMUCMON'),('MONAN'),('KHUYENMAI'),
    ('HOADON'),('CHITIET_HOADON'),('LICHSU_DIEUCHINH'),('THONGBAO_DADOC'),('PHUONGTHUCTHANHTOAN'),
    ('THANHTOAN'),('NHATKY_HOATDONG'),('DINHLUONG_MONAN'),('BIENDONG_KHO'),('NGUYENLIEU'),('PHIEUNHAP_KHO'),
    ('CHITIET_NHAPKHO'),('TINNHAN');

SELECT DB_NAME() AS DatabaseName;
SELECT Name AS MissingTable FROM @ExpectedTables
WHERE OBJECT_ID(N'dbo.' + QUOTENAME(Name), N'U') IS NULL;

SELECT t.name AS TableName,c.name AS ColumnName,TYPE_NAME(c.user_type_id) AS SqlType,
       c.max_length AS MaxBytes,c.precision,c.scale,c.is_nullable,c.is_identity,dc.definition AS DefaultDefinition
FROM @ExpectedTables e
JOIN sys.tables t ON t.name=e.Name AND t.schema_id=SCHEMA_ID(N'dbo')
JOIN sys.columns c ON c.object_id=t.object_id
LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id
ORDER BY t.name,c.column_id;

SELECT t.name AS TableName,i.name AS IndexName,i.type_desc,i.is_unique,i.is_primary_key,
       i.is_unique_constraint,i.filter_definition,i.is_disabled,
       c.name AS ColumnName,ic.key_ordinal,ic.is_descending_key,ic.is_included_column
FROM @ExpectedTables e
JOIN sys.tables t ON t.name=e.Name AND t.schema_id=SCHEMA_ID(N'dbo')
JOIN sys.indexes i ON i.object_id=t.object_id AND i.index_id>0
JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
ORDER BY t.name,i.index_id,ic.index_column_id;

SELECT t.name AS TableName,f.name AS ForeignKey,
       COL_NAME(fc.parent_object_id,fc.parent_column_id) AS ColumnName,
       OBJECT_NAME(fc.referenced_object_id) AS ReferencedTable,
       COL_NAME(fc.referenced_object_id,fc.referenced_column_id) AS ReferencedColumn,
       f.delete_referential_action_desc,f.is_disabled,f.is_not_trusted
FROM @ExpectedTables e
JOIN sys.tables t ON t.name=e.Name AND t.schema_id=SCHEMA_ID(N'dbo')
JOIN sys.foreign_keys f ON f.parent_object_id=t.object_id
JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id
ORDER BY t.name,f.name,fc.constraint_column_id;

SELECT t.name AS TableName,c.name AS CheckName,c.definition,c.is_disabled,c.is_not_trusted
FROM @ExpectedTables e
JOIN sys.tables t ON t.name=e.Name AND t.schema_id=SCHEMA_ID(N'dbo')
JOIN sys.check_constraints c ON c.parent_object_id=t.object_id
ORDER BY t.name,c.name;

SELECT s.name AS SequenceName,s.start_value,s.increment,s.current_value,s.last_used_value,s.is_exhausted
FROM sys.sequences s WHERE s.schema_id=SCHEMA_ID(N'dbo')
AND s.name IN (N'seq_MaNV',N'seq_MaBan',N'seq_MaMon');

DECLARE @Problems table (CheckName nvarchar(100), IssueCount bigint);
INSERT INTO @Problems
SELECT N'Thiếu bảng',COUNT_BIG(*) FROM @ExpectedTables WHERE OBJECT_ID(N'dbo.'+QUOTENAME(Name), N'U') IS NULL
UNION ALL
SELECT N'Thiếu PK',COUNT_BIG(*) FROM @ExpectedTables e
JOIN sys.tables t ON t.name=e.Name AND t.schema_id=SCHEMA_ID(N'dbo')
WHERE NOT EXISTS (SELECT 1 FROM sys.key_constraints k WHERE k.parent_object_id=t.object_id AND k.type='PK')
UNION ALL
SELECT N'FK hoặc CHECK bị tắt/chưa xác thực',COUNT_BIG(*) FROM (
    SELECT parent_object_id FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1
    UNION ALL
    SELECT parent_object_id FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1
) c WHERE EXISTS (SELECT 1 FROM @ExpectedTables e WHERE OBJECT_ID(N'dbo.'+QUOTENAME(e.Name))=c.parent_object_id)
UNION ALL
SELECT N'Thiếu sequence hoặc đã hết mã',3-COUNT_BIG(*) FROM sys.sequences
WHERE schema_id=SCHEMA_ID(N'dbo') AND is_exhausted=0 AND name IN ('seq_MaNV','seq_MaBan','seq_MaMon')
UNION ALL
SELECT N'Thiếu index khóa hóa đơn đang mở',CASE WHEN EXISTS (
    SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.HOADON')
    AND name=N'UX_HOADON_BAN_DANGMO' AND is_unique=1 AND has_filter=1 AND is_disabled=0
) THEN 0 ELSE 1 END;

IF NOT EXISTS (SELECT 1 FROM @Problems WHERE CheckName=N'Thiếu bảng' AND IssueCount>0)
   AND COL_LENGTH(N'dbo.HOADON',N'BanID') IS NOT NULL
   AND COL_LENGTH(N'dbo.HOADON',N'LoaiDon') IS NOT NULL
   AND COL_LENGTH(N'dbo.HOADON',N'ThoiGianVao') IS NOT NULL
   AND COL_LENGTH(N'dbo.CHITIET_HOADON',N'ThoiGianGoi') IS NOT NULL
   AND COL_LENGTH(N'dbo.TAIKHOAN',N'Email') IS NOT NULL
BEGIN
    INSERT INTO @Problems
    EXEC sys.sp_executesql N'
        SELECT N''Bàn có nhiều hóa đơn đang mở'',COUNT_BIG(*) FROM
            (SELECT BanID FROM dbo.HOADON WHERE BanID IS NOT NULL AND TrangThai=N''Chưa thanh toán''
             GROUP BY BanID HAVING COUNT(*)>1) b
        UNION ALL
        SELECT N''Chênh trạng thái bàn và hóa đơn đang mở'',COUNT_BIG(*) FROM dbo.BAN b
        WHERE (b.TrangThai=N''Có Khách'' AND NOT EXISTS
            (SELECT 1 FROM dbo.HOADON h WHERE h.BanID=b.BanID AND h.TrangThai=N''Chưa thanh toán''))
           OR (b.TrangThai<>N''Có Khách'' AND EXISTS
            (SELECT 1 FROM dbo.HOADON h WHERE h.BanID=b.BanID AND h.TrangThai=N''Chưa thanh toán''))
        UNION ALL
        SELECT N''Hóa đơn mở lệch tổng tiền hàng'',COUNT_BIG(*) FROM dbo.HOADON h
        OUTER APPLY (SELECT SUM(CAST(c.SoLuong AS decimal(18,2))*c.DonGia) AS Total
                     FROM dbo.CHITIET_HOADON c WHERE c.HoaDonID=h.HoaDonID) ct
        WHERE h.TrangThai=N''Chưa thanh toán'' AND h.TongTienHang<>COALESCE(ct.Total,0)
        UNION ALL
        SELECT N''Chi tiết hóa đơn mất hóa đơn hoặc món'',COUNT_BIG(*) FROM dbo.CHITIET_HOADON c
        LEFT JOIN dbo.HOADON h ON h.HoaDonID=c.HoaDonID LEFT JOIN dbo.MONAN m ON m.MonID=c.MonID
        WHERE h.HoaDonID IS NULL OR m.MonID IS NULL
        UNION ALL
        SELECT N''Chi tiết nhập mất phiếu hoặc nguyên liệu'',COUNT_BIG(*) FROM dbo.CHITIET_NHAPKHO c
        LEFT JOIN dbo.PHIEUNHAP_KHO p ON p.PhieuNhapID=c.PhieuNhapID
        LEFT JOIN dbo.NGUYENLIEU n ON n.NguyenLieuID=c.NguyenLieuID
        WHERE p.PhieuNhapID IS NULL OR n.NguyenLieuID IS NULL;';
END
ELSE
    INSERT INTO @Problems VALUES (N'Thiếu bảng hoặc cột cần để kiểm tra nghiệp vụ',1);

SELECT CheckName,IssueCount FROM @Problems ORDER BY IssueCount DESC,CheckName;
IF EXISTS (SELECT 1 FROM @Problems WHERE IssueCount>0)
    THROW 51300, N'Có vấn đề cần đối chiếu. Xem kết quả kiểm tra phía trên.',1;
