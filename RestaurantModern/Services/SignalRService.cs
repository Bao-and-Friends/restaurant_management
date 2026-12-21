using System.Net.Http;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantShared.DTOs;

namespace RestaurantModern.Services;

public class SignalRService
{
    private readonly string _hubUrl;
    private HubConnection? _connection;
    private Func<string?> _tokenProvider = () => null;

    public bool IsConnected => _connection?.State == HubConnectionState.Connected;

    public event Action<TableStatusNotification>? TableStatusChanged;
    public event Action<BillOrderUpdatedNotification>? BillOrderUpdated;
    public event Action? DishCatalogChanged;
    public event Action<NewAccountNotification>? NewAccountCreated;
    public event Action? StaffUpdated;
    public event Action? StaffAccessChanged;
    public event Action<ChatMessageNotification>? ChatMessageReceived;
    public event Action<bool>? ConnectionStateChanged;

    public SignalRService(string hubUrl = "https://localhost:7216/hubs/restaurant")
    {
        _hubUrl = hubUrl;
    }

    public async Task StartAsync(Func<string?> tokenProvider)
    {
        _tokenProvider = tokenProvider;
        await StopAsync();

        var token = _tokenProvider();
        if (string.IsNullOrWhiteSpace(token))
            return;

        _connection = new HubConnectionBuilder()
            .WithUrl(_hubUrl, options =>
            {
                options.AccessTokenProvider = () => Task.FromResult(_tokenProvider());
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

        _connection.On<TableStatusNotification>("TableStatusChanged", n => TableStatusChanged?.Invoke(n));
        _connection.On<BillOrderUpdatedNotification>("BillOrderUpdated", n => BillOrderUpdated?.Invoke(n));
        _connection.On("DishCatalogChanged", () => DishCatalogChanged?.Invoke());
        _connection.On<NewAccountNotification>("NewAccCreated", n => NewAccountCreated?.Invoke(n));
        _connection.On("StaffUpdated", () => StaffUpdated?.Invoke());
        _connection.On("StaffAccessChanged", () => StaffAccessChanged?.Invoke());
        _connection.On<ChatMessageNotification>("ChatMessageReceived", n => ChatMessageReceived?.Invoke(n));

        _connection.Reconnected += _ =>
        {
            ConnectionStateChanged?.Invoke(true);
            DishCatalogChanged?.Invoke();
            StaffUpdated?.Invoke();
            return Task.CompletedTask;
        };

        _connection.Closed += _ =>
        {
            ConnectionStateChanged?.Invoke(false);
            return Task.CompletedTask;
        };

        try
        {
            await _connection.StartAsync();
            ConnectionStateChanged?.Invoke(true);
        }
        catch
        {
            ConnectionStateChanged?.Invoke(false);
        }
    }

    public async Task StopAsync()
    {
        var conn = _connection;
        _connection = null;
        if (conn == null) return;

        try
        {
            await conn.StopAsync();
        }
        catch { }
        finally
        {
            try { await conn.DisposeAsync(); } catch { }
            ConnectionStateChanged?.Invoke(false);
        }
    }
}
