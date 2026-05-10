using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// Lớp gửi broadcast theo phạm vi (Room / Floor / Building / All / RoomRange)
/// dựa trên SessionManager. Sử dụng cho cảnh báo TCP unicast tới nhiều phiên.
/// </summary>
public class BroadcastManager
{
    private readonly SessionManager _sessions;
    public event Action<string>? OnLog;

    public BroadcastManager(SessionManager sessions)
    {
        _sessions = sessions;
    }

    public Task SendToScopeAsync(Packet p) => p.Scope switch
    {
        AlertScope.Room => SendToManyAsync(_sessions.InRoom(p.Room), p),
        AlertScope.Floor => SendToManyAsync(_sessions.OnFloor(p.Building, p.Floor), p),
        AlertScope.Building => SendToManyAsync(_sessions.InBuilding(p.Building), p),
        AlertScope.RoomRange => SendToManyAsync(
            _sessions.InRoomRange(p.RoomFrom ?? p.Room, p.RoomTo ?? p.Room), p),
        AlertScope.All => SendToManyAsync(_sessions.All(), p),
        _ => Task.CompletedTask
    };

    public async Task SendToManyAsync(IEnumerable<ClientSession> targets, Packet p)
    {
        var list = targets.ToList();
        OnLog?.Invoke($"[BROADCAST] {p.Type} → {list.Count} client (scope={p.Scope})");
        var tasks = list.Select(s => s.SendAsync(p)).ToArray();
        await Task.WhenAll(tasks);
    }

    public Task SendToOneAsync(ClientSession s, Packet p) => s.SendAsync(p);

    public async Task SendToRoleAsync(UserRole role, Packet p)
    {
        var list = _sessions.ByRole(role).ToList();
        OnLog?.Invoke($"[BROADCAST] {p.Type} → {list.Count} {role}");
        await Task.WhenAll(list.Select(s => s.SendAsync(p)));
    }
}
