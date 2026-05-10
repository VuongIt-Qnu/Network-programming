using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Helpers;

namespace DormMidnightSOS.Common.Models;

/// <summary>
/// Gói tin universal được trao đổi giữa Server và Client.
/// Tất cả 6 chức năng (SOS / Fire / Power / Theft / Chat / Notification)
/// và các gói hệ thống (Hello / Heartbeat / Ack) đều dùng class này
/// với <see cref="Type"/> phân biệt.
/// </summary>
public class Packet
{
    /// <summary>ID duy nhất của packet (dùng để khớp với Ack).</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Nếu packet này là Ack/Response, RefId trỏ tới Id của packet gốc.</summary>
    public Guid? RefId { get; set; }

    public PacketType Type { get; set; } = PacketType.Heartbeat;

    /// <summary>Mã sinh viên gửi (hoặc "MANAGER" / "SERVER").</summary>
    public string Sender { get; set; } = "";

    /// <summary>Tên người gửi để hiển thị (vd: "Vương phòng A101").</summary>
    public string SenderName { get; set; } = "";

    public UserRole Role { get; set; } = UserRole.Student;

    // -- Định vị (auto-fill từ phòng nếu không truyền) --
    public string Building { get; set; } = "";    // "A"
    public int Floor { get; set; } = 0;           // 1
    public string Room { get; set; } = "";        // "A101"

    // -- Phạm vi broadcast --
    public AlertScope Scope { get; set; } = AlertScope.Room;
    public string? RoomFrom { get; set; }         // dùng khi Scope = RoomRange
    public string? RoomTo { get; set; }

    /// <summary>1 = Bình thường, 2 = Cao, 3 = Khẩn cấp (FIRE/SOS).</summary>
    public int Priority { get; set; } = 1;

    public string Title { get; set; } = "";
    public string Content { get; set; } = "";

    /// <summary>Có cần client xác nhận (Ack) hay không (dùng cho FireAlert).</summary>
    public bool RequireAck { get; set; } = false;

    public DateTime Timestamp { get; set; } = DateTime.Now;

    /// <summary>Field bổ sung (json string) cho tình huống đặc biệt.</summary>
    public string? Extra { get; set; }

    public override string ToString()
        => $"[{Timestamp:HH:mm:ss}] {Type} P{Priority} {Sender}@{Room} \"{Title}\"";

    /// <summary>
    /// Trả về true nếu packet này CÓ phạm vi bao gồm client với (room, building, floor) tương ứng.
    /// Dùng để filter ở phía client (đặc biệt là gói tin nhận qua UDP multicast — vốn không filter ở server).
    /// </summary>
    public bool IsTargetedAt(string clientRoom, string clientBuilding, int clientFloor, UserRole clientRole)
    {
        // Quản lý / Bảo vệ luôn xem được mọi cảnh báo / thông báo
        if (clientRole == UserRole.Manager || clientRole == UserRole.Security)
            return true;

        // System packets (Hello/Heartbeat/Ack/Response) luôn cho qua
        switch (Type)
        {
            case PacketType.HelloAck:
            case PacketType.Heartbeat:
            case PacketType.HeartbeatAck:
            case PacketType.Response:
                return true;
        }

        return Scope switch
        {
            AlertScope.Room => string.Equals(clientRoom, Room, StringComparison.OrdinalIgnoreCase),
            AlertScope.Floor => string.Equals(clientBuilding, Building, StringComparison.OrdinalIgnoreCase)
                                 && clientFloor == Floor,
            AlertScope.Building => string.Equals(clientBuilding, Building, StringComparison.OrdinalIgnoreCase),
            AlertScope.All => true,
            AlertScope.RoomRange => RoomCode.IsInRange(clientRoom, RoomFrom ?? Room, RoomTo ?? Room),
            _ => false
        };
    }

    /// <summary>
    /// Mô tả phạm vi tác động của cảnh báo dưới dạng dễ đọc:
    ///   "Phòng A101"  /  "Toàn tòa A"  /  "Tầng 3 tòa A"  /  "Phòng A201-A210"  /  "Toàn KTX"
    /// </summary>
    public string GetScopeDescription()
    {
        return Scope switch
        {
            AlertScope.Room => $"Phòng {Room}",
            AlertScope.Floor => $"Tầng {Floor} tòa {Building}",
            AlertScope.Building => $"Toàn tòa {Building}",
            AlertScope.RoomRange => $"Phòng {RoomFrom}–{RoomTo}",
            AlertScope.All => "Toàn KTX",
            _ => "Không xác định"
        };
    }
}
