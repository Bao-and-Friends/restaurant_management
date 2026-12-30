using System.Net.Http;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantShared.DTOs;

namespace RestaurantModern.Services;

public class SignalRService
{
    private readonly string _hubUrl;
    private HubConnection? _connection;
    private CancellationTokenSource? _lifetime;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public event Action<TableStatusNotification>? TableStatusChanged;
    public event Action<OrderNotice>? NewOrder;
    public event Action<int>? OrderRead;
    public event Action<VatSettings>? VatChanged;
    public event Action? ActivityLogChanged;
    public event Action? PromotionsChanged;
    public event Action<BillOrderUpdatedNotification>? BillOrderUpdated;
    public event Action? DishCatalogChanged;
    public event Action<NewAccountNotification>? NewAccountCreated;
    public event Action? StaffUpdated;
    public event Action? StaffAccessChanged;
    public event Action<ChatMessageNotification>? ChatMessageReceived;
    public event Action<ChatPresenceNotification>? ChatPresenceChanged;
    public event Action<bool>? ConnectionStateChanged;

    public SignalRService(string hubUrl = "https://localhost:7216/hubs/restaurant")
    {
        _hubUrl = hubUrl;
    }

    public async Task StartAsync(Func<Task<string?>> tokenProvider)
    {
        await StopAsync();

        if (string.IsNullOrWhiteSpace(await tokenProvider()))
            return;

        _lifetime = new CancellationTokenSource();
        var lifetime = _lifetime.Token;
        var connection = new HubConnectionBuilder()
            .WithUrl(_hubUrl, options =>
            {
                options.AccessTokenProvider = async () => lifetime.IsCancellationRequested ? null : await tokenProvider();
                options.HttpMessageHandlerFactory = handler =>
                {
                    if (handler is HttpClientHandler clientHandler)
                    {
                        clientHandler.ServerCertificateCustomValidationCallback =
                            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
                    }
                    return handler;
                };
                options.WebSocketConfiguration = ws =>
                {
                    ws.RemoteCertificateValidationCallback = (_, _, _, _) => true;
                };
            })
            .WithAutomaticReconnect([TimeSpan.Zero, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)])
            .Build();
        _connection = connection;

        connection.On<TableStatusNotification>("TableStatusChanged", n => TableStatusChanged?.Invoke(n));
        connection.On<OrderNotice>("NewOrder", n => NewOrder?.Invoke(n));
        connection.On<int>("OrderRead", id => OrderRead?.Invoke(id));
        connection.On<VatSettings>("VatChanged", settings => VatChanged?.Invoke(settings));
        connection.On<bool>("ActivityLogChanged", _ => ActivityLogChanged?.Invoke());
        connection.On<bool>("PromotionsChanged", _ => PromotionsChanged?.Invoke());
        connection.On<BillOrderUpdatedNotification>("BillOrderUpdated", n => BillOrderUpdated?.Invoke(n));
        connection.On("DishCatalogChanged", () => DishCatalogChanged?.Invoke());
        connection.On<NewAccountNotification>("NewAccCreated", n => NewAccountCreated?.Invoke(n));
        connection.On("StaffUpdated", () => StaffUpdated?.Invoke());
        connection.On("StaffAccessChanged", () =>
        {
            if (!lifetime.IsCancellationRequested) StaffAccessChanged?.Invoke();
        });
        connection.On<ChatMessageNotification>("ChatMessageReceived", n =>
        {
            if (!lifetime.IsCancellationRequested) ChatMessageReceived?.Invoke(n);
        });
        connection.On<ChatPresenceNotification>("ChatPresenceChanged", n =>
        {
            if (!lifetime.IsCancellationRequested) ChatPresenceChanged?.Invoke(n);
        });

        connection.Reconnecting += _ =>
        {
            if (!lifetime.IsCancellationRequested) ConnectionStateChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        connection.Reconnected += _ =>
        {
            if (!lifetime.IsCancellationRequested) NotifyConnected(refresh: true);
            return Task.CompletedTask;
        };

        connection.Closed += async _ =>
        {
            if (lifetime.IsCancellationRequested) return;
            ConnectionStateChanged?.Invoke(false);
            await ConnectAsync(retry: true);
        };

        await ConnectAsync(retry: false);

        // AutomaticReconnect không xử lý lần kết nối đầu tiên hoặc khi đã hết lượt thử.
        async Task ConnectAsync(bool retry)
        {
            var delay = TimeSpan.FromSeconds(3);
            while (!lifetime.IsCancellationRequested && !string.IsNullOrWhiteSpace(await tokenProvider()))
            {
                try
                {
                    if (retry) await Task.Delay(delay, lifetime);
                    await connection.StartAsync(lifetime);
                }
                catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { return; }
                catch (Exception)
                {
                    if (lifetime.IsCancellationRequested) return;
                    if (!retry) ConnectionStateChanged?.Invoke(false);
                    else delay = TimeSpan.FromSeconds(Math.Min(30, delay.TotalSeconds * 2));
                    retry = true;
                    continue;
                }
                if (!lifetime.IsCancellationRequested) NotifyConnected(refresh: retry);
                return;
            }
        }
    }

    private void NotifyConnected(bool refresh)
    {
        ConnectionStateChanged?.Invoke(true);
        if (!refresh) return;
        DishCatalogChanged?.Invoke();
        StaffUpdated?.Invoke();
    }

    public async Task StopAsync()
    {
        var conn = _connection;
        var lifetime = _lifetime;
        _connection = null;
        _lifetime = null;
        if (conn == null) return;

        lifetime?.Cancel();
        ConnectionStateChanged?.Invoke(false);
        try
        {
            await conn.StopAsync();
        }
        catch { }
        finally
        {
            try { await conn.DisposeAsync(); } catch { }
            lifetime?.Dispose();
        }
    }
}
