namespace RestaurantAPI.DAO.Interface
{
    public interface IReservationRepository
    {
        Task MarkPendingReservationAsArrivedAsync(int banId);
    }
}
