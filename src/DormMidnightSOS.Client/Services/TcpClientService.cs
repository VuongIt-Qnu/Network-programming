using System.Net;
using System.Net.Sockets;
using System.Text;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Helpers;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Client.Services;

/// <summary>
/// TCP client wrapper:
///   - Kết nối + gửi Hello
///   - Heartbeat định kỳ (giữ kết nối + để Server biết online)
///   - Lắng nghe packet (Alert / Notification / Chat / Ack)
///   - Lắng nghe UDP Multicast (kênh phụ broadcast)
/// </summary>
public class TcpClientService : IDisposable
{
    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private UdpClient? _udp;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private bool _connected;

    public string StudentId { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public string Room { get; private set; } = "";
    public string Building { get; private set; } = "";
    public int Floor { get; private set; }
    public UserRole Role { get; private set; } = UserRole.Student;

    public event Action<Packet>? OnPacketReceived;
    public event Action<string>? OnStatus;

    public bool IsConnected => _connected && (_tcp?.Connected ?? false);

    public async Task<bool> ConnectAsync(string studentId, string displayName, string room, UserRole role,
        string host = AppConstants.DefaultClientHost)
    {
        try
        {
            StudentId = studentId;
            DisplayName = displayName;
            Room = room.ToUpper().Trim();
            Role = role;

            _tcp = new TcpClient();
            await _tcp.ConnectAsync(host, AppConstants.ServerPort);
            _stream = _tcp.GetStream();
            _connected = true;
            OnStatus?.Invoke($"✅ Đã kết nối Server ({host}:{AppConstants.ServerPort})");

            // Gửi Hello
            var (b, f, _) = RoomCode.Parse(Room);
            Building = b;
            Floor = f;
            await SendAsync(new Packet
            {
                Type = PacketType.Hello,
                Sender = StudentId,
                SenderName = DisplayName,
                Role = Role,
                Room = Room,
                Building = b,
                Floor = f,
                Title = "Hello"
            });

            _ = Task.Run(ReceiveLoopAsync);
            _ = Task.Run(HeartbeatLoopAsync);
            StartMulticastListener();
            return true;
        }
        catch (Exception ex)
        {
            OnStatus?.Invoke($"❌ Lỗi kết nối: {ex.Message}");
            return false;
        }
    }

    private async Task ReceiveLoopAsync()
    {
        var sb = new StringBuilder();
        var buffer = new byte[8192];
        try
        {
            while (!_cts.IsCancellationRequested && _connected && _stream != null)
            {
                int n = await _stream.ReadAsync(buffer, _cts.Token);
                if (n == 0) break;

                sb.Append(Encoding.UTF8.GetString(buffer, 0, n));
                var raw = sb.ToString();
                int last = raw.LastIndexOf(AppConstants.MessageDelimiter, StringComparison.Ordinal);
                if (last < 0) continue;
                var processable = raw[..(last + AppConstants.MessageDelimiter.Length)];
                sb.Clear();
                sb.Append(raw[(last + AppConstants.MessageDelimiter.Length)..]);

                foreach (var p in PacketCodec.DecodeFrame(processable))
                    OnPacketReceived?.Invoke(p);    // TCP đã được server filter theo scope
            }
        }
        catch { }
        finally
        {
            _connected = false;
            OnStatus?.Invoke("❌ Mất kết nối Server");
        }
    }

    private async Task HeartbeatLoopAsync()
    {
        var period = TimeSpan.FromSeconds(AppConstants.HeartbeatIntervalSeconds);
        while (!_cts.IsCancellationRequested && _connected)
        {
            try
            {
                await Task.Delay(period, _cts.Token);
                await SendAsync(new Packet { Type = PacketType.Heartbeat, Sender = StudentId });
            }
            catch (TaskCanceledException) { break; }
            catch { /* sẽ thoát ở lần kế nếu mất kết nối */ }
        }
    }

    private void StartMulticastListener()
    {
        try
        {
            _udp = new UdpClient();
            _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udp.Client.Bind(new IPEndPoint(IPAddress.Any, AppConstants.MulticastPort));
            _udp.JoinMulticastGroup(IPAddress.Parse(AppConstants.MulticastGroup));

            _ = Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    try
                    {
                        var res = await _udp.ReceiveAsync(_cts.Token);
                        var raw = Encoding.UTF8.GetString(res.Buffer);
                        foreach (var p in PacketCodec.DecodeFrame(raw))
                        {
                            // UDP không có filter server-side → client TỰ kiểm tra phạm vi.
                            // SOS phòng A101 → chỉ phòng A101 hiển thị.
                            // FIRE tòa B → chỉ phòng B... hiển thị.
                            // POWER tòa A tầng 3 → chỉ phòng A tầng 3 hiển thị.
                            if (!p.IsTargetedAt(Room, Building, Floor, Role)) continue;
                            OnPacketReceived?.Invoke(p);
                        }
                    }
                    catch { }
                }
            });
        }
        catch (Exception ex)
        {
            OnStatus?.Invoke($"[Multicast!] {ex.Message}");
        }
    }

    public async Task<bool> SendAsync(Packet p)
    {
        if (_stream == null || !_connected) return false;
        await _writeLock.WaitAsync();
        try
        {
            await PacketCodec.SendAsync(_stream, p, _cts.Token);
            return true;
        }
        catch
        {
            _connected = false;
            OnStatus?.Invoke("❌ Gửi thất bại - mất kết nối");
            return false;
        }
        finally { _writeLock.Release(); }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _udp?.DropMulticastGroup(IPAddress.Parse(AppConstants.MulticastGroup)); } catch { }
        try { _udp?.Close(); } catch { }
        try { _stream?.Close(); } catch { }
        try { _tcp?.Close(); } catch { }
    }
}
