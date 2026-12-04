using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    public class BKAV_INVOICE_ENTITY
    {
        // ============ Khóa chính ============
        public Guid ID { get; set; }

        // ============ Thông tin cơ bản ============
        public int INVOICE_TYPE_ID { get; set; }
        public DateTime INVOICE_DATE { get; set; }
        public string NOTE { get; set; }
        public string BILL_CODE { get; set; }
        public string CURRENCY_ID { get; set; }
        public decimal EXCHANGE_RATE { get; set; }

        // ============ Người mua ============
        public string BUYER_NAME { get; set; }
        public string BUYER_TAX_CODE { get; set; }
        public string BUYER_UNIT_NAME { get; set; }
        public string BUYER_ADDRESS { get; set; }
        public string BUYER_BANK_ACCOUNT { get; set; }

        // ============ Thanh toán & nhận HĐ ============
        public int PAY_METHOD_ID { get; set; }
        public int RECEIVE_TYPE_ID { get; set; }
        public string RECEIVER_EMAIL { get; set; }
        public string RECEIVER_MOBILE { get; set; }
        public string RECEIVER_ADDRESS { get; set; }
        public string RECEIVER_NAME { get; set; }

        // ============ Tổng tiền ============
        public decimal SUB_TOTAL { get; set; }
        public decimal TAX_AMOUNT { get; set; }
        public decimal DISCOUNT_AMOUNT { get; set; }
        public decimal TOTAL_AMOUNT { get; set; }

        // ============ Trạng thái ============
        public int STATUS { get; set; }
        public string ERROR_MESSAGE { get; set; }
        public string CANCEL_REASON { get; set; }
        public DateTime? CANCELLED_AT { get; set; }

        // ============ Bkav ============
        public string PARTNER_INVOICE_STRING_ID { get; set; }
        public string BKAV_INVOICE_GUID { get; set; }
        public string BKAV_INVOICE_FORM { get; set; }
        public string BKAV_INVOICE_SERIAL { get; set; }
        public int BKAV_INVOICE_NO { get; set; }
        public string BKAV_MTC { get; set; }
        public int? BKAV_STATUS { get; set; }
        public DateTime? BKAV_SIGNED_DATE { get; set; }
        public int? TAX_STATUS { get; set; }
        public string TAX_AUTHORITY_CODE { get; set; }

        // ============ Liên kết ============
        public Guid? PATIENT_ID { get; set; }
        public Guid? APPOINTMENT_ID { get; set; }

        // ============ Đặc biệt cho SP ============
        public string ITEMS_JSON { get; set; }
        public string KEYWORD { get; set; }
        public int SKIP_COUNT { get; set; }
        public int MAX_RESULT_COUNT { get; set; }

        // ============ Result-only ============
        public int TOTAL_COUNT { get; set; }
        public string STATUS_NAME { get; set; }
        public string PATIENT_NAME { get; set; }
    }
}
