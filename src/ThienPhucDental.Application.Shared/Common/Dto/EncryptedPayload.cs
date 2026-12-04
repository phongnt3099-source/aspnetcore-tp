using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Common.Dto
{
    public class EncryptedPayload
    {
        public byte[] Ciphertext { get; set; }
        public byte[] Iv { get; set; }
        public byte[] Tag { get; set; }
        public byte[] WrappedDek { get; set; }
    }
}
