using Abp;
using Abp.BackgroundJobs;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.Notifications;
using Abp.Threading.BackgroundWorkers;
using Abp.Threading.Timers;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using ThienPhucDental.Notifications;

namespace ThienPhucDental.Invoices.Jobs
{
    /// <summary>
    /// Worker chạy ngầm định kỳ để dọn dẹp các BatchJob bị kẹt ở trạng thái Processing.
    /// </summary>
    public class BatchJobWatchdogWorker : PeriodicBackgroundWorkerBase, ISingletonDependency
    {
        private readonly IRepository<BatchJob, Guid> _batchJobRepository;
        private readonly IAppNotifier _appNotifier;

        // Quét mỗi 5 phút
        private const int CheckIntervalMinutes = 5;
        // Job kẹt quá 20 phút thì coi như chết
        private const int StuckThresholdMinutes = 20;

        public BatchJobWatchdogWorker(
            AbpTimer timer,
            IRepository<BatchJob, Guid> batchJobRepository,
            IAppNotifier appNotifier)
            : base(timer)
        {
            _batchJobRepository = batchJobRepository;
            _appNotifier = appNotifier;

            // Cấu hình thời gian chạy: 5 phút
            Timer.Period = CheckIntervalMinutes * 60 * 1000;
        }

        protected override void DoWork()
        {
            // PeriodicBackgroundWorkerBase yêu cầu hàm void, nên ta dùng Task.Run để gọi hàm async
            Task.Run(async () =>
            {
                try
                {
                    await CheckAndCleanStuckJobsAsync();
                }
                catch (Exception ex)
                {
                    Logger.Error("[BatchJobWatchdogWorker] Lỗi khi quét các BatchJob bị kẹt", ex);
                }
            });
        }

        private async Task CheckAndCleanStuckJobsAsync()
        {
            var cutoffTime = DateTime.Now.AddMinutes(-StuckThresholdMinutes);

            using (var uow = UnitOfWorkManager.Begin())
            {
                // Tìm các Job đang Processing mà thời gian bắt đầu đã vượt quá ngưỡng (20 phút)
                var stuckJobs = await _batchJobRepository.GetAll()
                    .Where(x => x.Status == BatchJobStatus.Processing
                             && x.StartedAt != null
                             && x.StartedAt < cutoffTime)
                    .ToListAsync();

                if (!stuckJobs.Any())
                {
                    return;
                }

                Logger.Warn($"[BatchJobWatchdogWorker] Phát hiện {stuckJobs.Count} BatchJob bị kẹt. Tiến hành dọn dẹp...");

                foreach (var batch in stuckJobs)
                {
                    // 1. Đánh dấu thất bại
                    batch.Status = BatchJobStatus.Failed;
                    batch.CompletedAt = DateTime.Now;
                    batch.ErrorMessage = $"[Hệ thống] Job bị treo (không phản hồi quá {StuckThresholdMinutes} phút). Đã tự động đánh dấu thất bại. Vui lòng kiểm tra lại danh sách hóa đơn.";

                    // Những hóa đơn chưa xử lý xong thì cộng dồn vào số lượng Failed (nếu cần)
                    var unprocessed = batch.TotalCount - (batch.SuccessCount + batch.FailedCount);
                    if (unprocessed > 0)
                    {
                        batch.FailedCount += unprocessed;
                    }

                    await _batchJobRepository.UpdateAsync(batch);

                    // 2. Gửi thông báo (SignalR / Notification) cho user đang chờ
                    if (batch.CreatorUserId.HasValue && batch.CreatorUserId.Value > 0)
                    {
                        var targetUser = new UserIdentifier(batch.TenantId, batch.CreatorUserId.Value);

                        await _appNotifier.SendMessageAsync(
                            notificationName: "App.Batch.Completed", // Dùng chung event Completed để FE tự động tắt loading
                            message: "Job tạo hoá đơn hàng loạt bị treo và đã bị huỷ tự động. Vui lòng tải lại danh sách.",
                            userIds: new[] { targetUser },
                            severity: NotificationSeverity.Error
                        );
                    }
                }

                await uow.CompleteAsync();
            }
        }
    }
}