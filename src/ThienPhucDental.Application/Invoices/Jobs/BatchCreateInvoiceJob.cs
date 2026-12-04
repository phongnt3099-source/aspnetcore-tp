using Abp;
using Abp.BackgroundJobs;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Notifications;
using Hangfire;
using Abp.RealTime;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ThienPhucDental.Bkav;
using ThienPhucDental.Bkav.Dto;
using ThienPhucDental.Bkav.Helpers;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.Invoices.Dto;
using ThienPhucDental.Notifications;
using ThienPhucDental.ProcedureHelpers;
using Abp.Domain.Uow;

namespace ThienPhucDental.Invoices.Jobs
{
    [Queue("batch")]
    public class BatchCreateInvoiceJob : AsyncBackgroundJob<BatchCreateInvoiceArgs>, ITransientDependency
    {
        private readonly IStoreProcedureProvider _storeProcedureProvider;
        private readonly IBkavEInvoiceService _bkavService;
        private readonly IAppNotifier _appNotifier;
        private readonly IOnlineClientManager _onlineClientManager;
        private readonly IRepository<BatchJob, Guid> _batchJobRepository;
        private readonly IUnitOfWorkManager _unitOfWorkManager;

        public BatchCreateInvoiceJob(
            IStoreProcedureProvider storeProcedureProvider,
            IBkavEInvoiceService bkavService,
            IAppNotifier appNotifier,
            IOnlineClientManager onlineClientManager,
            IRepository<BatchJob, Guid> batchJobRepository,
            IUnitOfWorkManager unitOfWorkManager)
        {
            _storeProcedureProvider = storeProcedureProvider;
            _bkavService = bkavService;
            _appNotifier = appNotifier;
            _onlineClientManager = onlineClientManager;
            _batchJobRepository = batchJobRepository;
            _unitOfWorkManager = unitOfWorkManager;
        }

        public override async Task ExecuteAsync(BatchCreateInvoiceArgs args)
        {
            Logger.Info($"[BatchCreateInvoiceJob] Bắt đầu | BatchId: {args.BatchId} | Count: {args.Invoices.Count}");

            var targetUser = args.CreatorUserId.HasValue && args.CreatorUserId.Value > 0
                ? new UserIdentifier(args.TenantId, args.CreatorUserId.Value)
                : null;

            // Timeout cứng cho toàn bộ job: 15 phút
            using var jobCts = new CancellationTokenSource(TimeSpan.FromMinutes(15));

            await UpdateBatchStatusAsync(args.BatchId, BatchJobStatus.Processing);

            // Heartbeat: báo FE biết job còn sống mỗi 30 giây
            using var heartbeatCts = new CancellationTokenSource();
            var heartbeatTask = Task.Run(async () =>
            {
                try
                {
                    while (!heartbeatCts.IsCancellationRequested)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(30), heartbeatCts.Token);
                        if (targetUser != null)
                        {
                            try
                            {
                                await _appNotifier.SendMessageAsync(
                                    notificationName: "App.Batch.Heartbeat",
                                    message: $"Job {args.BatchId} đang chạy...",
                                    userIds: new[] { targetUser },
                                    severity: NotificationSeverity.Info);
                            }
                            catch (Exception hbEx)
                            {
                                Logger.Warn("[BatchCreateInvoiceJob] Heartbeat notify failed", hbEx);
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { /* normal shutdown */ }
            });

            var succeeded = 0;
            var failed = 0;
            var processed = 0;
            var errors = new List<string>();
            var completed = false;   // flag: đã ghi terminal status chưa

            try
            {
                // =====================================================================
                // BƯỚC 1: INSERT HÀNG LOẠT VÀO DB VỚI TRẠNG THÁI PENDING (1 LẦN GỌI)
                // =====================================================================
                Logger.Info($"[BatchCreateInvoiceJob] Đang lưu {args.Invoices.Count} hóa đơn vào DB (Pending)...");

                var invoiceDbIds = new Dictionary<string, Guid>(args.Invoices.Count);
                var invoicesToInsert = new List<BKAV_INVOICE_ENTITY>(args.Invoices.Count);
                var itemsToInsert = new List<List<BkavInvoiceItemDto>>(args.Invoices.Count);

                foreach (var input in args.Invoices)
                {
                    var entity = BkavInvoicePersistenceHelper.BuildEntity(input, null, InvoiceStatus.Pending);
                    invoiceDbIds[input.PartnerInvoiceStringID] = entity.ID;
                    invoicesToInsert.Add(entity);
                    itemsToInsert.Add(input.Items);
                }

                var insertResult = (await _storeProcedureProvider
                    .GetMultiResultValueFromStore(
                        BkavStoreProcedureConsts.BKAV_INVOICE_INS_MULTI,
                        new
                        {
                            p_INVOICE_DATA = JsonSerializer.Serialize(invoicesToInsert),
                            p_ITEMS_DATA = BkavInvoicePersistenceHelper.SerializeMultiInvoiceItems(itemsToInsert),
                            p_MAKER_ID = args.CreatorUserName ?? "system"
                        }))
                    .FirstOrDefault();

                if (insertResult == null || insertResult.Result != "1")
                {
                    var errorDesc = insertResult?.ErrorDesc ?? "Lỗi không xác định từ DB.";
                    var errorBillCode = insertResult?.ErrorBillCode;

                    string fullErrorMsg = $"Có lỗi xảy ra với các hồ sơ này, vui lòng kiểm tra lại. Chi tiết: {errorDesc}";
                    if (!string.IsNullOrEmpty(errorBillCode))
                    {
                        fullErrorMsg = $"Có lỗi xảy ra với các hồ sơ này, vui lòng kiểm tra lại. Chi tiết: {errorDesc}";
                    }

                    throw new Exception(fullErrorMsg);
                }

                // =====================================================================
                // BƯỚC 2: GỌI BKAV SONG SONG (PARALLEL) VÀ GOM KẾT QUẢ
                // =====================================================================
                var chunks = args.Invoices.Chunk(args.ChunkSize).ToList();
                Logger.Info($"[BatchCreateInvoiceJob] Bắt đầu gọi Bkav cho {chunks.Count} chunks.");

                var invoicesToUpdate = new List<object>(args.Invoices.Count);
                var lockObj = new object();
                var semaphore = new SemaphoreSlim(3);

                var tasks = chunks.Select(async chunk =>
                {
                    // Nếu job đã timeout → không gửi thêm request mới
                    if (jobCts.IsCancellationRequested)
                    {
                        var chunkList = chunk.ToList();
                        var cancelled = new List<BKAV_INVOICE_ENTITY>(chunkList.Count);
                        foreach (var input in chunkList)
                        {
                            var entity = BkavInvoicePersistenceHelper.BuildEntity(input, null, InvoiceStatus.Failed);
                            entity.ID = invoiceDbIds[input.PartnerInvoiceStringID];
                            entity.ERROR_MESSAGE = "Job bị hủy do timeout trước khi gửi tới Bkav.";
                            cancelled.Add(entity);
                        }

                        lock (lockObj)
                        {
                            invoicesToUpdate.AddRange(cancelled);
                            processed += chunkList.Count;
                            failed += chunkList.Count;
                        }
                        return;
                    }

                    await semaphore.WaitAsync();
                    try
                    {
                        var chunkList = chunk.ToList();
                        var invoiceDataList = chunkList.Select(BuildInvoiceDataWs).ToList();

                        // Truyền cancellation token vào service nếu có hỗ trợ
                        var bkavResult = await _bkavService.ExecCommandAsync(100, invoiceDataList);

                        var chunkUpdates = new List<BKAV_INVOICE_ENTITY>(chunkList.Count);

                        if (bkavResult.Status != 0)
                        {
                            foreach (var input in chunkList)
                            {
                                var entity = BkavInvoicePersistenceHelper.BuildEntity(input, null, InvoiceStatus.Failed);
                                entity.ID = invoiceDbIds[input.PartnerInvoiceStringID];
                                entity.ERROR_MESSAGE = bkavResult.Object?.ToString();
                                chunkUpdates.Add(entity);
                            }
                        }
                        else
                        {
                            var bkavInvoices = _bkavService.DeserializeBkavResult<List<BkavInvoiceResult>>(bkavResult.Object);
                            var bkavByPartner = bkavInvoices?
                                .Where(x => !string.IsNullOrEmpty(x.PartnerInvoiceStringID))
                                .GroupBy(x => x.PartnerInvoiceStringID)
                                .ToDictionary(g => g.Key, g => g.First())
                                ?? new Dictionary<string, BkavInvoiceResult>();

                            foreach (var input in chunkList)
                            {
                                bkavByPartner.TryGetValue(input.PartnerInvoiceStringID, out var bkavInvoice);

                                var status = bkavInvoice != null && bkavInvoice.Status == 0
                                    ? InvoiceStatus.Created
                                    : InvoiceStatus.Failed;

                                var entity = BkavInvoicePersistenceHelper.BuildEntity(input, bkavInvoice, status);
                                entity.ID = invoiceDbIds[input.PartnerInvoiceStringID];

                                if (status == InvoiceStatus.Failed)
                                    entity.ERROR_MESSAGE = bkavInvoice?.MessLog ?? "Lỗi không xác định từ Bkav";

                                chunkUpdates.Add(entity);
                            }
                        }

                        lock (lockObj)
                        {
                            invoicesToUpdate.AddRange(chunkUpdates);
                            processed += chunkList.Count;
                            succeeded += chunkUpdates.Count(u => u.STATUS == (int)InvoiceStatus.Created);
                            failed += chunkUpdates.Count(u => u.STATUS == (int)InvoiceStatus.Failed);

                            _ = PushProgressAsync(args, targetUser, processed, succeeded, failed);
                        }
                    }
                    catch (Exception ex)
                    {
                        lock (lockObj)
                        {
                            errors.Add($"Chunk error: {ex.Message}");
                            failed += chunk.Count();
                            processed += chunk.Count();
                        }
                        Logger.Error($"[BatchCreateInvoiceJob] Chunk failed", ex);
                    }
                    finally
                    {
                        semaphore.Release();
                    }
                });

                // Chờ tất cả task với timeout 12 phút (chừa 3 phút cho update DB)
                try
                {
                    await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromMinutes(12), jobCts.Token);
                }
                catch (TimeoutException)
                {
                    throw new Exception("Job vượt quá thời gian xử lý (12 phút). Đã hủy các request chưa hoàn tất.");
                }
                catch (OperationCanceledException)
                {
                    throw new Exception("Job bị hủy do timeout toàn cục.");
                }

                // =====================================================================
                // BƯỚC 3: UPDATE HÀNG LOẠT KẾT QUẢ VÀO DB (1 LẦN GỌI)
                // =====================================================================
                Logger.Info($"[BatchCreateInvoiceJob] Đang cập nhật kết quả {invoicesToUpdate.Count} hóa đơn vào DB...");

                if (invoicesToUpdate.Any())
                {
                    var updResult = (await _storeProcedureProvider
                        .GetMultiResultValueFromStore(
                            BkavStoreProcedureConsts.BKAV_INVOICE_UPD_MULTI,
                            new
                            {
                                p_INVOICE_DATA = JsonSerializer.Serialize(invoicesToUpdate),
                                p_MAKER_ID = args.CreatorUserName ?? "system"
                            }))
                        .FirstOrDefault();

                    if (updResult == null || updResult.Result != "1")
                    {
                        Logger.Error($"[BatchCreateInvoiceJob] Lỗi Update DB Multi: {updResult?.ErrorDesc}");
                        errors.Add("Lỗi cập nhật DB Hàng Loạt: " + updResult?.ErrorDesc);
                    }
                }

                // =====================================================================
                // BƯỚC 4: HOÀN TẤT VÀ GỬI THÔNG BÁO
                // =====================================================================
                var finalStatus = failed == 0 ? BatchJobStatus.Completed : BatchJobStatus.PartialFailed;
                await UpdateBatchStatusAsync(args.BatchId, finalStatus, succeeded, failed, errors);
                completed = true;

                if (targetUser != null)
                {
                    await _appNotifier.SendMessageAsync(
                        notificationName: "App.Batch.Completed",
                        message: failed == 0
                            ? $"Hoàn tất: {succeeded}/{args.Invoices.Count} hóa đơn thành công"
                            : $"Hoàn tất: {succeeded} thành công, {failed} lỗi (Tổng: {args.Invoices.Count})",
                        userIds: new[] { targetUser },
                        severity: failed == 0 ? NotificationSeverity.Success : NotificationSeverity.Warn
                    );
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"[BatchCreateInvoiceJob] Fatal | BatchId: {args.BatchId}", ex);

                // Luôn cố ghi terminal status kể cả khi exception
                try
                {
                    var unprocessed = args.Invoices.Count - processed;
                    var totalFailed = failed + Math.Max(0, unprocessed);

                    await UpdateBatchStatusAsync(
                        args.BatchId,
                        BatchJobStatus.Failed,
                        succeeded,
                        totalFailed,
                        new List<string> { ex.Message });
                    completed = true;

                    // Notify FE để giải phóng UI
                    if (targetUser != null)
                    {
                        try
                        {
                            await _appNotifier.SendMessageAsync(
                                notificationName: "App.Batch.Completed",
                                message: $"Job thất bại: {ex.Message}",
                                userIds: new[] { targetUser },
                                severity: NotificationSeverity.Error);
                        }
                        catch (Exception notifyEx)
                        {
                            Logger.Warn("[BatchCreateInvoiceJob] Failed to send failure notification", notifyEx);
                        }
                    }
                }
                catch (Exception innerEx)
                {
                    Logger.Error("[BatchCreateInvoiceJob] Không thể update terminal status", innerEx);
                }
            }
            finally
            {
                // Dừng heartbeat
                heartbeatCts.Cancel();
                try { await heartbeatTask; } catch { /* ignore */ }

                // Nếu vì lý do gì đó vẫn chưa terminal → ép về Failed để FE không chờ
                if (!completed)
                {
                    Logger.Warn($"[BatchCreateInvoiceJob] Job kết thúc bất thường, ép về Failed | BatchId: {args.BatchId}");
                    try
                    {
                        await UpdateBatchStatusAsync(
                            args.BatchId,
                            BatchJobStatus.Failed,
                            succeeded,
                            failed,
                            new List<string> { "Job kết thúc bất thường (process crash / timeout / kill)." });

                        if (targetUser != null)
                        {
                            try
                            {
                                await _appNotifier.SendMessageAsync(
                                    notificationName: "App.Batch.Completed",
                                    message: "Job kết thúc bất thường. Vui lòng kiểm tra lại danh sách hoá đơn.",
                                    userIds: new[] { targetUser },
                                    severity: NotificationSeverity.Error);
                            }
                            catch (Exception notifyEx)
                            {
                                Logger.Warn("[BatchCreateInvoiceJob] Failed to send fallback notification", notifyEx);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Error("[BatchCreateInvoiceJob] Fallback terminal status failed", ex);
                    }
                }
            }
        }

        // ============================================================
        //  PRIVATE HELPERS
        // ============================================================

        private InvoiceDataWs BuildInvoiceDataWs(BkavCreateInvoiceInput input)
        {
            return new InvoiceDataWs
            {
                Invoice = new BkavInvoice
                {
                    InvoiceTypeID = 1,
                    InvoiceDate = input.InvoiceDate,
                    BuyerName = input.BuyerName,
                    BuyerTaxCode = input.BuyerTaxCode ?? "",
                    BuyerUnitName = input.BuyerUnitName ?? "",
                    BuyerAddress = input.BuyerAddress ?? "",
                    BuyerBankAccount = input.BuyerBankAccount ?? "",
                    PayMethodID = input.PayMethodID,
                    ReceiveTypeID = input.ReceiveTypeID,
                    ReceiverEmail = input.ReceiverEmail,
                    ReceiverMobile = input.ReceiverMobile,
                    ReceiverAddress = input.ReceiverAddress ?? "",
                    ReceiverName = input.ReceiverName ?? "",
                    Note = input.Note,
                    BillCode = input.BillCode,
                    CurrencyID = input.CurrencyID ?? "VND",
                    ExchangeRate = input.ExchangeRate,
                    MTC = GenerateMTC(),
                },
                ListInvoiceDetailsWS = input.Items.Select(i => new InvoiceDetailWs
                {
                    ItemName = i.ItemName,
                    UnitName = i.UnitName,
                    Qty = (double)i.Qty,
                    Price = (double)i.Price,
                    Amount = (double)i.Amount,
                    TaxRateID = i.TaxRateID,
                    TaxRate = (double)i.TaxRate,
                    TaxAmount = (double)i.TaxAmount,
                    IsDiscount = i.IsDiscount,
                    IsIncrease = i.IsIncrease,
                    ItemTypeID = i.ItemTypeID
                }).ToList(),
                PartnerInvoiceID = 0,
                PartnerInvoiceStringID = input.PartnerInvoiceStringID
            };
        }

        private async Task UpdateBatchStatusAsync(Guid batchId, BatchJobStatus status, int? succeeded = null, int? failed = null, List<string> errors = null)
        {
            try
            {
                using (var uow = _unitOfWorkManager.Begin(new UnitOfWorkOptions
                {
                    Scope = System.Transactions.TransactionScopeOption.RequiresNew,
                    IsTransactional = true
                }))
                {
                    var batch = await _batchJobRepository.GetAsync(batchId);
                    batch.Status = status;
                    batch.SuccessCount = succeeded ?? batch.SuccessCount;
                    batch.FailedCount = failed ?? batch.FailedCount;

                    if (status == BatchJobStatus.Processing && !batch.StartedAt.HasValue)
                        batch.StartedAt = DateTime.Now;

                    if (status == BatchJobStatus.Completed || status == BatchJobStatus.PartialFailed || status == BatchJobStatus.Failed)
                        batch.CompletedAt = DateTime.Now;

                    if (errors != null && errors.Any())
                        batch.ErrorMessage = string.Join("\n", errors.Take(50));

                    await _batchJobRepository.UpdateAsync(batch);
                    await uow.CompleteAsync(); // Bắt buộc phải gọi CompleteAsync để commit
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"[BatchCreateInvoiceJob] UpdateBatchStatus failed", ex);
                throw;   //  RETHROW để caller biết (quan trọng cho fallback)
            }
        }

        private async Task PushProgressAsync(BatchCreateInvoiceArgs args, UserIdentifier targetUser, int processed, int succeeded, int failed)
        {
            if (targetUser == null) return;
            var percent = (int)((double)processed / args.Invoices.Count * 100);
            await _appNotifier.SendMessageAsync(
                notificationName: "App.Batch.Progress",
                message: $"Đang xử lý: {processed}/{args.Invoices.Count} ({percent}%) - Thành công: {succeeded}, Lỗi: {failed}",
                userIds: new[] { targetUser },
                severity: NotificationSeverity.Info
            );
        }

        private static string Truncate(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? s : s.Substring(0, max);

        private string GenerateMTC()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var random = new Random();
            return new string(Enumerable.Repeat(chars, 10).Select(s => s[random.Next(s.Length)]).ToArray());
        }
    }
}