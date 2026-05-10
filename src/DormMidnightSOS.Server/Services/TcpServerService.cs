using System.Net;
using System.Net.Sockets;
using System.Text;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Helpers;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// TCP Server orchestrator: AcceptLoop, ClientHandler, route packet đến đúng service.
/// Tích hợp:
///   - SessionManager (theo dõi client)
///   - BroadcastManager (gửi theo phạm vi)
///   - AlertManager + Alarm Loop
///   - PriorityDispatcher (Priority Queue)
///   - HeartbeatMonitor
///   - ChatService
/// </summary>
public class TcpServerService
{
    private readonly TcpListener _listener;
    private bool _isRunning;

    public SessionManager Sessions { get; }
    public BroadcastManager Broadcast { get; }
    public AlertManager Alerts { get; }
    public PriorityDispatcher Dispatcher { get; }
    public ChatService Chat { get; }
    public HeartbeatMonitor Heartbeat { get; }

    public event Action<ClientSession>? OnClientConnected;
    public event Action<ClientSession>? OnClientDisconnected;
    public event Action<ClientSession, Packet>? OnPacketReceived;
    public event Action<string>? OnLog;

    public TcpServerService()
    {
        _listener = new TcpListener(IPAddress.Any, AppConstants.ServerPort);
        Sessions = new SessionManager();
        Broadcast = new BroadcastManager(Sessions);
        Alerts = new AlertManager(Sessions, Broadcast);
        Dispatcher = new PriorityDispatcher();
        Chat = new ChatService(Sessions, Broadcast);
        Heartbeat = new HeartbeatMonitor(Sessions);

        // Forward log từ các sub-service
        Broadcast.OnLog += s => OnLog?.Invoke(s);
        Alerts.OnLog += s => OnLog?.Invoke(s);
        Dispatcher.OnLog += s => OnLog?.Invoke(s);
        Chat.OnLog += s => OnLog?.Invoke(s);
        Heartbeat.OnLog += s => OnLog?.Invoke(s);
    }

    public async Task StartAsync()
    {
        if (_isRunning) return;
        _isRunning = true;

        _listener.Start();
        Dispatcher.Start();
        Alerts.Start();
        Heartbeat.Start();

        OnLog?.Invoke($"[TCP Server] Đang lắng nghe tại port {AppConstants.ServerPort}");

        while (_isRunning)
        {
            try
            {
                var tcp = await _listener.AcceptTcpClientAsync();
                var session = new ClientSession(tcp);
                Sessions.Add(session);
                OnClientConnected?.Invoke(session);
                OnLog?.Invoke($"[CONN+] {session.Endpoint}");
                _ = HandleClientAsync(session);
            }
            catch (Exception ex) when (_isRunning)
            {
                OnLog?.Invoke($"[TCP Error] {ex.Message}");
            }
        }
    }

    public void Stop()
    {
        _isRunning = false;
        try { _listener.Stop(); } catch { }
        Dispatcher.Stop();
        Alerts.Stop();
        Heartbeat.Stop();

        foreach (var s in Sessions.All())
        {
            s.Close();
            Sessions.Remove(s.Id);
        }
    }

    // ============================================================
    // CLIENT HANDLER (1 task / client) - đa luồng tự nhiên
    // ============================================================
    private async Task HandleClientAsync(ClientSession session)
    {
        var sb = new StringBuilder();
        var buffer = new byte[8192];
        try
        {
            while (_isRunning && session.Tcp.Connected)
            {
                int n = await session.Stream.ReadAsync(buffer);
                if (n == 0) break;

                sb.Append(Encoding.UTF8.GetString(buffer, 0, n));

                // Tách packet bằng delimiter
                var raw = sb.ToString();
                var lastDelimIdx = raw.LastIndexOf(AppConstants.MessageDelimiter, StringComparison.Ordinal);
                if (lastDelimIdx < 0) continue;

                var processable = raw[..(lastDelimIdx + AppConstants.MessageDelimiter.Length)];
                var leftover = raw[(lastDelimIdx + AppConstants.MessageDelimiter.Length)..];
                sb.Clear();
                sb.Append(leftover);

                foreach (var p in PacketCodec.DecodeFrame(processable))
                {
                    session.LastHeartbeat = DateTime.Now;
                    OnPacketReceived?.Invoke(session, p);
                    DispatchPacket(session, p);
                }
            }
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"[Client {session.Endpoint}] {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            Sessions.Remove(session.Id);
            session.Close();
            OnClientDisconnected?.Invoke(session);
            OnLog?.Invoke($"[CONN-] {session.Endpoint}");
        }
    }

    // ============================================================
    // ROUTING: gói tin nào cần qua priority queue, gói nào xử lý ngay
    // ============================================================
    private void DispatchPacket(ClientSession session, Packet p)
    {
        switch (p.Type)
        {
            case PacketType.Hello:
                _ = HandleHelloAsync(session, p);
                break;

            case PacketType.Heartbeat:
                _ = session.SendAsync(new Packet
                {
                    Type = PacketType.HeartbeatAck,
                    RefId = p.Id,
                    Sender = "SERVER"
                });
                break;

            case PacketType.AlertAck:
                if (p.RefId.HasValue)
                {
                    Alerts.Acknowledge(p.RefId.Value, session);
                    _ = NotifyAckToStaffAsync(session, p);
                }
                break;

            case PacketType.AlertResolved:
                if (p.RefId.HasValue) Alerts.Resolve(p.RefId.Value);
                break;

            case PacketType.Cancel:
                if (p.RefId.HasValue) Alerts.Resolve(p.RefId.Value);
                OnLog?.Invoke($"[CANCEL] {session.Room} hủy {p.RefId}");
                break;

            // 4 cảnh báo + Notification + Chat đẩy qua Priority Queue
            case PacketType.SosHelp:
            case PacketType.FireAlert:
            case PacketType.PowerOutage:
            case PacketType.TheftAlert:
            case PacketType.Notification:
            case PacketType.ChatMessage:
                Dispatcher.Enqueue(p, pkt => HandleAlertOrChat(session, pkt));
                break;

            default:
                OnLog?.Invoke($"[?] Unknown packet type {p.Type} from {session.Endpoint}");
                break;
        }
    }

    private async Task HandleHelloAsync(ClientSession session, Packet hello)
    {
        session.ApplyHello(hello);
        Sessions.NotifyUpdated(session);
        OnLog?.Invoke($"[HELLO] đăng ký phiên: {session}");

        await session.SendAsync(new Packet
        {
            Type = PacketType.HelloAck,
            RefId = hello.Id,
            Sender = "SERVER",
            Title = "Đã đăng ký",
            Content = $"Server đã ghi nhận phòng {session.Room} (role={session.Role})"
        });
    }

    private async Task HandleAlertOrChat(ClientSession from, Packet p)
    {
        // Đảm bảo packet có thông tin định vị đúng dựa trên session
        if (string.IsNullOrEmpty(p.Sender)) p.Sender = from.StudentId;
        if (string.IsNullOrEmpty(p.SenderName)) p.SenderName = from.DisplayName;
        if (string.IsNullOrEmpty(p.Building)) p.Building = from.Building;
        if (p.Floor == 0) p.Floor = from.Floor;
        if (string.IsNullOrEmpty(p.Room)) p.Room = from.Room;

        switch (p.Type)
        {
            case PacketType.SosHelp:
                p.Scope = AlertScope.Room;
                p.RequireAck = true;
                p.Title = string.IsNullOrEmpty(p.Title) ? "🚨 SOS KHẨN CẤP" : p.Title;
                Alerts.Register(p);
                await BroadcastAlertToAllAsync(p);
                _ = EscalateSosIfUnacknowledged(p);   // tự động escalate sau 30s
                break;

            case PacketType.FireAlert:
                p.Scope = AlertScope.Building;
                p.RequireAck = true;
                p.Title = string.IsNullOrEmpty(p.Title) ? "🔥 CẢNH BÁO CHÁY" : p.Title;
                Alerts.Register(p);
                await BroadcastAlertToAllAsync(p);
                break;

            case PacketType.PowerOutage:
                p.Scope = AlertScope.Floor;
                p.RequireAck = false;
                p.Title = string.IsNullOrEmpty(p.Title) ? "⚡ MẤT ĐIỆN" : p.Title;
                Alerts.Register(p);
                await BroadcastAlertToAllAsync(p);
                break;

            case PacketType.TheftAlert:
                // Mặc định: vùng 10 phòng cùng tầng (Pxx01 - Pxx10)
                if (p.Scope == AlertScope.Room)
                {
                    p.Scope = AlertScope.RoomRange;
                    p.RoomFrom = $"{p.Building}{p.Floor}01";
                    p.RoomTo = $"{p.Building}{p.Floor}10";
                }
                p.Title = string.IsNullOrEmpty(p.Title) ? "🦹 CẢNH BÁO TRỘM" : p.Title;
                Alerts.Register(p);
                await BroadcastAlertToAllAsync(p);
                break;

            case PacketType.Notification:
                // Quản lý/Admin gửi thông báo - dùng đúng scope client đã set
                await Broadcast.SendToScopeAsync(p);
                break;

            case PacketType.ChatMessage:
                await Chat.HandleIncoming(from, p);
                break;
        }
    }

    /// <summary>
    /// Cảnh báo (SOS/FIRE/POWER/THEFT) ĐƯỢC GỬI TỚI MỌI CLIENT để mọi người
    /// đều biết. Phía client sẽ:
    ///   - Hiển thị popup + nút "Đã đọc" cho TẤT CẢ
    ///   - Hiển thị THÊM nút hành động (TÔI ĐÃ SƠ TÁN / TÔI SẼ HỖ TRỢ) nếu
    ///     client thuộc phạm vi (theo Packet.IsTargetedAt) và RequireAck = true.
    /// Alarm loop trong AlertManager chỉ nhắc lại với client trong-scope chưa Ack.
    /// </summary>
    private async Task BroadcastAlertToAllAsync(Packet p)
    {
        var all = Sessions.All().ToList();
        OnLog?.Invoke($"[ALERT→ALL] {p.Type} \"{p.Title}\" → {all.Count} client (scope tác động: {p.GetScopeDescription()})");
        await Broadcast.SendToManyAsync(all, p);
    }

    /// <summary>
    /// Khi sinh viên Ack một cảnh báo (SOS / FIRE / ...), Server gửi update
    /// trạng thái PROCESSING tới Quản lý + Bảo vệ.
    /// </summary>
    private async Task NotifyAckToStaffAsync(ClientSession ackedBy, Packet ack)
    {
        if (!ack.RefId.HasValue) return;
        var origin = Alerts.Alerts.FirstOrDefault(a => a.Id == ack.RefId.Value)?.Origin;
        if (origin == null) return;

        var update = new Packet
        {
            Id = Guid.NewGuid(),
            RefId = origin.Id,
            Type = PacketType.Notification,
            Sender = "SERVER",
            SenderName = "Hệ thống",
            Role = UserRole.Manager,
            Title = $"✅ Cảnh báo {origin.Type} đang được xử lý",
            Content = $"Phòng {ackedBy.Room} ({ackedBy.DisplayName}) đã xác nhận hỗ trợ cảnh báo \"{origin.Title}\" từ {origin.Room}. " +
                      $"Tổng đã xác nhận: {Alerts.Alerts.FirstOrDefault(a => a.Id == origin.Id)?.AckedBy.Count ?? 0}",
            Priority = 2,
            Scope = AlertScope.All,    // chỉ gửi cho Manager & Security qua role broadcast
            Timestamp = DateTime.Now
        };
        await Broadcast.SendToRoleAsync(UserRole.Manager, update);
        await Broadcast.SendToRoleAsync(UserRole.Security, update);
        OnLog?.Invoke($"[STATUS] {origin.Type}@{origin.Room} → PROCESSING (acked by {ackedBy.Room})");
    }

    /// <summary>
    /// Sau 30s nếu SOS chưa được Ack → broadcast tới toàn bộ Manager & Security.
    /// </summary>
    private async Task EscalateSosIfUnacknowledged(Packet sos)
    {
        await Task.Delay(TimeSpan.FromSeconds(AppConstants.SosEscalateAfterSeconds));
        var alert = Alerts.Alerts.FirstOrDefault(a => a.Id == sos.Id);
        if (alert == null || alert.IsResolved) return;
        if (alert.AckedBy.Count > 0) return;

        OnLog?.Invoke($"[SOS↑] Không ai phòng {sos.Room} phản hồi - escalate lên Quản lý/Bảo vệ");
        var escalated = new Packet
        {
            Id = Guid.NewGuid(),
            RefId = sos.Id,
            Type = PacketType.SosHelp,
            Sender = sos.Sender,
            SenderName = sos.SenderName,
            Building = sos.Building,
            Floor = sos.Floor,
            Room = sos.Room,
            Scope = AlertScope.Room,
            Priority = 3,
            Title = "🚨 SOS LEO THANG (không có phản hồi)",
            Content = $"Phòng {sos.Room} đã gửi SOS 30s trước nhưng chưa ai trong phòng phản hồi.\nNội dung: {sos.Content}",
            RequireAck = true,
            Timestamp = DateTime.Now
        };
        await Broadcast.SendToRoleAsync(UserRole.Manager, escalated);
        await Broadcast.SendToRoleAsync(UserRole.Security, escalated);
    }
}
