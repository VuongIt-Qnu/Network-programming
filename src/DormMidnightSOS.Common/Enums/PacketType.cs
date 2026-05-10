namespace DormMidnightSOS.Common.Enums;

/// <summary>
/// Định danh loại gói tin trao đổi giữa Server và Client.
/// Được serialize JSON, là field bắt buộc của <see cref="Models.Packet"/>.
/// </summary>
public enum PacketType
{
    // -- Hệ thống --
    Hello = 1,            // Client gửi định danh khi vừa kết nối (room, role, studentId)
    HelloAck = 2,         // Server xác nhận đã đăng ký phiên
    Heartbeat = 3,        // Client/Server PING giữ kết nối
    HeartbeatAck = 4,     // Đáp lại PING

    // -- 4 cảnh báo chính --
    SosHelp = 10,         // SOS khẩn cấp (cần giúp đỡ trong phòng)
    FireAlert = 11,       // Báo cháy (broadcast toàn tòa)
    PowerOutage = 12,     // Báo mất điện (broadcast theo tầng/tòa)
    TheftAlert = 13,      // Báo trộm (broadcast theo vùng + bảo vệ)

    // -- Phản hồi cảnh báo --
    AlertAck = 14,        // Client xác nhận: "Tôi đã sơ tán" / "Tôi sẽ hỗ trợ"
    AlertResolved = 15,   // Quản lý/Bảo vệ đánh dấu cảnh báo đã xử lý

    // -- Chat & Thông báo --
    ChatMessage = 20,     // Sinh viên ↔ Quản lý (qua Server)
    Notification = 30,    // Quản lý gửi thông báo (theo phòng/tầng/tòa/all)

    // -- Khác --
    Cancel = 41,          // Hủy yêu cầu vừa gửi
    Response = 50         // Phản hồi thông thường (success/failure + message)
}
