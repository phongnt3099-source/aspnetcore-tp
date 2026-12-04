using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    /// <summary>
    /// DTO cho lịch sử xử lý hóa đơn (CmdType 802).
    /// </summary>
    public class BkavInvoiceHistoryDto
    {
        /// <summary>
        /// Số thứ tự.
        /// </summary>
        public int STT { get; set; }

        /// <summary>
        /// Username người xử lý.
        /// </summary>
        public string UserName { get; set; }

        /// <summary>
        /// Ngày xử lý.
        /// </summary>
        public DateTime CreateDate { get; set; }

        /// <summary>
        /// Nội dung log (có thể chứa HTML tags như &lt;b&gt;...&lt;/b&gt;).
        /// </summary>
        public string LogContent { get; set; }

        /// <summary>
        /// Nội dung log đã strip HTML (cho hiển thị plain text).
        /// </summary>
        public string LogContentPlain { get; set; }
    }
}
