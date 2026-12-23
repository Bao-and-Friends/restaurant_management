using RestaurantShared.DTOs;

namespace RestaurantAPI.DAO.Interface
{
    public interface IReservationRepository
    {
        Task<bool> TryInsertAsync(int banId, int nhanVienId, ReserveTableRequest request);
        Task MarkPendingReservationAsArrivedAsync(int banId);
    }
}
