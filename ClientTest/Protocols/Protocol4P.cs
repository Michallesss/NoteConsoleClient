using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace ClientTest.Protocols
{
    internal static class Protocol4P
    {
        public const byte TYPE_NOTE = 0x01;
        public const byte TYPE_MSG = 0x02;
        public const byte TYPE_ERROR = 0x03;
        public const byte TYPE_UPDATE = 0x04;
        public const byte TYPE_REQ = 0x05;
        public const byte TYPE_DELETE = 0x06;
        public const byte TYPE_END = 0xFF;

        public static async Task SendFrameAsync(NetworkStream stream, byte type, string jsonPayload)
        {
            byte[] payloadBytes = Encoding.UTF8.GetBytes(jsonPayload);
            ushort length = (ushort)payloadBytes.Length;

            byte[] header = new byte[3];
            header[0] = (byte)(length >> 8); // Big-Endian HI
            header[1] = (byte)(length & 0xFF); // Big-Endian LO
            header[2] = type;

            await stream.WriteAsync(header);
            if (payloadBytes.Length > 0) await stream.WriteAsync(payloadBytes);
        }

        public static async Task<Frame?> ReadFrameAsync(NetworkStream stream)
        {
            byte[] header = new byte[3];
            int bytesRead = 0;
            while (bytesRead < 3)
            {
                int r = await stream.ReadAsync(header, bytesRead, 3 - bytesRead);
                if (r == 0) return null;
                bytesRead += r;
            }

            ushort length = (ushort)((header[0] << 8) | header[1]);
            byte type = header[2];

            byte[] payload = new byte[length];
            if (length > 0)
            {
                int totalPayloadRead = 0;
                while (totalPayloadRead < length)
                {
                    int r = await stream.ReadAsync(payload, totalPayloadRead, length - totalPayloadRead);
                    if (r == 0) return null;
                    totalPayloadRead += r;
                }
            }

            return new Frame { Type = type, JsonPayload = Encoding.UTF8.GetString(payload) };
        }

        public class Frame { public byte Type; public string JsonPayload; }
    }
}
