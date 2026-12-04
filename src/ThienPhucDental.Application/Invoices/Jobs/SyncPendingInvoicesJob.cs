using Abp.BackgroundJobs;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.Invoices.Dto;
using ThienPhucDental.ProcedureHelpers;

namespace ThienPhucDental.Invoices.Jobs
{
    public class SyncPendingInvoicesArgs
    {
        public long? CreatorUserId { get; set; }
        public int? TenantId { get; set; }
    }

    public class SyncPendingInvoicesJob : AsyncBackgroundJob<SyncPendingInvoicesArgs>, ITransientDependency
    {
        private readonly IInvoiceAppService _invoiceAppService;
        private readonly IStoreProcedureProvider _storeProcedureProvider;

        public SyncPendingInvoicesJob(
            IInvoiceAppService invoiceAppService,
            IStoreProcedureProvider storeProcedureProvider)
        {
            _invoiceAppService = invoiceAppService;
            _storeProcedureProvider = storeProcedureProvider;
        }

        public override async Task ExecuteAsync(SyncPendingInvoicesArgs args)
        {
            Logger.Info($"[SyncPendingInvoicesJob] Bắt đầu đồng bộ ngầm.");

            // 1. Lấy danh sách ID hoá đơn đang chờ (Ví dụ: Status = Pending)
            // Lưu ý: Tuỳ vào DB của bạn, có thể dùng Repository hoặc StoreProcedure
            var pendingInvoices = await _storeProcedureProvider.GetDataFromStoredProcedure<dynamic>(
                BkavStoreProcedureConsts.BKAV_INVOICE_SEARCH,
                new
                {
                    p_STATUS = (int)InvoiceStatus.Pending,
                    p_SKIP_COUNT = 0,
                    p_MAX_RESULT_COUNT = 10000 
                });

            var pendingInvoiceIds = pendingInvoices.Select(x => (Guid)x.ID).ToList();

            if (!pendingInvoiceIds.Any()) return;

            int successCount = 0;
            int failCount = 0;

            // 2. Chia nhỏ (Chunk) để tránh spam BKAV và giải phóng bộ nhớ
            foreach (var chunk in pendingInvoiceIds.Chunk(50))
            {
                foreach (var id in chunk)
                {
                    try
                    {
                        // Tái sử dụng chính xác hàm SyncStatusAsync bạn vừa viết!
                        await _invoiceAppService.SyncStatusAsync(id);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        Logger.Warn($"[SyncPendingInvoicesJob] Lỗi sync HĐ {id}: {ex.Message}");
                    }
                }

                // Nghỉ 500ms giữa các chunk để nhường đường cho HTTP Request
                await Task.Delay(500);
            }

            Logger.Info($"[SyncPendingInvoicesJob] Hoàn tất: {successCount} thành công, {failCount} lỗi.");

            // 3. Bắn thông báo SignalR (nếu bạn muốn giống bên Create)
            // await _appNotifier.SendMessageAsync(...)
        }
    }
}