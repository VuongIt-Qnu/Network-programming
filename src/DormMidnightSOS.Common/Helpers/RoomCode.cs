namespace DormMidnightSOS.Common.Helpers;

/// <summary>
/// Bóc tách mã phòng theo quy ước "[Tòa][Tầng][SốPhòng]".
/// Ví dụ:  "A101" → Tòa "A", Tầng 1, Phòng 01.
///         "B203" → Tòa "B", Tầng 2, Phòng 03.
///         "C1205" → Tòa "C", Tầng 12, Phòng 05.
/// </summary>
public static class RoomCode
{
    public static (string building, int floor, int room) Parse(string roomCode)
    {
        if (string.IsNullOrWhiteSpace(roomCode))
            return ("", 0, 0);

        var s = roomCode.Trim().ToUpper();
        // Building = các ký tự chữ ở đầu
        int idx = 0;
        while (idx < s.Length && char.IsLetter(s[idx])) idx++;
        var building = s[..idx];
        var rest = s[idx..];

        if (rest.Length == 0) return (building, 0, 0);

        // Quy ước: 3 ký tự = X RR (1 tầng, 2 phòng)
        //          4 ký tự = XX RR (2 tầng, 2 phòng)
        int floorDigits = rest.Length >= 4 ? rest.Length - 2 : 1;
        floorDigits = Math.Max(1, Math.Min(floorDigits, rest.Length - 1));

        int.TryParse(rest[..floorDigits], out int floor);
        int.TryParse(rest[floorDigits..], out int room);
        return (building, floor, room);
    }

    /// <summary>Sinh ra danh sách phòng từ "A201" tới "A210" (cùng tầng).</summary>
    public static IEnumerable<string> Range(string from, string to)
    {
        var (b1, f1, r1) = Parse(from);
        var (b2, f2, r2) = Parse(to);
        if (b1 != b2 || f1 != f2) yield break;
        for (int i = Math.Min(r1, r2); i <= Math.Max(r1, r2); i++)
        {
            yield return $"{b1}{f1}{i:D2}";
        }
    }

    /// <summary>Kiểm tra một phòng có nằm trong khoảng (from-to) không.</summary>
    public static bool IsInRange(string room, string from, string to)
    {
        var (b1, f1, r1) = Parse(room);
        var (b2, f2, _) = Parse(from);
        var (b3, f3, _) = Parse(to);
        if (b1 != b2 || b1 != b3) return false;
        if (f1 != f2 || f1 != f3) return false;
        var (_, _, rFrom) = Parse(from);
        var (_, _, rTo) = Parse(to);
        var lo = Math.Min(rFrom, rTo);
        var hi = Math.Max(rFrom, rTo);
        return r1 >= lo && r1 <= hi;
    }
}
