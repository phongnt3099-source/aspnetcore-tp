using System.Threading.Tasks;
using ThienPhucDental.Bkav.Dto;

namespace ThienPhucDental.Bkav
{
    /// <summary>
    /// Interface gọi Bkav eHoaDon WebService.
    /// 
    /// LƯU Ý: Đây là INTEGRATION SERVICE, KHÔNG phải Application Service.
    /// - KHÔNG kế thừa IApplicationService (không expose HTTP API)
    /// - Chỉ dùng nội bộ bởi InvoiceAppService
    /// </summary>
    public interface IBkavEInvoiceService
    {
        // ============================================================
        //  CORE — Gọi ExecCommand chung
        // ============================================================

        /// <summary>
        /// Gọi Bkav ExecCommand với CmdType và CommandObject.
        /// Đây là method core — tất cả các method khác đều gọi qua method này.
        /// </summary>
        /// <param name="cmdType">Mã lệnh (100, 110, 200, 202, 800, 801, 802, 808, 809...)</param>
        /// <param name="commandObject">Object tham số đầu vào (tùy CmdType)</param>
        /// <returns>BkavResult { Status, Object, IsOk, IsError }</returns>
        Task<BkavResult> ExecCommandAsync(int cmdType, object commandObject);

        // ============================================================
        //  NGHIỆP VỤ — Wrapper theo CmdType
        // ============================================================

        /// <summary>
        /// Tạo hóa đơn mới (CmdType 100/110/111).
        /// </summary>
        Task<BkavResult> CreateInvoiceAsync(InvoiceDataWs invoice);

        /// <summary>
        /// Lấy trạng thái hóa đơn (CmdType 801).
        /// </summary>
        Task<BkavResult> GetInvoiceStatusAsync(string invoiceGuid);

        /// <summary>
        /// Lấy chi tiết hóa đơn (CmdType 800).
        /// </summary>
        Task<BkavResult> GetInvoiceDetailAsync(string invoiceGuid);

        /// <summary>
        /// Hủy hóa đơn đã phát hành (CmdType 202).
        /// </summary>
        Task<BkavResult> CancelInvoiceAsync(string partnerInvoiceStringId);

        /// <summary>
        /// Xóa hóa đơn chưa phát hành (CmdType 301).
        /// </summary>
        Task<BkavResult> DeleteInvoiceAsync(string partnerInvoiceStringId);

        /// <summary>
        /// Lấy lịch sử xử lý hóa đơn (CmdType 802).
        /// </summary>
        Task<BkavResult> GetInvoiceHistoryAsync(string invoiceGuid);

        /// <summary>
        /// Lấy file PDF hóa đơn dạng Base64 (CmdType 808).
        /// </summary>
        Task<BkavResult> GetInvoicePdfAsync(string partnerInvoiceStringId);

        /// <summary>
        /// Lấy file XML hóa đơn dạng Base64 (CmdType 809).
        /// </summary>
        Task<BkavResult> GetInvoiceXmlAsync(string partnerInvoiceStringId);

        /// <summary>
        /// Lấy link tra cứu hóa đơn (CmdType 804).
        /// </summary>
        Task<BkavResult> GetInvoiceViewerLinkAsync(string partnerInvoiceStringId);

        /// <summary>
        /// Lấy thông tin doanh nghiệp theo MST (CmdType 904).
        /// </summary>
        Task<BkavResult> GetBusinessInfoAsync(string taxCode);

        // ============================================================
        //  HELPER — Deserialize kết quả Bkav
        // ============================================================

        /// <summary>
        /// Deserialize BkavResult.Object (thường là JsonElement) thành T.
        /// 
        /// VD:
        ///   var bkavInvoice = _bkavService.DeserializeBkavResult&lt;BkavInvoiceResult&gt;(result.Object);
        ///   var history = _bkavService.DeserializeBkavResult&lt;List&lt;BkavHistoryItem&gt;&gt;(result.Object);
        /// </summary>
        T DeserializeBkavResult<T>(object bkavObject);

        /// <summary>
        /// Lấy trạng thái + Mã CQT (CmdType 850).
        /// </summary>
        Task<BkavResult> GetInvoiceStatusWithCqtAsync(string invoiceGuid);
    }
}