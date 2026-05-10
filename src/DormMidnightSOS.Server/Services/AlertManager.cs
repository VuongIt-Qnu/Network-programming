using System.Collections.Concurrent;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// Một cảnh báo đang hoạt động (FIRE / SOS / POWER / THEFT).
/// Theo dõi danh sách phòng/sinh viên đã xác nhận - chưa xác nhận.
/// </summary>
public class ActiveAlert
{
    public Guid Id { get; }
    public Packet Origin { get; }
    public DateTime CreatedAt { get; } = DateTime.Now;
    public bool IsResolved { get; set; }
    public int LoopCount { get; set; }

    /// <summary>Danh sách session-id đã xác nhận (đã sơ tán / sẽ hỗ trợ).</summary>
    public ConcurrentDictionary<Guid, string> AckedBy { get; } = new();

    public ActiveAlert(Packet origin)
    {
        Origin = origin;
        Id = origin.Id;
    }

    public string Summary
        => $"{Origin.Type} | P{Origin.Priority} | {Origin.Title} | acked={AckedBy.Count}";
}

/// <summary>
/// AlertManager: lưu các alert đang hoạt động và chạy ALARM LOOP.
/// Cứ mỗi <see cref="AppConstants.AlarmLoopIntervalSeconds"/> giây,
/// gửi lại cảnh báo cho các client thuộc phạm vi nhưng CHƯA xác nhận.
/// </summary>
public class AlertManager
{
    private readonly ConcurrentDictionary<Guid, ActiveAlert> _alerts = new();
    private readonly SessionManager _sessions;
    private readonly BroadcastManager _broadcast;
    private CancellationTokenSource? _cts;

    public event Action<ActiveAlert>? OnAlertCreated;
    public event Action<ActiveAlert>? OnAlertUpdated;
    public event Action<ActiveAlert>? OnAlertResolved;
    public event Action<string>? OnLog;

    public IReadOnlyCollection<ActiveAlert> Alerts => _alerts.Values.ToList();

    public AlertManager(SessionManager sessions, BroadcastManager broadcast)
    {
        _sessions = sessions;
        _broadcast = broadcast;
    }

    public void Start()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => AlarmLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts = null;
    }

    public ActiveAlert Register(Packet alert)
    {
        var a = new ActiveAlert(alert);
        _alerts[a.Id] = a;
        OnAlertCreated?.Invoke(a);
        OnLog?.Invoke($"[ALERT+] {a.Summary}");
        return a;
    }

    public void Acknowledge(Guid alertId, ClientSession session)
    {
        if (!_alerts.TryGetValue(alertId, out var a)) return;
        a.AckedBy[session.Id] = session.Room;
        OnAlertUpdated?.Invoke(a);
        OnLog?.Invoke($"[ACK ] {session.Room} ↘ alert {alertId}");
    }

    public void Resolve(Guid alertId)
    {
        if (_alerts.TryRemove(alertId, out var a))
        {
            a.IsResolved = true;
            OnAlertResolved?.Invoke(a);
            OnLog?.Invoke($"[ALERT✓] resolved {a.Summary}");
        }
    }

    /// <summary>
    /// ALARM LOOP. Mỗi 5s, với mỗi alert chưa kết thúc, gửi lại cho các client
    /// trong phạm vi mà chưa xác nhận. Dừng sau AlarmLoopMaxIterations vòng
    /// hoặc khi tất cả đã xác nhận.
    /// </summary>
    private async Task AlarmLoopAsync(CancellationToken ct)
    {
        var interval = TimeSpan.FromSeconds(AppConstants.AlarmLoopIntervalSeconds);
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(interval, ct); }
            catch (TaskCanceledException) { break; }

            foreach (var a in _alerts.Values.ToList())
            {
                if (!a.Origin.RequireAck) continue;            // chỉ lặp với alert yêu cầu Ack
                if (a.LoopCount >= AppConstants.AlarmLoopMaxIterations)
                {
                    OnLog?.Invoke($"[LOOP×] alert {a.Origin.Type} dừng (đạt giới hạn {a.LoopCount})");
                    Resolve(a.Id);
                    continue;
                }

                var targets = ResolveTargets(a.Origin)
                    .Where(s => !a.AckedBy.ContainsKey(s.Id))
                    .ToList();

                if (targets.Count == 0)
                {
                    OnLog?.Invoke($"[LOOP✓] tất cả đã xác nhận - kết thúc alert {a.Origin.Type}");
                    Resolve(a.Id);
                    continue;
                }

                a.LoopCount++;
                OnLog?.Invoke($"[LOOP↻] {a.Origin.Type} vòng #{a.LoopCount} - còn {targets.Count} client chưa xác nhận");
                await _broadcast.SendToManyAsync(targets, a.Origin);
                OnAlertUpdated?.Invoke(a);
            }
        }
    }

    private IEnumerable<ClientSession> ResolveTargets(Packet p)
    {
        return p.Scope switch
        {
            AlertScope.Room => _sessions.InRoom(p.Room),
            AlertScope.Floor => _sessions.OnFloor(p.Building, p.Floor),
            AlertScope.Building => _sessions.InBuilding(p.Building),
            AlertScope.RoomRange => _sessions.InRoomRange(p.RoomFrom ?? p.Room, p.RoomTo ?? p.Room),
            AlertScope.All => _sessions.All(),
            _ => Enumerable.Empty<ClientSession>()
        };
    }
}
