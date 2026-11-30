using System;
using System.Security.Cryptography;
using System.Text;

namespace AutoEcole.Application
{
    public static class PasswordHasher
    {
        public const int DefaultIterations = 100000;

        public static PasswordHash Hash(string password, int iterations = DefaultIterations)
        {
            if (string.IsNullOrEmpty(password))
            {
                throw new ArgumentException("A password is required.", nameof(password));
            }

            var salt = new byte[16];
            using (var random = RandomNumberGenerator.Create())
            {
                random.GetBytes(salt);
            }

            var hash = Derive(password, salt, iterations, 32);
            return new PasswordHash(Convert.ToBase64String(hash), Convert.ToBase64String(salt), iterations);
        }

        public static bool Verify(string password, string hashBase64, string saltBase64, int iterations)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(hashBase64) || string.IsNullOrEmpty(saltBase64) || iterations < 1)
            {
                return false;
            }

            byte[] expected;
            byte[] salt;
            try
            {
                expected = Convert.FromBase64String(hashBase64);
                salt = Convert.FromBase64String(saltBase64);
            }
            catch (FormatException)
            {
                return false;
            }

            var actual = Derive(password, salt, iterations, expected.Length);
            return FixedTimeEquals(expected, actual);
        }

        private static byte[] Derive(string password, byte[] salt, int iterations, int length)
        {
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(password)))
            {
                var hashLength = hmac.HashSize / 8;
                var blocks = (int)Math.Ceiling(length / (double)hashLength);
                var output = new byte[blocks * hashLength];
                for (var block = 1; block <= blocks; block++)
                {
                    var mixed = Block(hmac, salt, iterations, block);
                    Buffer.BlockCopy(mixed, 0, output, (block - 1) * hashLength, mixed.Length);
                }

                if (output.Length == length)
                {
                    return output;
                }

                var trimmed = new byte[length];
                Buffer.BlockCopy(output, 0, trimmed, 0, length);
                return trimmed;
            }
        }

        private static byte[] Block(HMACSHA256 hmac, byte[] salt, int iterations, int blockIndex)
        {
            var input = new byte[salt.Length + 4];
            Buffer.BlockCopy(salt, 0, input, 0, salt.Length);
            input[salt.Length] = (byte)(blockIndex >> 24);
            input[salt.Length + 1] = (byte)(blockIndex >> 16);
            input[salt.Length + 2] = (byte)(blockIndex >> 8);
            input[salt.Length + 3] = (byte)blockIndex;

            var current = hmac.ComputeHash(input);
            var result = (byte[])current.Clone();
            for (var iteration = 1; iteration < iterations; iteration++)
            {
                current = hmac.ComputeHash(current);
                for (var index = 0; index < result.Length; index++)
                {
                    result[index] ^= current[index];
                }
            }

            return result;
        }

        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            var difference = left.Length ^ right.Length;
            var count = Math.Min(left.Length, right.Length);
            for (var index = 0; index < count; index++)
            {
                difference |= left[index] ^ right[index];
            }

            return difference == 0;
        }
    }

    public sealed class PasswordHash
    {
        public PasswordHash(string hash, string salt, int iterations)
        {
            Hash = hash;
            Salt = salt;
            Iterations = iterations;
        }

        public string Hash { get; }

        public string Salt { get; }

        public int Iterations { get; }
    }
}
