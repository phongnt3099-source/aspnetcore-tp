using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Medical.Dto;

namespace ThienPhucDental.Common
{
    public interface IPdfSignatureService
    {
        /// <summary>
        /// Sinh file PDF từ Template Word, điền dữ liệu và chèn chữ ký
        /// </summary>
        Task<byte[]> GenerateSignedPdfAsync(
            MedSignedDocumentDto doc,
            string treatmentName,
            string risks,
            string address,
            string diagnosis);
    }
}
