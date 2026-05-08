namespace DormMidnightSOS.Common.Enums;

public enum RequestStatus
{
    Pending,     // Chờ xử lý
    Processing,  // Đang xử lý
    Completed,   // Đã xử lý xong
    Canceled     // Đã hủy
}