using System.Security.Cryptography;
using System.Text;

namespace DormMidnightSOS.Common.Security;

public static class SecurityHelper
{
    // Cố định Key và IV để đơn giản hóa quá trình trao đổi cho bài toán này (AES-128)
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("dorm-sos-2024-sk"); // 16 bytes
    private static readonly byte[] Iv = Encoding.UTF8.GetBytes("1234567890123456");  // 16 bytes

    public static string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return plainText;

        using var aes = Aes.Create();
        aes.Key = Key;
        aes.IV = Iv;

        var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);

        using var ms = new MemoryStream();
        using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
        {
            using (var sw = new StreamWriter(cs))
            {
                sw.Write(plainText);
            }
        }

        return Convert.ToBase64String(ms.ToArray());
    }

    public static string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return cipherText;

        try
        {
            var buffer = Convert.FromBase64String(cipherText);

            using var aes = Aes.Create();
            aes.Key = Key;
            aes.IV = Iv;

            var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);

            using var ms = new MemoryStream(buffer);
            using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
            using var sr = new StreamReader(cs);

            return sr.ReadToEnd();
        }
        catch
        {
            // Trả về chuỗi gốc nếu không thể giải mã (để tránh crash và hỗ trợ chuyển đổi dần)
            return cipherText;
        }
    }
}
