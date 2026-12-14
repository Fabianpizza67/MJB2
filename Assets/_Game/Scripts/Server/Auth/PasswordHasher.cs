using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace CityGame.Server
{
    /// <summary>
    /// PBKDF2-HMAC-SHA256 with a random 16-byte salt per account. Uses the operating system's crypto library
    /// (OpenSSL on Linux, CNG on Windows) because Mono's managed version needs several seconds per login;
    /// the native result is checked once against a published test vector and the managed code is the fallback.
    /// </summary>
    public static class PasswordHasher
    {
        public const int Iterations = 600000;
        public const int SaltLength = 16;
        public const int HashLength = 32;

        private delegate byte[] Derive(byte[] password, byte[] salt, int iterations);

        private static readonly Lazy<Derive> Provider = new Lazy<Derive>(PickProvider);

        /// <summary>Which implementation is used (for the start-up log).</summary>
        public static string ProviderName { get; private set; } = "managed";

        public static byte[] NewSalt()
        {
            byte[] salt = new byte[SaltLength];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }
            return salt;
        }

        public static byte[] Hash(string password, byte[] salt, int iterations)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(password);
            try
            {
                return Provider.Value(bytes, salt, iterations);
            }
            finally
            {
                Array.Clear(bytes, 0, bytes.Length);
            }
        }

        public static bool Verify(string password, byte[] salt, int iterations, byte[] expected)
        {
            return CryptographicOperations.FixedTimeEquals(Hash(password, salt, iterations), expected);
        }

        /// <summary>Picks the fastest provider that gives the right answer. Call once at start to warm it up.</summary>
        public static void WarmUp()
        {
            _ = Provider.Value;
        }

        private static Derive PickProvider()
        {
            string[] names = { "OpenSSL 3", "OpenSSL 1.1", "Windows CNG" };
            Derive[] candidates = { OpenSsl3, OpenSsl11, WindowsCng };
            for (int i = 0; i < candidates.Length; i++)
            {
                try
                {
                    if (IsCorrect(candidates[i]))
                    {
                        ProviderName = names[i];
                        return candidates[i];
                    }
                }
                catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is CryptographicException)
                {
                    // Not on this system: try the next one.
                }
            }
            return Managed;
        }

        private static bool IsCorrect(Derive derive)
        {
            byte[] result = derive(Encoding.ASCII.GetBytes("password"), Encoding.ASCII.GetBytes("salt"), 4096);
            return BitConverter.ToString(result).Replace("-", string.Empty)
                == "C5E478D59288C841AA530DB6845C4C8D962893A001CE4E11A4963873AA98134A";
        }

        /// <summary>The slow but always available version (also the reference in the self-tests).</summary>
        public static byte[] Managed(byte[] password, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                return derive.GetBytes(HashLength);
            }
        }

        private static byte[] OpenSsl3(byte[] password, byte[] salt, int iterations)
        {
            byte[] output = new byte[HashLength];
            Require(Ssl3Pbkdf2(password, password.Length, salt, salt.Length, iterations, Ssl3Sha256(), output.Length, output) == 1);
            return output;
        }

        private static byte[] OpenSsl11(byte[] password, byte[] salt, int iterations)
        {
            byte[] output = new byte[HashLength];
            Require(Ssl11Pbkdf2(password, password.Length, salt, salt.Length, iterations, Ssl11Sha256(), output.Length, output) == 1);
            return output;
        }

        private static byte[] WindowsCng(byte[] password, byte[] salt, int iterations)
        {
            const uint HmacFlag = 8;
            byte[] output = new byte[HashLength];
            Require(BCryptOpenAlgorithmProvider(out IntPtr algorithm, "SHA256", null, HmacFlag) == 0);
            try
            {
                Require(BCryptDeriveKeyPBKDF2(algorithm, password, password.Length, salt, salt.Length, (ulong)iterations,
                    output, output.Length, 0) == 0);
            }
            finally
            {
                BCryptCloseAlgorithmProvider(algorithm, 0);
            }
            return output;
        }

        private static void Require(bool success)
        {
            if (!success)
            {
                throw new CryptographicException("The system crypto library refused the request.");
            }
        }

        [DllImport("libcrypto.so.3", EntryPoint = "PKCS5_PBKDF2_HMAC")]
        private static extern int Ssl3Pbkdf2(byte[] pass, int passLength, byte[] salt, int saltLength, int iterations, IntPtr digest, int keyLength, byte[] output);

        [DllImport("libcrypto.so.3", EntryPoint = "EVP_sha256")]
        private static extern IntPtr Ssl3Sha256();

        [DllImport("libcrypto.so.1.1", EntryPoint = "PKCS5_PBKDF2_HMAC")]
        private static extern int Ssl11Pbkdf2(byte[] pass, int passLength, byte[] salt, int saltLength, int iterations, IntPtr digest, int keyLength, byte[] output);

        [DllImport("libcrypto.so.1.1", EntryPoint = "EVP_sha256")]
        private static extern IntPtr Ssl11Sha256();

        [DllImport("bcrypt.dll", CharSet = CharSet.Unicode)]
        private static extern int BCryptOpenAlgorithmProvider(out IntPtr algorithm, string id, string implementation, uint flags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptDeriveKeyPBKDF2(IntPtr algorithm, byte[] password, int passwordLength, byte[] salt, int saltLength,
            ulong iterations, byte[] output, int outputLength, uint flags);

        [DllImport("bcrypt.dll")]
        private static extern int BCryptCloseAlgorithmProvider(IntPtr algorithm, uint flags);
    }
}
