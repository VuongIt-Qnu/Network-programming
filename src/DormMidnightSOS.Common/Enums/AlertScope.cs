namespace DormMidnightSOS.Common.Enums;

/// <summary>
/// Phạm vi broadcast của một cảnh báo / thông báo.
/// </summary>
public enum AlertScope
{
    Room = 0,        // Chỉ một phòng (vd: A101)
    Floor = 1,       // Toàn tầng (vd: tầng 3 tòa A)
    Building = 2,    // Toàn tòa (vd: tòa B)
    All = 3,         // Toàn KTX
    RoomRange = 4    // Khoảng phòng (vd: A201–A210)
}
