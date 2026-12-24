using Dapper;
using RestaurantAPI.DAO.Interface;
using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Implement;

public sealed class RecipeRepository(DbSession session) : IRecipeRepository
{
    public async Task<List<RecipeIngredient>> GetRecipesAsync()
    {
        const string sql = """
            SELECT r.MonID, r.NguyenLieuID, r.SoLuongCan, n.SoLuongTon, n.TenNL, n.DonViTinh
            FROM DINHLUONG_MONAN r JOIN NGUYENLIEU n ON n.NguyenLieuID = r.NguyenLieuID
            ORDER BY r.MonID, r.NguyenLieuID;
            """;
        return (await session.Connect.QueryAsync<RecipeIngredient>(sql, transaction: session.Transaction)).ToList();
    }

    // Gọi món và checkout đã giữ HOLDLOCK trên MONAN. Đổi công thức phải chờ các lượt đó.
    public Task<bool> LockDishAsync(int monId) => session.Connect.ExecuteScalarAsync<bool>(
        "SELECT 1 FROM MONAN WITH (XLOCK, HOLDLOCK) WHERE MonID=@monId", new { monId }, session.Transaction);

    public async Task<List<RecipeLine>> ReadLinesAsync(int monId) =>
        (await session.Connect.QueryAsync<RecipeLine>(
            "SELECT NguyenLieuID, SoLuongCan FROM DINHLUONG_MONAN WITH (UPDLOCK, HOLDLOCK) WHERE MonID=@monId ORDER BY NguyenLieuID",
            new { monId }, session.Transaction)).ToList();

    public async Task ReplaceAsync(int monId, List<RecipeLine> lines)
    {
        await session.Connect.ExecuteAsync("DELETE FROM DINHLUONG_MONAN WHERE MonID=@monId",
            new { monId }, session.Transaction);
        if (lines.Count > 0)
            await session.Connect.ExecuteAsync(
                "INSERT INTO DINHLUONG_MONAN (MonID, NguyenLieuID, SoLuongCan) VALUES (@monId, @NguyenLieuID, @SoLuongCan)",
                lines.Select(r => new { monId, r.NguyenLieuID, r.SoLuongCan }), session.Transaction);
    }

    // Giữ khóa cập nhật trên nguyên liệu dùng chung trước khi thêm dòng hóa đơn.
    // Nếu làm ngược lại, hai bàn có thể chờ nhau khi tính tổng và trừ kho.
    public async Task LockOrderStockAsync(IReadOnlyList<int> monIds)
    {
        const string sql = """
            SELECT n.NguyenLieuID
            FROM NGUYENLIEU n WITH (UPDLOCK, ROWLOCK)
            WHERE n.NguyenLieuID IN (
                SELECT r.NguyenLieuID FROM DINHLUONG_MONAN r WITH (HOLDLOCK) WHERE r.MonID IN @monIds
            )
            ORDER BY n.NguyenLieuID;
            """;
        await session.Connect.QueryAsync<int>(sql, new { monIds }, session.Transaction);
    }

    private record Requirement(int MonID, int NguyenLieuID, decimal SoLuongCan);
    private record Movement(int NguyenLieuID, int MonID, int ChiTietID, decimal ThayDoi,
        decimal? DinhLuong = null, int? TuPhan = null, int? DenPhan = null);

    public async Task<bool> ConsumeAsync(int billId, IReadOnlyList<OrderedPortions> portions)
    {
        const string sql = """
            SELECT MonID, NguyenLieuID, SoLuongCan FROM DINHLUONG_MONAN WITH (HOLDLOCK)
            WHERE MonID IN @ids;
            """;
        var lines = await session.Connect.QueryAsync<Requirement>(sql,
            new { ids = portions.Select(p => p.MonID).Distinct().ToArray() }, session.Transaction);
        var changes = (from p in portions
                       join r in lines on p.MonID equals r.MonID
                       select new Movement(r.NguyenLieuID, p.MonID, p.ChiTietID, -r.SoLuongCan * p.Added,
                           r.SoLuongCan, p.Previous, checked(p.Previous + p.Added))).ToList();
        return await ApplyAsync(billId, changes);
    }

    public async Task<bool> ReturnAsync(int billId, int detailId, int quantityLeft)
    {
        // Hoàn phần gọi sau trước. Không hoàn món cũ chưa từng trừ kho hay dùng công thức mới.
        const string sql = """
            UPDATE BIENDONG_KHO
            SET DenPhan = CASE WHEN TuPhan > @quantityLeft THEN TuPhan ELSE @quantityLeft END
            OUTPUT inserted.NguyenLieuID, inserted.MonID, inserted.ChiTietID,
                   deleted.DenPhan - inserted.DenPhan AS SoPhan, inserted.DinhLuong
            WHERE HoaDonID=@billId AND ChiTietID=@detailId AND DenPhan > @quantityLeft AND DenPhan > TuPhan;
            """;
        var returned = await session.Connect.QueryAsync<(int Ingredient, int Dish, int Detail, int Count, decimal Unit)>(
            sql, new { billId, detailId, quantityLeft }, session.Transaction);
        return await ApplyAsync(billId, returned.Select(r =>
            new Movement(r.Ingredient, r.Dish, r.Detail, r.Unit * r.Count)).ToList());
    }

    private async Task<bool> ApplyAsync(int billId, List<Movement> changes)
    {
        if (changes.Count == 0) return false;
        if (session.Transaction == null) throw new InvalidOperationException("Cần transaction để cập nhật kho.");

        // Gộp tất cả món dùng chung nguyên liệu. Cùng thứ tự khóa trên các hóa đơn.
        const string update = """
            UPDATE NGUYENLIEU
            SET SoLuongTon = SoLuongTon + @delta,
                TrangThai = CASE WHEN SoLuongTon + @delta = 0 THEN N'Hết hàng'
                                 WHEN SoLuongTon + @delta <= DinhMucToiThieu THEN N'Cảnh báo hết'
                                 ELSE N'Đủ tồn kho' END
            WHERE NguyenLieuID = @id AND SoLuongTon >= -@delta;
            """;
        foreach (var group in changes.GroupBy(c => c.NguyenLieuID).OrderBy(g => g.Key))
        {
            var args = new { id = group.Key, delta = group.Sum(c => c.ThayDoi) };
            if (await session.Connect.ExecuteAsync(update, args, session.Transaction) != 1)
                throw new InsufficientStockException();
        }
        const string insert = """
            INSERT INTO BIENDONG_KHO (MaLan, HoaDonID, NguyenLieuID, MonID, ChiTietID, ThayDoi, DinhLuong, TuPhan, DenPhan)
            VALUES (@batch, @billId, @NguyenLieuID, @MonID, @ChiTietID, @ThayDoi, @DinhLuong, @TuPhan, @DenPhan);
            """;
        var batch = Guid.NewGuid();
        await session.Connect.ExecuteAsync(insert, changes.Select(c => new
        {
            batch, billId, c.NguyenLieuID, c.MonID, c.ChiTietID, c.ThayDoi, c.DinhLuong, c.TuPhan, c.DenPhan
        }), session.Transaction);
        return true;
    }
}
