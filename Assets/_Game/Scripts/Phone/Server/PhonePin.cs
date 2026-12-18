using System.Security.Cryptography;
using System.Text;

namespace CityGame.Phones
{
    /// <summary>
    /// A salted PIN hash, made like the passwords. Server builds use the same hasher as the logins; a game hosted from a normal client
    /// (nothing is stored there) has no server code and uses the built-in version with fewer rounds.
    /// </summary>
    public sealed class PhonePin
    {
        public byte[] hash;
        public byte[] salt;
        public int iterations;

#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
        public static PhonePin Make(string pin)
        {
            byte[] salt = Server.PasswordHasher.NewSalt();
            return new PhonePin { salt = salt, iterations = Server.PasswordHasher.Iterations, hash = Server.PasswordHasher.Hash(pin, salt, Server.PasswordHasher.Iterations) };
        }

        public bool Matches(string pin)
        {
            return Server.PasswordHasher.Verify(pin, salt, iterations, hash);
        }
#else
        private const int HostIterations = 10000;

        public static PhonePin Make(string pin)
        {
            byte[] salt = new byte[16];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }
            return new PhonePin { salt = salt, iterations = HostIterations, hash = Derive(pin, salt, HostIterations) };
        }

        public bool Matches(string pin)
        {
            return CryptographicOperations.FixedTimeEquals(Derive(pin, salt, iterations), hash);
        }

        private static byte[] Derive(string pin, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes derive = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(pin), salt, iterations, HashAlgorithmName.SHA256))
            {
                return derive.GetBytes(32);
            }
        }
#endif
    }
}
