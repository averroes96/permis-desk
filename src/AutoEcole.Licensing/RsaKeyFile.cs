using System;
using System.Security.Cryptography;
using System.Text.Json;

namespace AutoEcole.Licensing
{
    public static class RsaKeyFile
    {
        public static string Write(RSAParameters key, bool includePrivate)
        {
            string Field(string name, byte[] value)
            {
                return "\"" + name + "\":\"" + Convert.ToBase64String(value) + "\"";
            }

            var json = "{" + Field("modulus", key.Modulus) + "," + Field("exponent", key.Exponent);
            if (includePrivate)
            {
                json += "," + Field("d", key.D) + "," + Field("p", key.P) + "," + Field("q", key.Q)
                    + "," + Field("dp", key.DP) + "," + Field("dq", key.DQ) + "," + Field("inverseQ", key.InverseQ);
            }

            return json + "}";
        }

        public static RSAParameters Read(string json, bool includePrivate)
        {
            using (var document = JsonDocument.Parse(json))
            {
                var root = document.RootElement;
                var key = new RSAParameters
                {
                    Modulus = Convert.FromBase64String(root.GetProperty("modulus").GetString()),
                    Exponent = Convert.FromBase64String(root.GetProperty("exponent").GetString())
                };
                if (includePrivate)
                {
                    key.D = Convert.FromBase64String(root.GetProperty("d").GetString());
                    key.P = Convert.FromBase64String(root.GetProperty("p").GetString());
                    key.Q = Convert.FromBase64String(root.GetProperty("q").GetString());
                    key.DP = Convert.FromBase64String(root.GetProperty("dp").GetString());
                    key.DQ = Convert.FromBase64String(root.GetProperty("dq").GetString());
                    key.InverseQ = Convert.FromBase64String(root.GetProperty("inverseQ").GetString());
                }

                return key;
            }
        }
    }

    public static class MachineFingerprint
    {
        public static string Compose(string machineGuid, uint volumeSerial)
        {
            if (string.IsNullOrWhiteSpace(machineGuid))
            {
                throw new ArgumentException("A machine GUID is required.", nameof(machineGuid));
            }

            return machineGuid.Trim().ToLowerInvariant() + ":" + volumeSerial.ToString("X8", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
