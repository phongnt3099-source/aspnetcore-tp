using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    public class BkavInvoiceFileDto
    {
        /// <summary>
        /// Nội dung file dạng Base64.
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        /// Định dạng file: "pdf" hoặc "xml".
        /// </summary>
        public string Format { get; set; }

        /// <summary>
        /// Tên file gợi ý (khi download).
        /// </summary>
        public string FileName { get; set; }

        /// <summary>
        /// MIME type tương ứng.
        /// </summary>
        public string ContentType
        {
            get
            {
                switch (Format?.ToLower())
                {
                    case "pdf":
                        return "application/pdf";
                    case "xml":
                        return "application/xml";
                    default:
                        return "application/octet-stream";
                }
            }
        }
    }
}
