namespace DormMidnightSOS.Common.Constants;

public static class AppConstants
{
    // TCP Server
    public const string ServerIp = "0.0.0.0";     // Hoặc "0.0.0.0" nếu chạy trên mạng LAN thật "127.0.0.1"
    public const int ServerPort = 5005;

    // UDP Multicast
    public const string MulticastGroup = "239.0.0.1";
    public const int MulticastPort = 5006;

    // Timeout
    public const int ConnectionTimeoutSeconds = 30;
    public const int ReceiveTimeoutSeconds = 60;

    // Message delimiter (để phân biệt các message)
    public const string MessageDelimiter = "|END|";

    // Âm thanh
    public const string AlertSoundPath = "alert.wav";        // Bạn có thể thêm file âm thanh sau
    public const string EmergencySoundPath = "emergency.wav";

    // Bảo mật AES
    //public const string EncryptionKey = "DormSOS2025SecretKey1234567890"; // 32 ký tự
    //public const string EncryptionIV  = "DormSOSInitVector";             // 16 ký tự
}