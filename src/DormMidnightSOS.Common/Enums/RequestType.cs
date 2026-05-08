// (Bạn cần thêm using System.ComponentModel; nếu dùng [Description])

using System.ComponentModel;

namespace DormMidnightSOS.Common.Enums;

public enum RequestType
{
    [Description("Cấp cứu y tế")]
    MedicalEmergency = 1,

    [Description("Báo hỏng cơ sở vật chất")]
    FacilityIssue = 2,

    [Description("Xin đồ ăn khuya")]
    FoodRequest = 3
    
}

// Extension để hiển thị tiếng Việt
public static class RequestTypeExtensions
{
    public static string GetDisplayName(this RequestType type)
    {
        return type switch
        {
            RequestType.MedicalEmergency => "🚑 Cấp cứu y tế",
            RequestType.FacilityIssue => "🔧 Báo hỏng cơ sở vật chất",
            RequestType.FoodRequest => "🍜 Xin đồ ăn khuya",
            _ => "Không xác định"
        };
    }
}