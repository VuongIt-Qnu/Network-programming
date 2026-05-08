using DormMidnightSOS.Common.Enums;

namespace DormMidnightSOS.Common.Models;

public class SOSRequest
{
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public string RoomNumber { get; set; } = string.Empty;
    public RequestType Type { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public bool IsCanceled { get; set; } = false;

    // Trạng thái của yêu cầu
    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    // Constructor mặc định cho deserialization
    public SOSRequest() { }

    public SOSRequest(string roomNumber, RequestType type, string description = "")
    {
        RoomNumber = roomNumber;
        Type = type;
        Description = description;
        Timestamp = DateTime.Now;
        Status = RequestStatus.Pending;
    }

    public override string ToString()
    {
        return $"[{Timestamp:HH:mm:ss}] Phòng {RoomNumber} - {Type.GetDisplayName()}";
    }
}