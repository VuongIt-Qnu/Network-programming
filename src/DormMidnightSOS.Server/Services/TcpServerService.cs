using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Extensions;
using DormMidnightSOS.Common.Models;
using DormMidnightSOS.Common.Enums;

using DormMidnightSOS.Common.Security;

namespace DormMidnightSOS.Server.Services;

public class TcpServerService
{
    private readonly TcpListener _listener;
    private readonly List<TcpClient> _clients = new();
    private readonly object _lock = new();
    private bool _isRunning = false;

    public event Action<SOSRequest>? OnSOSReceived;
    public event Action<string>? OnClientConnected;
    public event Action<string>? OnClientDisconnected;
    public event Action<string>? OnLog;

    public TcpServerService()
    {
        _listener = new TcpListener(IPAddress.Any, AppConstants.ServerPort);
    }

    public async Task StartAsync()
    {
        if (_isRunning) return;

        _isRunning = true;
        _listener.Start();
        OnLog?.Invoke($"[TCP Server] Đang lắng nghe tại port {AppConstants.ServerPort}");

        while (_isRunning)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync();
                lock (_lock) _clients.Add(client);

                OnClientConnected?.Invoke(client.Client.RemoteEndPoint?.ToString() ?? "Unknown");
                _ = HandleClientAsync(client);
            }
            catch (Exception ex) when (_isRunning)
            {
                OnLog?.Invoke($"[TCP Error] {ex.Message}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        var endpoint = client.Client.RemoteEndPoint?.ToString() ?? "Unknown";

        try
        {
            using var stream = client.GetStream();
            var buffer = new byte[8192];

            while (_isRunning && client.Connected)
            {
                int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length));
                if (bytesRead == 0) break;

                string data = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                var messages = data.Split(AppConstants.MessageDelimiter, StringSplitOptions.RemoveEmptyEntries);

                foreach (var msg in messages)
                {
                    if (string.IsNullOrWhiteSpace(msg)) continue;

                    // Giải mã dữ liệu nhận được
                    var decrypted = SecurityHelper.Decrypt(msg);
                    var request = JsonSerializer.Deserialize<SOSRequest>(decrypted);
                    if (request != null)
                    {
                        OnSOSReceived?.Invoke(request);

                        // Gửi phản hồi xác nhận (mã hóa)
                        var response = SOSResponse.SuccessResponse(request.RequestId);
                        string responseJson = JsonSerializer.Serialize(response);
                        string encryptedResponse = SecurityHelper.Encrypt(responseJson) + AppConstants.MessageDelimiter;
                        await stream.WriteAsync(Encoding.UTF8.GetBytes(encryptedResponse));
                    }
                }
            }
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"[Client {endpoint}] Lỗi: {ex.Message}");
        }
        finally
        {
            lock (_lock) _clients.Remove(client);
            client.Close();
            OnClientDisconnected?.Invoke(endpoint);
        }
    }

    public void Stop()
    {
        _isRunning = false;
        _listener.Stop();

        lock (_lock)
        {
            foreach (var client in _clients.ToList())
            {
                try { client.Close(); } catch { }
            }
            _clients.Clear();
        }
    }

    public int ConnectedClientsCount => _clients.Count;
}