using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace ThienPhucDental.Bkav.Crypto
{
    /// <summary>
    /// Helper mã hóa/giải mã theo thuật toán Bkav eHoaDon.
    /// Viết lại từ RemoteCommand.dll (decompiled) cho .NET 6+.
    /// 
    /// Flow Encrypt: String → UTF8 → GZIP → AES-256-CBC-PKCS7 → Base64
    /// Flow Decrypt: Base64 → AES-256-CBC-PKCS7 → UnGZIP → UTF8 → String
    /// 
    /// PartnerToken format: "{Base64Key}:{Base64IV}"
    /// </summary>
    public static class BkavCrypto
    {
        // ============================================================
        //  PUBLIC API
        // ============================================================

        /// <summary>
        /// Mã hóa plaintext string thành Base64 encrypted string.
        /// </summary>
        /// <param name="plainText">Dữ liệu cần mã hóa (JSON string)</param>
        /// <param name="base64KeyIv">PartnerToken: "{Base64Key}:{Base64IV}"</param>
        /// <returns>Base64 encrypted string</returns>
        public static string Encrypt(string plainText, string base64KeyIv)
        {
            if (string.IsNullOrEmpty(plainText)) return null;

            // 1. String → byte[] (UTF-8)
            var bytes = Encoding.UTF8.GetBytes(plainText);

            // 2. GZIP
            var compressed = GzipCompress(bytes);

            // 3. AES Encrypt
            var encrypted = AesEncrypt(compressed, base64KeyIv);

            // 4. Base64
            return Convert.ToBase64String(encrypted);
        }

        /// <summary>
        /// Giải mã Base64 encrypted string thành plaintext string.
        /// </summary>
        /// <param name="encryptedBase64">Base64 encrypted string</param>
        /// <param name="base64KeyIv">PartnerToken: "{Base64Key}:{Base64IV}"</param>
        /// <returns>Plaintext string (JSON)</returns>
        public static string Decrypt(string encryptedBase64, string base64KeyIv)
        {
            if (string.IsNullOrEmpty(encryptedBase64)) return null;

            // 1. Base64 → byte[]
            var encrypted = Convert.FromBase64String(encryptedBase64);

            // 2. AES Decrypt
            var compressed = AesDecrypt(encrypted, base64KeyIv);

            // 3. UnZip
            var bytes = GzipDecompress(compressed);

            // 4. Convert → string (UTF-8)
            return Encoding.UTF8.GetString(bytes);
        }

        // ============================================================
        //  GZIP
        // ============================================================

        private static byte[] GzipCompress(byte[] data)
        {
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionMode.Compress, leaveOpen: true))
                {
                    gzip.Write(data, 0, data.Length);
                }
                return output.ToArray();
            }
        }

        private static byte[] GzipDecompress(byte[] data)
        {
            using (var input = new MemoryStream(data))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                gzip.CopyTo(output);
                return output.ToArray();
            }
        }

        // ============================================================
        //  AES — AES-256-CBC-PKCS7
        // ============================================================

        private static byte[] AesEncrypt(byte[] data, string base64KeyIv)
        {
            // 1. Tách Key/IV từ Base64Key_IV (format: "Base64Key:Base64IV")
            var parts = base64KeyIv.Split(':');
            if (parts == null || parts.Length != 2)
                throw new ArgumentException("Base64Key_IV is invalid. Format: {Base64Key}:{Base64IV}");

            var key = Convert.FromBase64String(parts[0]);
            var iv = Convert.FromBase64String(parts[1]);

            // 2. AES Encrypt
            using (var aes = Aes.Create())
            {
                aes.Key = key;
                aes.IV = iv;
                // Mode = CBC (default)
                // Padding = PKCS7 (default)
                // KeySize = 256 (từ key 32 bytes)
                // BlockSize = 128 (từ IV 16 bytes)

                using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
                {
                    return encryptor.TransformFinalBlock(data, 0, data.Length);
                }
            }
        }

        private static byte[] AesDecrypt(byte[] data, string base64KeyIv)
        {
            // 1. Tách Key/IV
            var parts = base64KeyIv.Split(':');
            if (parts == null || parts.Length != 2)
                throw new ArgumentException("Base64Key_IV is invalid. Format: {Base64Key}:{Base64IV}");

            var key = Convert.FromBase64String(parts[0]);
            var iv = Convert.FromBase64String(parts[1]);

            // 2. AES Decrypt
            using (var aes = Aes.Create())
            {
                aes.Key = key;
                aes.IV = iv;

                using (var decryptor = aes.CreateDecryptor(aes.Key, aes.IV))
                {
                    return decryptor.TransformFinalBlock(data, 0, data.Length);
                }
            }
        }
    }
}
