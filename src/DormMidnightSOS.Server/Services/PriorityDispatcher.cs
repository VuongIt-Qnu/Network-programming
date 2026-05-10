using System.Collections.Concurrent;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// PRIORITY QUEUE: gói tin được đẩy vào hàng đợi và phát theo mức ưu tiên giảm dần.
/// FIRE_ALERT (3) > SOS_HELP (3) > THEFT (2) > POWER (2) > NOTIFICATION (1) > CHAT (1).
/// Nếu cùng mức, FIFO theo thời gian enqueue.
/// </summary>
public class PriorityDispatcher
{
    private readonly object _gate = new();
    private long _seq = 0;
    private readonly PriorityQueue<(Packet pk, Func<Packet, Task> handler), (int neg, long seq)> _pq = new();
    private readonly SemaphoreSlim _signal = new(0);
    private CancellationTokenSource? _cts;

    public event Action<string>? OnLog;
    public int PendingCount
    {
        get { lock (_gate) return _pq.Count; }
    }

    public void Start()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        _ = Task.Run(() => RunAsync(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        _cts = null;
    }

    public void Enqueue(Packet p, Func<Packet, Task> handler)
    {
        var prio = ComputePriority(p);
        lock (_gate)
        {
            _seq++;
            _pq.Enqueue((p, handler), (-prio, _seq));   // neg để cao hơn xếp trước
        }
        _signal.Release();
        OnLog?.Invoke($"[QUEUE+] {p.Type} P{prio} (pending={PendingCount})");
    }

    private static int ComputePriority(Packet p)
    {
        // Bỏ qua giá trị p.Priority do client gửi để tránh giả mạo, server tự quyết
        return p.Type switch
        {
            PacketType.FireAlert => 100,
            PacketType.SosHelp => 90,
            PacketType.TheftAlert => 70,
            PacketType.PowerOutage => 60,
            PacketType.AlertResolved => 50,
            PacketType.Notification => 30,
            PacketType.ChatMessage => 20,
            _ => 10
        };
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await _signal.WaitAsync(ct); } catch (TaskCanceledException) { break; }

            (Packet pk, Func<Packet, Task> handler)? next = null;
            lock (_gate)
            {
                if (_pq.Count > 0) next = _pq.Dequeue();
            }
            if (next.HasValue)
            {
                try
                {
                    await next.Value.handler(next.Value.pk);
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"[QUEUE!] xử lý lỗi: {ex.Message}");
                }
            }
        }
    }
}
