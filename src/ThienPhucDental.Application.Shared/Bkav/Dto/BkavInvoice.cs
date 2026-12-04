using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    public class BkavInvoice
    {
        // ============================================================
        //  INPUT FIELDS — Client gửi lên khi tạo/cập nhật hóa đơn
        // ============================================================

        /// <summary>
        /// Loại hóa đơn:
        /// - 1: Hóa đơn Giá trị gia tăng (GTGT)
        /// - 2: Hóa đơn bán hàng
        /// - 4: Hóa đơn bán hàng (cho tổ chức, cá nhân trong khu PTQ)
        /// - 5: Phiếu xuất kho & vận chuyển nội bộ
        /// - 6: Phiếu xuất kho gửi bán hàng đại lý
        /// </summary>
        public int InvoiceTypeID { get; set; }

        /// <summary>
        /// Ngày trên hóa đơn (có timezone).
        /// VD: "2017-09-20T09:43:06.7105319+07:00"
        /// </summary>
        public DateTime InvoiceDate { get; set; }

        /// <summary>
        /// Tên người mua hàng.
        /// </summary>
        public string BuyerName { get; set; }

        /// <summary>
        /// Mã số thuế người mua hàng.
        /// </summary>
        public string BuyerTaxCode { get; set; }

        /// <summary>
        /// Tên đơn vị mua hàng.
        /// </summary>
        public string BuyerUnitName { get; set; }

        /// <summary>
        /// Địa chỉ đơn vị mua hàng.
        /// </summary>
        public string BuyerAddress { get; set; }

        /// <summary>
        /// Thông tin tài khoản ngân hàng người mua.
        /// VD: "111111111111 - BIDV chi nhánh Tây Hồ"
        /// </summary>
        public string BuyerBankAccount { get; set; }

        /// <summary>
        /// Hình thức thanh toán (xem bảng PayMethodID):
        /// - 1: TM (Tiền mặt)
        /// - 2: CK (Chuyển khoản)
        /// - 3: TM/CK
        /// - 4: Xuất hàng cho chi nhánh
        /// - 5: Hàng biếu tặng
        /// - ...
        /// - 18: Thẻ tín dụng
        /// </summary>
        public int PayMethodID { get; set; }

        /// <summary>
        /// Hình thức nhận hóa đơn:
        /// - 1: Email
        /// - 2: Tin nhắn
        /// - 3: Email và tin nhắn
        /// - 4: Chuyển phát nhanh
        /// </summary>
        public int ReceiveTypeID { get; set; }

        /// <summary>
        /// Email nhận hóa đơn.
        /// </summary>
        public string ReceiverEmail { get; set; }

        /// <summary>
        /// Số điện thoại nhận hóa đơn.
        /// </summary>
        public string ReceiverMobile { get; set; }

        /// <summary>
        /// Địa chỉ nhận hóa đơn (hóa đơn in chuyển đổi).
        /// </summary>
        public string ReceiverAddress { get; set; }

        /// <summary>
        /// Tên người nhận hóa đơn (hóa đơn in chuyển đổi).
        /// </summary>
        public string ReceiverName { get; set; }

        /// <summary>
        /// Ghi chú trên hóa đơn.
        /// </summary>
        public string Note { get; set; }

        /// <summary>
        /// Mã ID chứng từ kế toán hoặc số Bill code của hóa đơn bán hàng.
        /// </summary>
        public string BillCode { get; set; }

        /// <summary>
        /// ID tiền tệ:
        /// - VND: Việt Nam đồng (mặc định)
        /// - USD: Đô la Mỹ
        /// - EUR: Đồng Euro
        /// - GBP: Bảng Anh
        /// - CNY: Nhân dân tệ
        /// - CHF: Phơ răng Thụy Sĩ
        /// </summary>
        public string CurrencyID { get; set; } = "VND";

        /// <summary>
        /// Tỷ giá ngoại tệ so với VND. Mặc định = 1.
        /// </summary>
        public decimal ExchangeRate { get; set; } = 1.0m;

        /// <summary>
        /// Mẫu số hóa đơn.
        /// BẮT BUỘC khi dùng CmdType: 110, 111, 112, 120-126.
        /// VD: "01GTKT0/001"
        /// </summary>
        public string InvoiceForm { get; set; }

        /// <summary>
        /// Ký hiệu hóa đơn.
        /// BẮT BUỘC khi dùng CmdType: 110, 111, 112, 120-126.
        /// VD: "AA/17E"
        /// </summary>
        public string InvoiceSerial { get; set; }

        /// <summary>
        /// Số hóa đơn.
        /// BẮT BUỘC khi dùng CmdType: 111.
        /// </summary>
        public int InvoiceNo { get; set; }

        /// <summary>
        /// Thông tin hóa đơn gốc (dùng cho thay thế/điều chỉnh).
        /// Định dạng: [Mẫu Số]_[Ký hiệu]_[Số Hóa đơn]
        /// VD: "[01GTKT0/001]_[AA/17E]_[0000001]"
        /// </summary>
        public string OriginalInvoiceIdentify { get; set; }

        // ============================================================
        //  OUTPUT FIELDS — Bkav trả về khi lấy chi tiết hóa đơn (CmdType 800)
        // ============================================================

        /// <summary>
        /// GUID hóa đơn trên hệ thống Bkav.
        /// Bkav cấp khi tạo hóa đơn thành công.
        /// Dùng để tra cứu trạng thái, chi tiết, lịch sử.
        /// </summary>
        public string InvoiceGUID { get; set; }

        /// <summary>
        /// Trạng thái hóa đơn:
        /// - 1: Mới tạo
        /// - 2: Đã phát hành
        /// - 3: Đã hủy
        /// - 5: Chờ thay thế
        /// - 6: Thay thế
        /// - 7: Chờ điều chỉnh
        /// - 8: Điều chỉnh
        /// - 9: Bị thay thế
        /// - 10: Bị điều chỉnh
        /// - 11: Trống (Đã cấp số, Chờ ký)
        /// - 12: Không sử dụng
        /// - 13: Chờ hủy
        /// - 14: Chờ điều chỉnh chiết khấu
        /// - 15: Điều chỉnh chiết khấu
        /// </summary>
        public int? InvoiceStatusID { get; set; }

        /// <summary>
        /// Mã tra cứu hóa đơn.
        /// VD: "KTORBDZIF"
        /// </summary>
        public string InvoiceCode { get; set; }

        /// <summary>
        /// Ngày ký hóa đơn (Bkav ký số thành công).
        /// </summary>
        public DateTime? SignedDate { get; set; }

        public string MTC { get; set; }
    }
}
