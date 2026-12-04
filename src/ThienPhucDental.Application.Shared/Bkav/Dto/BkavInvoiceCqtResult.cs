using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    public class BkavInvoiceCqtResult
    {
        /// <summary>
        /// Bkav Status (1-15):
        /// 1 = Mới tạo, 2 = Đã phát hành, 3 = Đã hủy...
        /// </summary>
        public int BkavStatus { get; set; }

        /// <summary>
        /// Status từ cơ quan thuế (32, 33...).
        /// </summary>
        public int TaxStatus { get; set; }

        /// <summary>
        /// ⭐ Mã CQT — dùng làm ID phiếu trên hệ thống của CQT.
        /// </summary>
        public string TaxAuthorityCode { get; set; }

        /// <summary>
        /// Nội dung lỗi (nếu có).
        /// </summary>
        public string ErrorContent { get; set; }
    }
}
