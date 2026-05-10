using System.Net.Sockets;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Helpers;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// Đại diện cho một phiên kết nối client (Sinh viên / Quản lý / Bảo vệ).
/// </summary>
public class ClientSession
{
    public Guid Id { get; } = Guid.NewGuid();
    public TcpClient Tcp { get; }
    public NetworkStream Stream { get; }
    public string Endpoint { get; set; } = "";

    public string StudentId { get; set; } = "";
    public string DisplayName { get; set; } = "";

    public string Room { get; set; } = "";       // "A101"
    public string Building { get; set; } = "";   // "A"
    public int Floor { get; set; }                // 1
    public UserRole Role { get; set; } = UserRole.Student;

    public DateTime LastHeartbeat { get; set; } = DateTime.Now;
    public DateTime ConnectedAt { get; } = DateTime.Now;

    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public bool IsAlive
        => (DateTime.Now - LastHeartbeat).TotalSeconds < Common.Constants.AppConstants.HeartbeatTimeoutSeconds;

    public bool IsRegistered => !string.IsNullOrEmpty(Room);

    public ClientSession(TcpClient tcp)
    {
        Tcp = tcp;
        Stream = tcp.GetStream();
        Endpoint = tcp.Client.RemoteEndPoint?.ToString() ?? "Unknown";
    }

    /// <summary>Cập nhật thông tin phiên dựa trên gói Hello.</summary>
    public void ApplyHello(Packet hello)
    {
        StudentId = hello.Sender;
        DisplayName = string.IsNullOrEmpty(hello.SenderName) ? hello.Sender : hello.SenderName;
        Role = hello.Role;
        Room = (hello.Room ?? "").ToUpper().Trim();

        if (!string.IsNullOrEmpty(Room))
        {
            var (b, f, _) = RoomCode.Parse(Room);
            Building = b;
            Floor = f;
        }
        else
        {
            Building = hello.Building;
            Floor = hello.Floor;
        }
    }

    public async Task SendAsync(Packet p, CancellationToken ct = default)
    {
        if (!Tcp.Connected) return;
        await _writeLock.WaitAsync(ct);
        try
        {
            await PacketCodec.SendAsync(Stream, p, ct);
        }
        catch
        {
            // Caller sẽ thấy stream bị lỗi & đóng kết nối
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public void Close()
    {
        try { Tcp.Close(); } catch { }
    }

    public override string ToString()
        => $"{Role} {DisplayName}({StudentId}) phòng {Room} [{Endpoint}]";
}
