namespace RestaurantAPI.Services.Interface.IHubs;

public interface IDishNotifier
{
    Task NotifyDishCatalogChangedAsync();
}
