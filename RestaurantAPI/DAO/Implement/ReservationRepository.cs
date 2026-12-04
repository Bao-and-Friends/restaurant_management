using Dapper;
using RestaurantAPI.DAO.Interface;

namespace RestaurantAPI.DAO.Implement
{
    public class ReservationRepository(DbSession session) : IReservationRepository
    {
        public async Task MarkPendingReservationAsArrivedAsync(int banId)
        {
            string query = @"
                UPDATE DATBAN
                SET TrangThai = N'Đã nhận bàn'
                WHERE DatBanID = (
                    SELECT TOP 1 DatBanID
                    FROM DATBAN
                    WHERE BanID = @BanID AND TrangThai = N'Chờ nhận'
                    ORDER BY ThoiGianDat ASC
                )";
            await session.Connect.ExecuteAsync(query, new { BanID = banId }, session.Transaction);
        }
    }
}
