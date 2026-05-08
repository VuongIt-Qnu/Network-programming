using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Models;

using DormMidnightSOS.Common.Security;

namespace DormMidnightSOS.Server.Services;

public class MulticastService : IDisposable
{
    private readonly UdpClient _udpClient;
    private readonly IPEndPoint _multicastEndPoint;

    public event Action<string>? OnLog;

    public MulticastService()
    {
        _udpClient = new UdpClient();
        _multicastEndPoint = new IPEndPoint(IPAddress.Parse(AppConstants.MulticastGroup), AppConstants.MulticastPort);

        _udpClient.EnableBroadcast = true;

        try
        {
            _udpClient.JoinMulticastGroup(_multicastEndPoint.Address);
            _udpClient.MulticastLoopback = true; // Cho phép nhận lại gói tin của chính mình (hữu ích khi test 1 máy)
            _udpClient.Ttl = 5;                  // Đặt TTL cao hơn 1 chút để vượt qua các switch nếu cần
        }
        catch { }
    }

    public async Task SendAsync(BroadcastMessage message)
    {
        try
        {
            string json = JsonSerializer.Serialize(message);
            string encrypted = SecurityHelper.Encrypt(json) + AppConstants.MessageDelimiter;
            byte[] data = Encoding.UTF8.GetBytes(encrypted);

            await _udpClient.SendAsync(data, data.Length, _multicastEndPoint);

            OnLog?.Invoke($"[Multicast] Đã gửi: {message.Title}");
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"[Multicast Error] {ex.Message}");
        }
    }

    public void Dispose()
    {
        try
        {
            _udpClient.DropMulticastGroup(_multicastEndPoint.Address);
        }
        catch { }

        _udpClient.Close();
    }
}