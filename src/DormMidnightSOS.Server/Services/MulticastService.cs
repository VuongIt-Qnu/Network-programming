using System.Net;
using System.Net.Sockets;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Helpers;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// UDP Multicast: gửi <see cref="Packet"/> tới group 239.0.0.1:5006.
/// Dùng làm kênh "loa phát thanh" cho thông báo / cảnh báo (kèm cùng TCP fanout).
/// </summary>
public class MulticastService : IDisposable
{
    private readonly UdpClient _udpClient;
    private readonly IPEndPoint _multicastEndPoint;

    public event Action<string>? OnLog;

    public MulticastService()
    {
        _multicastEndPoint = new IPEndPoint(IPAddress.Parse(AppConstants.MulticastGroup), AppConstants.MulticastPort);
        _udpClient = new UdpClient();
        _udpClient.EnableBroadcast = true;

        try
        {
            _udpClient.JoinMulticastGroup(_multicastEndPoint.Address);
            _udpClient.MulticastLoopback = true;
            _udpClient.Ttl = 5;
        }
        catch { }
    }

    public async Task SendAsync(Packet p)
    {
        try
        {
            var bytes = PacketCodec.Encode(p);
            await _udpClient.SendAsync(bytes, bytes.Length, _multicastEndPoint);
            OnLog?.Invoke($"[Multicast] {p.Type} \"{p.Title}\"");
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"[Multicast!] {ex.Message}");
        }
    }

    public void Dispose()
    {
        try { _udpClient.DropMulticastGroup(_multicastEndPoint.Address); } catch { }
        _udpClient.Close();
    }
}
