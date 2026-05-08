using System.Net.Sockets;
using System.Text;
using DormMidnightSOS.Common.Constants;

namespace DormMidnightSOS.Common.Extensions;

public static class SocketExtensions
{
    public static async Task SendMessageAsync(this Socket socket, string message)
    {
        if (socket == null || !socket.Connected) return;

        var data = Encoding.UTF8.GetBytes(message + AppConstants.MessageDelimiter);
        await socket.SendAsync(new ArraySegment<byte>(data), SocketFlags.None);
    }

    public static async Task<string> ReceiveMessageAsync(this Socket socket)
    {
        var buffer = new byte[4096];
        var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), SocketFlags.None);
        
        if (received == 0) return string.Empty;

        return Encoding.UTF8.GetString(buffer, 0, received);
    }
}