using System.Collections.Concurrent;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Server.Services;

/// <summary>
/// Một mục lịch sử chat giữa Sinh viên và Quản lý.
/// </summary>
public record ChatEntry(DateTime Time, string FromRole, string FromName, string Room, string Content);

/// <summary>
/// Routing chat 2 chiều: Sinh viên → Server → Quản lý và ngược lại.
/// Lưu lịch sử theo phòng để Quản lý có thể xem lại.
/// </summary>
public class ChatService
{
    private readonly SessionManager _sessions;
    private readonly BroadcastManager _broadcast;
    private readonly ConcurrentDictionary<string, List<ChatEntry>> _history = new(StringComparer.OrdinalIgnoreCase);

    public event Action<ChatEntry>? OnNewMessage;
    public event Action<string>? OnLog;

    public ChatService(SessionManager sessions, BroadcastManager broadcast)
    {
        _sessions = sessions;
        _broadcast = broadcast;
    }

    public IReadOnlyList<ChatEntry> History(string room)
        => _history.TryGetValue(room, out var l) ? l.ToList() : Array.Empty<ChatEntry>();

    public IReadOnlyCollection<string> Rooms() => _history.Keys.ToList();

    public async Task HandleIncoming(ClientSession from, Packet p)
    {
        var roomKey = from.Role == UserRole.Manager ? (p.Room ?? "").ToUpper() : from.Room;
        var fromRoleStr = from.Role.ToString().ToUpperInvariant();
        Record(fromRoleStr, from.DisplayName, roomKey, p.Content);

        // Routing
        if (from.Role == UserRole.Student)
        {
            var managers = _sessions.Managers().ToList();
            if (managers.Count == 0)
            {
                await from.SendAsync(new Packet
                {
                    Type = PacketType.Response,
                    RefId = p.Id,
                    Sender = "SERVER",
                    Title = "Tin đã được lưu",
                    Content = "Hiện chưa có quản lý online, tin nhắn đã được lưu - quản lý sẽ phản hồi sớm."
                });
            }
            await _broadcast.SendToManyAsync(managers, p);
        }
        else if (from.Role == UserRole.Manager)
        {
            var students = _sessions.InRoom(p.Room).Where(s => s.Role == UserRole.Student).ToList();
            await _broadcast.SendToManyAsync(students, p);
        }
    }

    /// <summary>
    /// Dashboard quản lý gửi chat trực tiếp (không có ClientSession kèm theo).
    /// Lưu lịch sử + gửi tới các sinh viên ở phòng đích.
    /// </summary>
    public async Task SendFromManagerAsync(string managerName, string room, string content)
    {
        Record("MANAGER", managerName, room, content);
        var p = new Packet
        {
            Type = PacketType.ChatMessage,
            Sender = "MANAGER",
            SenderName = managerName,
            Role = UserRole.Manager,
            Room = room,
            Content = content
        };
        var students = _sessions.InRoom(room).Where(s => s.Role == UserRole.Student).ToList();
        await _broadcast.SendToManyAsync(students, p);
    }

    private void Record(string fromRole, string fromName, string room, string content)
    {
        var entry = new ChatEntry(DateTime.Now, fromRole, fromName, room, content);
        var list = _history.GetOrAdd(room, _ => new List<ChatEntry>());
        lock (list) list.Add(entry);
        OnNewMessage?.Invoke(entry);
        OnLog?.Invoke($"[CHAT ] {fromRole} {fromName} ({room}) → \"{content}\"");
    }
}
