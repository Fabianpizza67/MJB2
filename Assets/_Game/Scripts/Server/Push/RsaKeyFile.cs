using System;
using System.Security.Cryptography;

namespace CityGame.Server
{
    /// <summary>
    /// Reads the RSA key in a PEM text "PRIVATE KEY" (PKCS#8), the form in which service accounts come. Unity's own RSA class cannot read it.
    /// Errors never quote the key.
    /// </summary>
    public static class RsaKeyFile
    {
        private const string Begin = "-----BEGIN PRIVATE KEY-----";
        private const string End = "-----END PRIVATE KEY-----";
        private const byte Sequence = 0x30;
        private const byte Integer = 0x02;
        private const byte Octets = 0x04;

        /// <summary>Throws FormatException when the text is not such a key.</summary>
        public static RSAParameters Read(string pem)
        {
            int start = pem != null ? pem.IndexOf(Begin, StringComparison.Ordinal) : -1;
            int end = start >= 0 ? pem.IndexOf(End, start, StringComparison.Ordinal) : -1;
            if (end < 0)
            {
                throw new FormatException("The private key is not in the expected form.");
            }
            try
            {
                byte[] der = Convert.FromBase64String(pem.Substring(start + Begin.Length, end - start - Begin.Length).Replace("\\n", "\n"));
                int at = 0;
                Enter(der, ref at, Sequence);
                Skip(der, ref at, Integer);
                Skip(der, ref at, Sequence);
                Enter(der, ref at, Octets);
                Enter(der, ref at, Sequence);
                Skip(der, ref at, Integer);
                RSAParameters key = new RSAParameters { Modulus = Number(der, ref at, 0) };
                int size = key.Modulus.Length;
                int half = (size + 1) / 2;
                key.Exponent = Number(der, ref at, 0);
                key.D = Number(der, ref at, size);
                key.P = Number(der, ref at, half);
                key.Q = Number(der, ref at, half);
                key.DP = Number(der, ref at, half);
                key.DQ = Number(der, ref at, half);
                key.InverseQ = Number(der, ref at, half);
                return key;
            }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException || e is FormatException || e is OverflowException)
            {
                throw new FormatException("The private key is damaged or of another kind.");
            }
        }

        private static int Length(byte[] der, ref int at, byte kind)
        {
            if (der[at++] != kind)
            {
                throw new FormatException("Unexpected content.");
            }
            int length = der[at++];
            if (length < 0x80)
            {
                return length;
            }
            int bytes = length & 0x7F;
            if (bytes == 0 || bytes > 3)
            {
                throw new FormatException("Unexpected length.");
            }
            length = 0;
            for (int i = 0; i < bytes; i++)
            {
                length = (length << 8) | der[at++];
            }
            return length;
        }

        private static void Enter(byte[] der, ref int at, byte kind)
        {
            Length(der, ref at, kind);
        }

        private static void Skip(byte[] der, ref int at, byte kind)
        {
            int length = Length(der, ref at, kind);
            at += length;
        }

        /// <summary>A whole number without its sign byte, filled up with zeros in front to the wanted size (0 = as it is).</summary>
        private static byte[] Number(byte[] der, ref int at, int size)
        {
            int length = Length(der, ref at, Integer);
            int from = at;
            at += length;
            while (length > 1 && der[from] == 0)
            {
                from++;
                length--;
            }
            byte[] number = new byte[size == 0 ? length : size];
            Buffer.BlockCopy(der, from, number, number.Length - length, length);
            return number;
        }
    }
}
