using Dapper;
using RestaurantAPI.DAO.Interface;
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
                    m.DonViTinh, 
                    d.TenDanhMuc, 
                    m.MoTa,
                    m.TrangThai
                FROM MONAN m
                JOIN DANHMUCMON d ON m.DanhMucID = d.DanhMucID";
            return await session.Connect.QueryAsync<DishDATA>(query, transaction: session.Transaction);
        }
    }
}
