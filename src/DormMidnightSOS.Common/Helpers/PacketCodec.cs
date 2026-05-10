using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Models;
using DormMidnightSOS.Common.Security;

namespace DormMidnightSOS.Common.Helpers;

/// <summary>
/// Đóng gói / giải gói <see cref="Packet"/> ↔ bytes (có mã hóa AES + delimiter).
/// </summary>
public static class PacketCodec
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = null
    };

    public static byte[] Encode(Packet p)
    {
        var json = JsonSerializer.Serialize(p, JsonOpts);
        var encrypted = SecurityHelper.Encrypt(json) + AppConstants.MessageDelimiter;
        return Encoding.UTF8.GetBytes(encrypted);
    }

    public static IEnumerable<Packet> DecodeFrame(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) yield break;

        var parts = raw.Split(AppConstants.MessageDelimiter, StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part)) continue;
            Packet? pk = null;
            try
            {
                var json = SecurityHelper.Decrypt(part);
                pk = JsonSerializer.Deserialize<Packet>(json, JsonOpts);
            }
            catch { /* bỏ qua frame hỏng */ }
            if (pk != null) yield return pk;
        }
    }

    /// <summary>Ghi packet vào NetworkStream (đã được lock bằng caller).</summary>
    public static async Task SendAsync(NetworkStream stream, Packet p, CancellationToken ct = default)
    {
        var bytes = Encode(p);
        await stream.WriteAsync(bytes, ct);
        await stream.FlushAsync(ct);
    }
}
