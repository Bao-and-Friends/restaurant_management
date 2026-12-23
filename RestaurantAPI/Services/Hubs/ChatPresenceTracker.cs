using RestaurantShared.DTOs;

namespace RestaurantAPI.Services.Hubs;

// Dùng chung cho các phiên Hub và API danh bạ trong cùng tiến trình.
public sealed class ChatPresenceTracker
{
    private readonly object _gate = new();
    private readonly Dictionary<string, HashSet<string>> _connections = new(StringComparer.OrdinalIgnoreCase);
    private long _version;

    public ChatPresenceNotification? Connect(string maNV, string connectionId)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(maNV, out var ids))
                _connections[maNV] = ids = [];

            if (!ids.Add(connectionId) || ids.Count > 1) return null;
            return new(maNV, true, ++_version);
        }
    }

    public ChatPresenceNotification? Disconnect(string maNV, string connectionId)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(maNV, out var ids)
                || !ids.Remove(connectionId) || ids.Count != 0) return null;

            _connections.Remove(maNV);
            return new(maNV, false, ++_version);
        }
    }

    public void ApplyTo(List<ChatContactDto> contacts)
    {
        lock (_gate)
        {
            for (int i = 0; i < contacts.Count; i++)
            {
                contacts[i] = contacts[i] with
                {
                    IsOnline = _connections.ContainsKey(contacts[i].MaNV),
                    PresenceVersion = _version
                };
            }
        }
    }
}
