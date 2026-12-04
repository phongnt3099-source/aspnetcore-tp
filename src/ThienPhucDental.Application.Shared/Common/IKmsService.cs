using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Common.Dto;

namespace ThienPhucDental.Common
{
    public interface IKmsService
    {
        Task<byte[]> HmacSha256Async(byte[] data, string purpose);
        Task<EncryptedPayload> EncryptAsync(byte[] plaintext, string purpose);
        Task<byte[]> DecryptAsync(EncryptedPayload payload, string purpose);
    }
}
