using System.Collections.Concurrent;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Helpers;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// Quản lý toàn bộ ClientSession đang kết nối, hỗ trợ truy vấn theo
/// phòng / tầng / tòa / vai trò - phục vụ broadcast đa cấp.
/// </summary>
public class SessionManager
{
    private readonly ConcurrentDictionary<Guid, ClientSession> _sessions = new();

    public event Action<ClientSession>? SessionAdded;
    public event Action<ClientSession>? SessionRemoved;
    public event Action<ClientSession>? SessionUpdated;

    public int Count => _sessions.Count;

    public IEnumerable<ClientSession> All() => _sessions.Values.ToList();

    public void Add(ClientSession s)
    {
        _sessions[s.Id] = s;
        SessionAdded?.Invoke(s);
    }

    public void Remove(Guid id)
    {
        if (_sessions.TryRemove(id, out var s)) SessionRemoved?.Invoke(s);
    }

    public void NotifyUpdated(ClientSession s) => SessionUpdated?.Invoke(s);

    // ----- Truy vấn theo phạm vi -----

    public IEnumerable<ClientSession> InRoom(string room)
        => _sessions.Values.Where(s => s.Room.Equals(room, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<ClientSession> InBuilding(string building)
        => _sessions.Values.Where(s => s.Building.Equals(building, StringComparison.OrdinalIgnoreCase));

    public IEnumerable<ClientSession> OnFloor(string building, int floor)
        => _sessions.Values.Where(s =>
            s.Building.Equals(building, StringComparison.OrdinalIgnoreCase) && s.Floor == floor);

    public IEnumerable<ClientSession> InRoomRange(string from, string to)
        => _sessions.Values.Where(s => RoomCode.IsInRange(s.Room, from, to));

    public IEnumerable<ClientSession> ByRole(UserRole role)
        => _sessions.Values.Where(s => s.Role == role);

    public IEnumerable<ClientSession> Managers() => ByRole(UserRole.Manager);
    public IEnumerable<ClientSession> Security() => ByRole(UserRole.Security);
    public IEnumerable<ClientSession> Students() => ByRole(UserRole.Student);
}
