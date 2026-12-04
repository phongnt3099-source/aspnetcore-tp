using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    /// <summary>
    /// Kết quả Bkav trả về khi tạo/cập nhật/hủy/xóa hóa đơn.
    /// Áp dụng cho các mã lệnh: 100, 101, 110, 111, 112, 120-126, 200, 202, 301.
    /// </summary>
    public class BkavInvoiceResult
    {
        /// <summary>
        /// ID hóa đơn của đối tác dạng số (Client tự cấp).
        /// </summary>
        public long PartnerInvoiceID { get; set; }

        /// <summary>
        /// ID hóa đơn của đối tác dạng chuỗi (Client tự cấp).
        /// </summary>
        public string PartnerInvoiceStringID { get; set; }

        /// <summary>
        /// GUID hóa đơn trên hệ thống Bkav (Bkav cấp).
        /// Dùng để tra cứu, lấy trạng thái, lấy chi tiết.
        /// </summary>
        public string InvoiceGUID { get; set; }

        /// <summary>
        /// Mẫu số hóa đơn (VD: 01GTKT0/001).
        /// </summary>
        public string InvoiceForm { get; set; }

        /// <summary>
        /// Ký hiệu hóa đơn (VD: AA/17E).
        /// </summary>
        public string InvoiceSerial { get; set; }

        /// <summary>
        /// Số hóa đơn.
        /// - CmdType 100, 110, 120-126: trả về 0
        /// - CmdType 101, 111, 112: trả về số hóa đơn được cấp
        /// </summary>
        public int InvoiceNo { get; set; }

        /// <summary>
        /// Mã tra cứu hóa đơn (VD: KTORBDZIF).
        /// Dùng để tra cứu tại http://tracuu.ehoadon.vn/
        /// </summary>
        public string MTC { get; set; }

        /// <summary>
        /// Trạng thái xử lý từng bill.
        /// - 0: Thành công
        /// - 1: Lỗi
        /// </summary>
        public int Status { get; set; }

        /// <summary>
        /// Chi tiết lỗi (nếu Status = 1).
        /// VD: "Đã tồn tại Hóa đơn có PartnerInvoiceStringID: aaaaa"
        /// </summary>
        public string MessLog { get; set; }
    }
}
