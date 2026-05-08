namespace DormMidnightSOS.Common.Models;

public class BroadcastMessage
{
    public Guid MessageId { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public BroadcastType Type { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public int Priority { get; set; } = 1; // 1: Thường, 2: Cao, 3: Khẩn cấp
    public string RoomNumber { get; set; } = "ALL";  // ALL = gửi cho tất cả sinh viên
}

public enum BroadcastType
{
    Announcement,      // Thông báo bình thường
    SecurityCheck,     // Kiểm tra an ninh / kiểm tra phòng
    Emergency          // Khẩn cấp
}