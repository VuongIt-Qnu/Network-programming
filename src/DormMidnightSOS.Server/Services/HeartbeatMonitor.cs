using DormMidnightSOS.Common.Constants;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// HEARTBEAT MONITOR: định kỳ kiểm tra session nào "im lặng" quá lâu, đánh dấu offline.
/// Server biết ai online / ai mất kết nối nhờ ping định kỳ từ client.
/// </summary>
public class HeartbeatMonitor
{
    private readonly SessionManager _sessions;
    private CancellationTokenSource? _cts;

    public event Action<ClientSession>? OnSessionTimeout;
    public event Action<string>? OnLog;

    public HeartbeatMonitor(SessionManager sessions) { _sessions = sessions; }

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

    private async Task RunAsync(CancellationToken ct)
    {
        var period = TimeSpan.FromSeconds(AppConstants.HeartbeatIntervalSeconds);
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(period, ct); } catch { break; }

            foreach (var s in _sessions.All())
            {
                if (!s.IsAlive)
                {
                    OnLog?.Invoke($"[HEARTBEAT×] timeout {s}");
                    OnSessionTimeout?.Invoke(s);
                    s.Close();
                    _sessions.Remove(s.Id);
                }
            }
        }
    }
}
