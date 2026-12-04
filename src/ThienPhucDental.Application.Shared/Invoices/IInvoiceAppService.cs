using Abp.Application.Services;
using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ThienPhucDental.Invoices.Dto;

namespace ThienPhucDental.Invoices
{
    /// <summary>
    /// Application Service quản lý hóa đơn điện tử.
    /// Client gọi qua HTTP API: /api/app/invoice/*
    /// 
    /// Sử dụng IBkavEInvoiceService bên trong để giao tiếp với Bkav eHoadon.
    /// </summary>
    public interface IInvoiceAppService : IApplicationService
    {
        // ============================================================
        //  CRUD CƠ BẢN
        // ============================================================

        /// <summary>
        /// Lấy chi tiết hóa đơn theo Id.
        /// </summary>
        /// <param name="id">Id hóa đơn (Guid)</param>
        /// <returns>Thông tin chi tiết hóa đơn</returns>
        Task<BkavInvoiceDto> GetAsync(Guid id);

        /// <summary>
        /// Lấy danh sách hóa đơn có phân trang + filter.
        /// </summary>
        /// <param name="input">Điều kiện filter và phân trang</param>
        /// <returns>Danh sách hóa đơn</returns>
        Task<PagedResultDto<BkavInvoiceDto>> GetListAsync(GetBkavInvoicesInput input);

        /// <summary>
        /// Tạo hóa đơn mới (gọi Bkav tạo HĐ điện tử).
        /// 
        /// Flow:
        /// 1. Lưu invoice vào DB (status = Pending)
        /// 2. Gọi Bkav (CmdType 100/110/111) tạo HĐ
        /// 3. Lưu InvoiceGUID, InvoiceForm, InvoiceSerial, MTC từ Bkav
        /// 4. Cập nhật status = Created
        /// </summary>
        /// <param name="input">Thông tin hóa đơn</param>
        /// <returns>Hóa đơn đã tạo</returns>
        Task<BkavInvoiceDto> CreateAsync(BkavCreateInvoiceInput input);

        /// <summary>
        /// Cập nhật hóa đơn chưa phát hành (CmdType 200).
        /// Chỉ áp dụng cho hóa đơn có status = Draft hoặc Created.
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <param name="input">Thông tin cập nhật</param>
        /// <returns>Hóa đơn đã cập nhật</returns>
        Task<BkavInvoiceDto> UpdateAsync(Guid id, BkavUpdateInvoiceInput input);

        /// <summary>
        /// Xóa hóa đơn chưa phát hành (CmdType 301).
        /// Chỉ áp dụng cho hóa đơn có status = Draft hoặc Created.
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        Task DeleteAsync(Guid id);

        // ============================================================
        //  NGHIỆP VỤ BKAV
        // ============================================================

        /// <summary>
        /// Phát hành hóa đơn (gửi cơ quan thuế).
        /// Chỉ áp dụng cho hóa đơn đã tạo (status = Created).
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <returns>Hóa đơn đã phát hành</returns>
        Task<BkavInvoiceDto> PublishAsync(Guid id);

        /// <summary>
        /// Hủy hóa đơn đã phát hành (CmdType 202).
        /// Yêu cầu lý do hủy (bắt buộc theo quy định thuế).
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <param name="input">Lý do hủy</param>
        /// <returns>Hóa đơn đã hủy</returns>
        Task<BkavInvoiceDto> CancelAsync(Guid id, BkavCancelInvoiceInput input);

        // ============================================================
        //  ĐỒNG BỘ VỚI BKAV
        // ============================================================

        /// <summary>
        /// Đồng bộ trạng thái hóa đơn từ Bkav (CmdType 801).
        /// Dùng khi muốn cập nhật trạng thái mới nhất.
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <returns>Hóa đơn đã đồng bộ</returns>
        Task<BkavInvoiceDto> SyncStatusAsync(Guid id);

        /// <summary>
        /// Đồng bộ hàng loạt trạng thái hóa đơn chờ xử lý.
        /// </summary>
        /// <returns>Số lượng hóa đơn đã đồng bộ</returns>
        Task<bool> SyncPendingInvoicesAsync(List<string> recordIds);

        /// <summary>
        /// Lấy lịch sử xử lý hóa đơn từ Bkav (CmdType 802).
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <returns>Danh sách lịch sử</returns>
        Task<List<BkavInvoiceHistoryDto>> GetHistoryAsync(Guid id);

        // ============================================================
        //  FILE HÓA ĐƠN
        // ============================================================

        /// <summary>
        /// Tải file PDF hóa đơn (CmdType 808).
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <returns>File PDF dạng Base64</returns>
        Task<BkavInvoiceFileDto> GetPdfAsync(Guid id);

        /// <summary>
        /// Tải file XML hóa đơn (CmdType 809).
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <returns>File XML dạng Base64</returns>
        Task<BkavInvoiceFileDto> GetXmlAsync(Guid id);

        /// <summary>
        /// Lấy link tra cứu hóa đơn (CmdType 804).
        /// </summary>
        /// <param name="id">Id hóa đơn</param>
        /// <returns>Link tra cứu</returns>
        Task<string> GetViewerLinkAsync(Guid id);

        // ============================================================
        //  TIỆN ÍCH
        // ============================================================

        /// <summary>
        /// Kiểm tra hóa đơn có thể hủy không.
        /// </summary>
        Task<bool> CanCancelAsync(Guid id);

        /// <summary>
        /// Kiểm tra hóa đơn có thể cập nhật không.
        /// </summary>
        Task<bool> CanUpdateAsync(Guid id);

        /// <summary>
        /// Gửi lại email hóa đơn cho khách hàng.
        /// </summary>
        Task ResendEmailAsync(Guid id, string email);
    }
}
