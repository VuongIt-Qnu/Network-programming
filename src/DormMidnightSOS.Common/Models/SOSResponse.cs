using DormMidnightSOS.Common.Enums;

namespace DormMidnightSOS.Common.Models;

public class SOSResponse
{
    public Guid RequestId { get; set; }
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;

    // Add Status
    public RequestStatus? NewStatus { get; set; }

    public static SOSResponse SuccessResponse(Guid requestId, string message = "Đã nhận yêu cầu")
    {
        return new SOSResponse
        {
            RequestId = requestId,
            Success = true,
            Message = message,
            Timestamp = DateTime.Now
        };
    }

    public static SOSResponse ErrorResponse(string message)
    {
        return new SOSResponse
        {
            Success = false,
            Message = message,
            Timestamp = DateTime.Now
        };
    }
}