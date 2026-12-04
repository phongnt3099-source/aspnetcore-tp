using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Abp.Dependency;
using ThienPhucDental.Common.Dto;
using Microsoft.Extensions.Configuration;
using ThienPhucDental.Configuration;

namespace ThienPhucDental.Common.Security
{
    public class LocalKmsService : IKmsService, ITransientDependency
    {
        private readonly byte[] _hmacKey;
        private readonly byte[] _masterKey;

        public LocalKmsService(IAppConfigurationAccessor configurationAccessor)
        {
            var configuration = configurationAccessor.Configuration;
            // Yêu cầu key phải dài tối thiểu 32 bytes (256-bit)
            var hmacKeyStr = configuration["Security:HmacKey"];
            var aesKeyStr = configuration["Security:AesMasterKey"];

            _hmacKey = Convert.FromBase64String(hmacKeyStr);
            _masterKey = Convert.FromBase64String(aesKeyStr);

            if (_hmacKey.Length < 32 || _masterKey.Length < 32)
                throw new Exception("Security keys must be at least 32 bytes (256-bit).");
        }

        public Task<byte[]> HmacSha256Async(byte[] data, string purpose)
        {
            using var hmac = new HMACSHA256(_hmacKey);
            var purposeBytes = Encoding.UTF8.GetBytes(purpose);
            var combined = purposeBytes.Concat(data).ToArray();
            return Task.FromResult(hmac.ComputeHash(combined));
        }

        public Task<EncryptedPayload> EncryptAsync(byte[] plaintext, string purpose)
        {
            // 1. Sinh Data Encryption Key (DEK) ngẫu nhiên cho từng bản ghi
            var dek = RandomNumberGenerator.GetBytes(32);
            var iv = RandomNumberGenerator.GetBytes(12); // GCM standard nonce
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[16]; // GCM auth tag

            // 2. Mã hóa dữ liệu bằng DEK
            using (var aes = new AesGcm(dek, 16))
            {
                aes.Encrypt(iv, plaintext, ciphertext, tag);
            }

            // 3. Wrap DEK bằng Master Key (KEK)
            var wrapIv = RandomNumberGenerator.GetBytes(12);
            var wrappedDekBytes = new byte[dek.Length];
            var wrapTag = new byte[16];

            using (var aes = new AesGcm(_masterKey, 16))
            {
                aes.Encrypt(wrapIv, dek, wrappedDekBytes, wrapTag);
            }

            // 4. Gộp wrapIv + wrapTag + wrappedDek thành 1 mảng (để lưu 1 cột DB)
            var wdek = wrapIv.Concat(wrapTag).Concat(wrappedDekBytes).ToArray();

            // Xóa DEK khỏi RAM
            CryptographicOperations.ZeroMemory(dek);

            return Task.FromResult(new EncryptedPayload
            {
                Ciphertext = ciphertext,
                Iv = iv,
                Tag = tag,
                WrappedDek = wdek
            });
        }

        public Task<byte[]> DecryptAsync(EncryptedPayload payload, string purpose)
        {
            // 1. Tách Wrapped DEK
            var wrapIv = payload.WrappedDek[..12];
            var wrapTag = payload.WrappedDek[12..28];
            var wrappedDek = payload.WrappedDek[28..];

            // 2. Unwrap DEK
            var dek = new byte[wrappedDek.Length];
            using (var aes = new AesGcm(_masterKey, 16))
            {
                aes.Decrypt(wrapIv, wrappedDek, wrapTag, dek);
            }

            // 3. Giải mã dữ liệu
            var plaintext = new byte[payload.Ciphertext.Length];
            using (var aes = new AesGcm(dek, 16))
            {
                aes.Decrypt(payload.Iv, payload.Ciphertext, payload.Tag, plaintext);
            }

            // Xóa DEK khỏi RAM
            CryptographicOperations.ZeroMemory(dek);

            return Task.FromResult(plaintext);
        }
    }
}
