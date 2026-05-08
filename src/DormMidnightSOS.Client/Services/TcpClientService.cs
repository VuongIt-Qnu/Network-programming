using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Models;

using DormMidnightSOS.Common.Security;

namespace DormMidnightSOS.Client.Services;

public class TcpClientService : IDisposable
{
    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private UdpClient? _udpClient;

    private readonly CancellationTokenSource _cts = new();
    private bool _isConnected = false;

    public event Action<BroadcastMessage>? OnBroadcastReceived;
    public event Action<string>? OnConnectionStatusChanged;

    public async Task<bool> ConnectAsync(string roomNumber)
    {
        try
        {
            // Kết nối TCP
            _tcpClient = new TcpClient();
            await _tcpClient.ConnectAsync("127.0.0.1", AppConstants.ServerPort);  // Dùng 127.0.0.1 cho TCP
            _stream = _tcpClient.GetStream();
            _isConnected = true;

            OnConnectionStatusChanged?.Invoke($"✅ Đã kết nối - Phòng {roomNumber}");

            // Lắng nghe TCP (phản hồi SOS)
            _ = ListenForTcpAsync();

            // Lắng nghe Multicast (thông báo kiểm tra phòng)
            StartMulticastListener();

            return true;
        }
        catch (Exception ex)
        {
            OnConnectionStatusChanged?.Invoke($"❌ Lỗi kết nối: {ex.Message}");
            return false;
        }
    }

    private async Task ListenForTcpAsync()
    {
        var buffer = new byte[4096];
        while (!_cts.Token.IsCancellationRequested && _isConnected)
        {
            try
            {
                if (_stream == null) break;
                var bytes = await _stream.ReadAsync(buffer, _cts.Token);
                if (bytes == 0) break;
            }
            catch { break; }
        }
    }

    private void StartMulticastListener()
    {
        try
        {
            // Khởi tạo UdpClient và gán vào port Multicast cụ thể
            _udpClient = new UdpClient();
            _udpClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _udpClient.Client.Bind(new IPEndPoint(IPAddress.Any, AppConstants.MulticastPort));
            
            _udpClient.JoinMulticastGroup(IPAddress.Parse(AppConstants.MulticastGroup));

            _ = Task.Run(async () =>
            {
                while (!_cts.Token.IsCancellationRequested)
                {
                    try
                    {
                        var result = await _udpClient.ReceiveAsync();
                        var text = Encoding.UTF8.GetString(result.Buffer);

                        var messages = text.Split(AppConstants.MessageDelimiter, StringSplitOptions.RemoveEmptyEntries);

                        foreach (var msg in messages)
                        {
                            if (string.IsNullOrWhiteSpace(msg)) continue;
                            try
                            {
                                // Giải mã dữ liệu nhận được
                                var decrypted = SecurityHelper.Decrypt(msg);
                                var broadcast = JsonSerializer.Deserialize<BroadcastMessage>(decrypted);
                                if (broadcast != null)
                                    OnBroadcastReceived?.Invoke(broadcast);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
            });
        }
        catch (Exception ex)
        {
            OnConnectionStatusChanged?.Invoke($"Lỗi Multicast: {ex.Message}");
        }
    }

    public async Task<bool> SendSOSAsync(SOSRequest request)
    {
        if (_tcpClient == null || !_isConnected || _stream == null) return false;

        try
        {
            var json = JsonSerializer.Serialize(request);
            var encrypted = SecurityHelper.Encrypt(json) + AppConstants.MessageDelimiter;
            await _stream.WriteAsync(Encoding.UTF8.GetBytes(encrypted));
            return true;
        }
        catch
        {
            _isConnected = false;
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _udpClient?.DropMulticastGroup(IPAddress.Parse(AppConstants.MulticastGroup));
        _udpClient?.Close();
        _stream?.Close();
        _tcpClient?.Close();
    }
}