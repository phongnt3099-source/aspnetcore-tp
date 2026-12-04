using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    /// <summary>
    /// Input để cập nhật hóa đơn chưa phát hành (CmdType 200).
    /// Kế thừa từ CreateInvoiceInput để tái sử dụng validation.
    /// </summary>
    public class BkavUpdateInvoiceInput : BkavCreateInvoiceInput
    {
        // Có thể thêm field riêng nếu cần
        // Ví dụ: lý do cập nhật
        public string UpdateReason { get; set; }
    }
}
