using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    /// <summary>
    /// Input để tạo hóa đơn mới.
    /// </summary>
    public class BkavCreateInvoiceInput : IValidatableObject
    {
        // ============ Thông tin cơ bản ============
        [Required]
        public DateTime InvoiceDate { get; set; } = DateTime.Now;

        [StringLength(500)]
        public string Note { get; set; }

        [StringLength(50)]
        public string BillCode { get; set; }

        [StringLength(10)]
        public string CurrencyID { get; set; } = "VND";

        [Range(0, double.MaxValue)]
        public decimal ExchangeRate { get; set; } = 1.0m;

        // ============ Thông tin người mua ============
        [Required]
        [StringLength(200)]
        public string BuyerName { get; set; }

        [StringLength(20)]
        public string BuyerTaxCode { get; set; }

        [StringLength(200)]
        public string BuyerUnitName { get; set; }

        [StringLength(500)]
        public string BuyerAddress { get; set; }

        [StringLength(100)]
        public string BuyerBankAccount { get; set; }

        // ============ Thanh toán & nhận HĐ ============
        [Required]
        [Range(1, 18)]
        public int PayMethodID { get; set; } = 1;

        [Required]
        [Range(1, 4)]
        public int ReceiveTypeID { get; set; } = 3;

        [StringLength(100)]
        public string ReceiverEmail { get; set; }

        [StringLength(20)]
        public string ReceiverMobile { get; set; }

        [StringLength(500)]
        public string ReceiverAddress { get; set; }

        [StringLength(200)]
        public string ReceiverName { get; set; }

        /// <summary>
        /// ID đối tác (idempotency key). Phải được sinh 1 LẦN khi enqueue job,
        /// KHÔNG sinh lại trong background job — tránh tạo trùng hóa đơn khi retry.
        /// </summary>
        public string PartnerInvoiceStringID { get; set; }

        // ============ Chi tiết ============
        [Required]
        [MinLength(1, ErrorMessage = "Hóa đơn phải có ít nhất 1 dòng hàng hóa/dịch vụ")]
        public List<BkavInvoiceItemDto> Items { get; set; }
            = new List<BkavInvoiceItemDto>();

        // ============ Liên kết ============
        public Guid? PatientId { get; set; }
        public Guid? AppointmentId { get; set; }

        // ============ Custom validation ============
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            // Nếu ReceiveTypeID = 1 hoặc 3 → phải có email
            if ((ReceiveTypeID == 1 || ReceiveTypeID == 3)
                && string.IsNullOrWhiteSpace(ReceiverEmail))
            {
                yield return new ValidationResult(
                    "Phải có email khi chọn hình thức nhận qua Email",
                    new[] { nameof(ReceiverEmail) });
            }

            // Nếu ReceiveTypeID = 2 hoặc 3 → phải có SĐT
            if ((ReceiveTypeID == 2 || ReceiveTypeID == 3)
                && string.IsNullOrWhiteSpace(ReceiverMobile))
            {
                yield return new ValidationResult(
                    "Phải có số điện thoại khi chọn hình thức nhận qua SMS",
                    new[] { nameof(ReceiverMobile) });
            }

            // Tổng tiền hàng phải > 0
            var totalAmount = Items?.Sum(i => i.Amount) ?? 0;
            if (totalAmount <= 0)
            {
                yield return new ValidationResult(
                    "Tổng tiền hàng phải lớn hơn 0",
                    new[] { nameof(Items) });
            }
        }
    }

    /// <summary>
    /// Input cho từng dòng hàng hóa/dịch vụ.
    /// </summary>
    public class CreateInvoiceItemInput
    {
        [Required]
        [StringLength(500)]
        public string ItemName { get; set; }

        [StringLength(50)]
        public string UnitName { get; set; }

        [Range(0.01, double.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0")]
        public decimal Qty { get; set; }

        [Range(0, double.MaxValue)]
        public decimal Price { get; set; }

        [Range(0, double.MaxValue)]
        public decimal Amount { get; set; }

        [Range(1, 6)]
        public int TaxRateID { get; set; } = 4;      // Mặc định: Không chịu thuế

        public decimal TaxRate { get; set; } = -1;

        [Range(0, double.MaxValue)]
        public decimal TaxAmount { get; set; }

        public bool IsDiscount { get; set; }
        public bool? IsIncrease { get; set; }
        public int ItemTypeID { get; set; }

        public Guid? DentalServiceId { get; set; }
    }
}
