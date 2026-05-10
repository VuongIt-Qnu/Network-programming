namespace DormMidnightSOS.Common.Constants;

/// <summary>
/// Hằng số dùng chung cho cả Server và Client.
/// </summary>
public static class AppConstants
{
    // ============================================================
    // TCP Server
    // ============================================================
    public const string ServerIp = "0.0.0.0";        // Server lắng nghe trên mọi NIC
    public const string DefaultClientHost = "127.0.0.1";
    public const int ServerPort = 5005;

    // ============================================================
    // UDP Multicast (broadcast Notification, Fire, Power, Theft)
    // ============================================================
    public const string MulticastGroup = "239.0.0.1";
    public const int MulticastPort = 5006;

    // ============================================================
    // Protocol
    // ============================================================
    public const string MessageDelimiter = "|END|";

    // Alarm loop: server lặp gửi cảnh báo cho client chưa xác nhận
    public const int AlarmLoopIntervalSeconds = 5;
    public const int AlarmLoopMaxIterations = 24;     // 24 * 5s = 2 phút

    // Heartbeat (Keep-alive)
    public const int HeartbeatIntervalSeconds = 10;
    public const int HeartbeatTimeoutSeconds = 30;    // Quá 30s không có ping → coi là offline

    // SOS auto-escalate: nếu không ai trong phòng phản hồi thì gửi lên Quản lý/Bảo vệ
    public const int SosEscalateAfterSeconds = 30;

    // Roles
    public const string RoleStudent = "STUDENT";
    public const string RoleManager = "MANAGER";
    public const string RoleSecurity = "SECURITY";

    // Sound files (placeholder)
    public const string AlertSoundPath = "alert.wav";
    public const string EmergencySoundPath = "emergency.wav";
}
