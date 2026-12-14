using System.Text;

namespace CityGame.Net
{
    /// <summary>
    /// What a client sends when it opens the game connection: protocol version and session token, nothing else.
    /// Layout: "CG", version (4 bytes, little endian), token in ASCII.
    /// </summary>
    public static class ConnectPayload
    {
        public const int MaxLength = 256;
        private const int HeaderLength = 6;

        public static byte[] Write(int protocol, string token)
        {
            byte[] tokenBytes = Encoding.ASCII.GetBytes(token ?? string.Empty);
            byte[] data = new byte[HeaderLength + tokenBytes.Length];
            data[0] = (byte)'C';
            data[1] = (byte)'G';
            data[2] = (byte)protocol;
            data[3] = (byte)(protocol >> 8);
            data[4] = (byte)(protocol >> 16);
            data[5] = (byte)(protocol >> 24);
            tokenBytes.CopyTo(data, HeaderLength);
            return data;
        }

        /// <summary>False when the bytes are not a connect payload at all.</summary>
        public static bool TryRead(byte[] data, out int protocol, out string token)
        {
            protocol = 0;
            token = null;
            if (data == null || data.Length < HeaderLength || data.Length > MaxLength || data[0] != 'C' || data[1] != 'G')
            {
                return false;
            }
            protocol = data[2] | (data[3] << 8) | (data[4] << 16) | (data[5] << 24);
            token = Encoding.ASCII.GetString(data, HeaderLength, data.Length - HeaderLength);
            return true;
        }
    }
}
