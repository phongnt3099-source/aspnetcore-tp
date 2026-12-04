using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    public class BkavInvoiceDto : EntityDto<Guid>
    {
        // ============ Thông tin cơ bản ============
        public int InvoiceTypeID { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string Note { get; set; }
        public string BillCode { get; set; }
        public string CurrencyID { get; set; }
        public decimal ExchangeRate { get; set; }

        // ============ Thông tin người mua ============
        public string BuyerName { get; set; }
        public string BuyerTaxCode { get; set; }
        public string BuyerUnitName { get; set; }
        public string BuyerAddress { get; set; }
        public string BuyerBankAccount { get; set; }

        // ============ Thanh toán & nhận HĐ ============
        public int PayMethodID { get; set; }
        public int ReceiveTypeID { get; set; }
        public string ReceiverEmail { get; set; }
        public string ReceiverMobile { get; set; }
        public string ReceiverAddress { get; set; }
        public string ReceiverName { get; set; }

        // ============ Tổng tiền ============
        public decimal SubTotal { get; set; }          // Tổng tiền hàng (chưa thuế)
        public decimal TaxAmount { get; set; }         // Tổng thuế
        public decimal DiscountAmount { get; set; }    // Tổng chiết khấu
        public decimal TotalAmount { get; set; }       // Tổng thanh toán

        // ============ Trạng thái nội bộ ============
        public InvoiceStatus Status { get; set; }
        public string StatusName => Status.ToString();
        public string ErrorMessage { get; set; }


        public string CancelReason { get; set; }
        public DateTime? CancelledAt { get; set; }

        // ============ Thông tin từ Bkav ============
        public string PartnerInvoiceStringID { get; set; }
        public string BkavInvoiceGUID { get; set; }
        public string BkavInvoiceForm { get; set; }
        public string BkavInvoiceSerial { get; set; }
        public int BkavInvoiceNo { get; set; }
        public string BkavMTC { get; set; }              // Mã tra cứu
        public int? BkavStatus { get; set; }             // Trạng thái từ Bkav (1-15)
        public DateTime? BkavSignedDate { get; set; }
        public int? TaxStatus { get; set; }
        public string TaxAuthorityCode { get; set; }

        // ============ Liên kết ============
        public Guid? PatientId { get; set; }
        public string PatientName { get; set; }
        public Guid? AppointmentId { get; set; }

        // ============ Chi tiết ============
        public List<BkavInvoiceItemDto> Items { get; set; } = new List<BkavInvoiceItemDto>();

        // ============ Audit ============
        public DateTime CreationTime { get; set; }
        public DateTime? LastModificationTime { get; set; }
    }

    /// <summary>
    /// Trạng thái hóa đơn trong hệ thống.
    /// </summary>
    public enum InvoiceStatus
    {
        /// <summary>Nháp — chưa gửi Bkav</summary>
        Draft = 0,

        /// <summary>Đã gửi Bkav, chờ xử lý</summary>
        Pending = 1,

        /// <summary>Bkav đã tạo HĐ</summary>
        Created = 2,

        /// <summary>Bkav đã phát hành (gửi cơ quan thuế)</summary>
        Published = 3,

        /// <summary>Đã hủy</summary>
        Cancelled = 4,

        /// <summary>Lỗi khi gửi Bkav</summary>
        Failed = 5
    }
}
