using System.Text.Json;
using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;
using RestaurantShared.Models.SQLData;

namespace RestaurantAPI.DAO.Implement
{
    public class DishRepository(DbSession session) : IDishRepository
    {
        public async Task<IEnumerable<DishDATA>> GetAllDishesAsync()
        {
            string query = @"
                SELECT 
                    m.MonID, 
                    m.MaMon, 
                    m.TenMon, 
                    m.DonGia, 
                    ISNULL(m.DonViTinh, N'') AS DonViTinh,
                    m.DanhMucID,
                    d.TenDanhMuc, 
                    ISNULL(m.MoTa, N'') AS MoTa,
                    m.TrangThai
                FROM MONAN m
                JOIN DANHMUCMON d ON m.DanhMucID = d.DanhMucID";
            return await session.Connect.QueryAsync<DishDATA>(query, transaction: session.Transaction);
        }

        public async Task<IEnumerable<DishCategoryDATA>> GetCategoriesAsync()
        {
            string query = "SELECT DanhMucID, TenDanhMuc FROM DANHMUCMON ORDER BY DanhMucID";
            return await session.Connect.QueryAsync<DishCategoryDATA>(query, transaction: session.Transaction);
        }

        public async Task<(List<string> ExistingTenMons, List<string> ExistingMaMons, List<int> ExistingCategoryIds)> GetDishConflictsAndCategoriesAsync(
            IReadOnlyList<string> tenMons,
            IReadOnlyList<string> maMons,
            IReadOnlyList<int> danhMucIds)
        {
            var existingTenMons = new List<string>();
            var existingMaMons = new List<string>();
            var existingCategoryIds = new List<int>();

            if (tenMons.Count > 0)
            {
                string sqlTen = "SELECT TenMon FROM MONAN WHERE TenMon IN @TenMons";
                existingTenMons = (await session.Connect.QueryAsync<string>(
                    sqlTen, new { TenMons = tenMons }, session.Transaction)).ToList();
            }

            if (maMons.Count > 0)
            {
                string sqlMa = "SELECT MaMon FROM MONAN WHERE MaMon IN @MaMons";
                existingMaMons = (await session.Connect.QueryAsync<string>(
                    sqlMa, new { MaMons = maMons }, session.Transaction)).ToList();
            }

            if (danhMucIds.Count > 0)
            {
                string sqlCat = "SELECT DanhMucID FROM DANHMUCMON WHERE DanhMucID IN @DanhMucIds";
                existingCategoryIds = (await session.Connect.QueryAsync<int>(
                    sqlCat, new { DanhMucIds = danhMucIds }, session.Transaction)).ToList();
            }

            return (existingTenMons, existingMaMons, existingCategoryIds);
        }

        public async Task<List<DishDATA>> AddDishesAsync(IReadOnlyList<AddDishRequest> requests)
        {
            if (requests.Count == 0)
                return [];

            var payload = requests.Select(r => new
            {
                MaMon = string.IsNullOrWhiteSpace(r.MaMon) ? null : r.MaMon.Trim(),
                TenMon = r.TenMon.Trim(),
                DonGia = r.DonGia,
                DonViTinh = string.IsNullOrWhiteSpace(r.DonViTinh) ? "Phần" : r.DonViTinh.Trim(),
                MoTa = string.IsNullOrWhiteSpace(r.MoTa) ? null : r.MoTa.Trim(),
                DanhMucID = r.DanhMucID,
                TrangThai = string.IsNullOrWhiteSpace(r.TrangThai) ? "Đang bán" : r.TrangThai.Trim()
            });

            string jsonData = JsonSerializer.Serialize(payload);

            string query = @"
                DECLARE @InsertedIds TABLE (MonID INT);

                INSERT INTO MONAN (MaMon, TenMon, DonGia, DonViTinh, MoTa, DanhMucID, TrangThai)
                OUTPUT INSERTED.MonID INTO @InsertedIds
                SELECT j.MaMon, j.TenMon, j.DonGia, j.DonViTinh, j.MoTa, j.DanhMucID, j.TrangThai
                FROM OPENJSON(@JsonData)
                WITH (
                    MaMon     VARCHAR(10)    '$.MaMon',
                    TenMon    NVARCHAR(100)  '$.TenMon',
                    DonGia    DECIMAL(18, 2) '$.DonGia',
                    DonViTinh NVARCHAR(30)   '$.DonViTinh',
                    MoTa      NVARCHAR(500)  '$.MoTa',
                    DanhMucID INT            '$.DanhMucID',
                    TrangThai NVARCHAR(30)   '$.TrangThai'
                ) AS j
                WHERE j.MaMon IS NOT NULL;

                INSERT INTO MONAN (MaMon, TenMon, DonGia, DonViTinh, MoTa, DanhMucID, TrangThai)
                OUTPUT INSERTED.MonID INTO @InsertedIds
                SELECT 'M' + FORMAT(NEXT VALUE FOR seq_MaMon, '000'), j.TenMon, j.DonGia, j.DonViTinh, j.MoTa, j.DanhMucID, j.TrangThai
                FROM OPENJSON(@JsonData)
                WITH (
                    MaMon     VARCHAR(10)    '$.MaMon',
                    TenMon    NVARCHAR(100)  '$.TenMon',
                    DonGia    DECIMAL(18, 2) '$.DonGia',
                    DonViTinh NVARCHAR(30)   '$.DonViTinh',
                    MoTa      NVARCHAR(500)  '$.MoTa',
                    DanhMucID INT            '$.DanhMucID',
                    TrangThai NVARCHAR(30)   '$.TrangThai'
                ) AS j
                WHERE j.MaMon IS NULL;

                SELECT
                    m.MonID,
                    m.MaMon,
                    m.TenMon,
                    m.DonGia,
                    ISNULL(m.DonViTinh, N'') AS DonViTinh,
                    m.DanhMucID,
                    d.TenDanhMuc,
                    ISNULL(m.MoTa, N'') AS MoTa,
                    m.TrangThai
                FROM MONAN m
                JOIN DANHMUCMON d ON m.DanhMucID = d.DanhMucID
                WHERE m.MonID IN (SELECT MonID FROM @InsertedIds);";

            var inserted = await session.Connect.QueryAsync<DishDATA>(
                query,
                new { JsonData = jsonData },
                session.Transaction);

            return inserted.ToList();
        }

        public async Task<List<DishDATA>> GetDishesForOrderingAsync(IReadOnlyList<int> monIds)
        {
            if (monIds.Count == 0)
                return [];

            // Keep shared locks until the bill transaction commits so a status update cannot overtake the check.
            string query = @"
                SELECT MonID, MaMon, TenMon, DonGia, ISNULL(DonViTinh, N'') AS DonViTinh, DanhMucID, ISNULL(MoTa, N'') AS MoTa, TrangThai
                FROM MONAN WITH (HOLDLOCK)
                WHERE MonID IN @MonIds";
            var rows = await session.Connect.QueryAsync<DishDATA>(
                query, new { MonIds = monIds }, session.Transaction);
            return rows.ToList();
        }

        public async Task<DishDATA?> GetDishByIdAsync(int monId)
        {
            string query = @"
                SELECT
                    m.MonID, m.MaMon, m.TenMon, m.DonGia,
                    ISNULL(m.DonViTinh, N'') AS DonViTinh,
                    m.DanhMucID, d.TenDanhMuc,
                    ISNULL(m.MoTa, N'') AS MoTa, m.TrangThai
                FROM MONAN m
                JOIN DANHMUCMON d ON m.DanhMucID = d.DanhMucID
                WHERE m.MonID = @MonID;";

            return await session.Connect.QueryFirstOrDefaultAsync<DishDATA>(
                query, new { MonID = monId }, session.Transaction);
        }

        public async Task<bool> IsDishNameUsedByOtherAsync(int monId, string tenMon)
        {
            return await session.Connect.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM MONAN WHERE TenMon = @TenMon AND MonID <> @MonID",
                new { MonID = monId, TenMon = tenMon },
                session.Transaction) > 0;
        }

        public async Task<bool> CategoryExistsAsync(int danhMucId)
        {
            return await session.Connect.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM DANHMUCMON WHERE DanhMucID = @DanhMucID",
                new { DanhMucID = danhMucId },
                session.Transaction) > 0;
        }

        public async Task<DishDATA?> UpdateDishAsync(int monId, UpdateDishRequest request)
        {
            string sql = @"
                UPDATE MONAN
                SET TenMon = @TenMon,
                    DonGia = @DonGia,
                    DanhMucID = @DanhMucID,
                    DonViTinh = @DonViTinh,
                    MoTa = @MoTa,
                    TrangThai = COALESCE(@TrangThai, TrangThai)
                WHERE MonID = @MonID;";

            await session.Connect.ExecuteAsync(sql, new
            {
                MonID = monId,
                TenMon = request.TenMon.Trim(),
                request.DonGia,
                request.DanhMucID,
                DonViTinh = string.IsNullOrWhiteSpace(request.DonViTinh) ? "Phần" : request.DonViTinh.Trim(),
                MoTa = string.IsNullOrWhiteSpace(request.MoTa) ? null : request.MoTa.Trim(),
                TrangThai = string.IsNullOrWhiteSpace(request.TrangThai) ? null : request.TrangThai.Trim()
            }, session.Transaction);

            return await GetDishByIdAsync(monId);
        }
    }
}
