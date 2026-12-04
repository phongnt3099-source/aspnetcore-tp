using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    public class InvoiceDetailWs
    {
        /// <summary>
        /// Tên hàng hóa, dịch vụ.
        /// Hoặc nội dung giảm giá/chiết khấu nếu IsDiscount = true.
        /// </summary>
        /// <example>"Chữ ký số Bkav CA ENT BN (bao gồm Thiết bị USB Token)"</example>
        public string ItemName { get; set; }

        /// <summary>
        /// Đơn vị tính hàng hóa, dịch vụ.
        /// </summary>
        /// <example>"Gói", "Cái", "Chiếc", "Lần"</example>
        public string UnitName { get; set; }

        /// <summary>
        /// Số lượng hàng hóa dịch vụ.
        /// </summary>
        public double Qty { get; set; }

        /// <summary>
        /// Giá của hàng hóa (đơn giá).
        /// </summary>
        public double Price { get; set; }

        /// <summary>
        /// Thành tiền hàng hóa dịch vụ (Qty × Price).
        /// Hoặc số tiền chiết khấu nếu IsDiscount = true.
        /// </summary>
        public double Amount { get; set; }

        /// <summary>
        /// ID thuế suất:
        /// - 1: 0%
        /// - 2: 5%
        /// - 3: 10%
        /// - 4: Không chịu thuế
        /// - 5: Không kê khai thuế
        /// - 6: Thuế suất khác
        /// </summary>
        public int TaxRateID { get; set; }

        /// <summary>
        /// Chi tiết thuế suất (%):
        /// - 0: 0%
        /// - 5: 5%
        /// - 10: 10%
        /// - -1: Không chịu thuế
        /// - -2: Không kê khai thuế
        /// - -4: xxx (giá trị khác)
        /// </summary>
        public double TaxRate { get; set; }

        /// <summary>
        /// Thành tiền thuế.
        /// </summary>
        public double TaxAmount { get; set; }

        /// <summary>
        /// Là chiết khấu ghi trên hóa đơn:
        /// - true: Đây là dòng chiết khấu
        /// - false/null: Hàng hóa/dịch vụ bình thường
        /// 
        /// Lưu ý: Để số dương, hệ thống Bkav sẽ tự trừ khi hiển thị.
        /// </summary>
        public bool? IsDiscount { get; set; }

        /// <summary>
        /// Hóa đơn bình thường hoặc điều chỉnh:
        /// - null: Hóa đơn bình thường
        /// - false: Dòng hàng bị điều chỉnh giảm
        /// - true: Dòng hàng bị điều chỉnh tăng
        /// </summary>
        public bool? IsIncrease { get; set; }

        /// <summary>
        /// Loại hàng hóa:
        /// - 0: Hàng hóa dịch vụ (mặc định)
        /// - 1: Thuế khác
        /// - 2: Phí khác
        /// - 3: Phí phục vụ
        /// - 4: Ghi chú
        /// - 10: Tiền đất giảm trừ khi tính thuế
        /// </summary>
        public int ItemTypeID { get; set; }
    }
}
