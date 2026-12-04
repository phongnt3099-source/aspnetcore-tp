using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    /// <summary>
    /// Input để hủy hóa đơn đã phát hành (CmdType 202).
    /// </summary>
    public class BkavCancelInvoiceInput
    {
        /// <summary>
        /// Lý do hủy hóa đơn (bắt buộc theo quy định thuế).
        /// </summary>
        [Required]
        [StringLength(500, MinimumLength = 10,
            ErrorMessage = "Lý do hủy phải từ 10-500 ký tự")]
        public string Reason { get; set; }
    }
}
