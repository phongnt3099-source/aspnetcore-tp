using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.BackgroundJobs;
using Abp.Domain.Repositories;
using Abp.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using ThienPhucDental.Authorization;
using ThienPhucDental.BatchJobs.Dto;
using ThienPhucDental.Bkav;
using ThienPhucDental.Bkav.Dto;
using ThienPhucDental.Bkav.Helpers;
using ThienPhucDental.Common;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.CoreModule.Utils;
using ThienPhucDental.Invoices.Dto;
using ThienPhucDental.Invoices.Jobs;
using ThienPhucDental.Medical;
using ThienPhucDental.Medical.Dto;

namespace ThienPhucDental.Invoices
{
    [AbpAuthorize]
    public class InvoiceAppService : ThienPhucDentalAppServiceBase, IInvoiceAppService
    {
        private readonly IBkavEInvoiceService _bkavService;

        private readonly IBackgroundJobManager _backgroundJobManager;
        private readonly IRepository<BatchJob, Guid> _batchJobRepository;
        private readonly IEMRAppService _emrService;

        public InvoiceAppService(
            IBkavEInvoiceService bkavService,
            IBackgroundJobManager backgroundJobManager,
            IRepository<BatchJob, Guid> batchJobRepository,
            IEMRAppService emrService)
        {
            _bkavService = bkavService;

            _backgroundJobManager = backgroundJobManager;
            _batchJobRepository = batchJobRepository;
            _emrService = emrService;
        }

        //=======================================================
        //  CRUD CƠ BẢN
        //=======================================================

        public async Task<BkavInvoiceDto> GetAsync(Guid id)
        {
            // Gọi SP lấy hóa đơn
            var entity = (await storeProcedureProvider
                .GetDataFromStoredProcedure<BKAV_INVOICE_ENTITY>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_GET_BY_ID,
                    new { p_ID = id }))
                .FirstOrDefault();

            if (entity == null)
                throw new UserFriendlyException("Không tìm thấy hóa đơn");

            // Gọi SP lấy danh sách items
            var items = await storeProcedureProvider
                .GetDataFromStoredProcedure<BKAV_INVOICE_ITEM_ENTITY>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_ITEM_GET_BY_INVOICE,
                    new { p_INVOICE_ID = id });

            // Map sang DTO
            var dto = ObjectMapper.Map<BkavInvoiceDto>(entity);
            dto.Items = ObjectMapper.Map<List<BkavInvoiceItemDto>>(items);

            return dto;
        }

        public async Task<PagedResultDto<BkavInvoiceDto>> GetListAsync(GetBkavInvoicesInput input)
        {
            var spParams = new
            {
                p_KEYWORD = input.Filter,
                p_STATUS = input.Status.HasValue ? (int)input.Status.Value : -1,
                p_PATIENT_ID = input.PatientId,
                p_FROM_DATE = input.FromDate,
                p_TO_DATE = input.ToDate,
                p_SKIP_COUNT = input.SkipCount,
                p_MAX_RESULT_COUNT = input.MaxResultCount,
                MaxResultCount = AppConsts.DefaultPageSize
            };

            var result = await storeProcedureProvider
                .GetPagingData<BKAV_INVOICE_ENTITY>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_SEARCH, spParams);

            var dtos = ObjectMapper.Map<List<BkavInvoiceDto>>(result.Items);
            return new PagedResultDto<BkavInvoiceDto>(result.TotalCount, dtos);
        }

        //[AbpAuthorize(AppPermissions.Pages_BkavInvoice_Create)]
        [AbpAuthorize]
        public async Task<BkavInvoiceDto> CreateAsync(BkavCreateInvoiceInput input)
        {
            // 1. Sử dụng Helper để khởi tạo Entity (đã bao gồm tính toán tiền và ITEMS_JSON)
            var entity = BkavInvoicePersistenceHelper.BuildEntity(
                input,
                bkavResult: null,
                status: InvoiceStatus.Pending
            );

            // 2. Gọi SP Insert — TRUYỀN 3 PARAMS JSON
            var insertParams = new
            {
                p_INVOICE_DATA = JsonSerializer.Serialize(entity),
                p_ITEMS_DATA = BkavInvoicePersistenceHelper.SerializeItemsToJson(input.Items),
                p_RECORD_ID = input.BillCode,
                p_MAKER_ID = GetCurrentUserName()
            };

            var insertResult = (await storeProcedureProvider
                .GetMultiResultValueFromStore(
                    BkavStoreProcedureConsts.BKAV_INVOICE_INS, insertParams))
                .FirstOrDefault();

            // SP trả '1' là thành công, '0' là thất bại
            if (insertResult == null || insertResult.Result != "1")
            {
                var errMsg = insertResult != null ? insertResult.ErrorDesc : "null result";

                Logger.Warn($"[BkavInvoice.Create] SP Insert FAILED | " +
                            $"ID: {entity.ID} | Error: {errMsg}");

                throw new UserFriendlyException("Lỗi lưu hóa đơn: " + errMsg);
            }

            // 3. Gọi Bkav tạo hóa đơn
            try
            {
                var invoiceData = MapToInvoiceDataWs(entity, input.Items);
                var bkavResult = await _bkavService.CreateInvoiceAsync(invoiceData);

                // LOG BUG: Bkav trả lỗi (tầng 1 - wrapper)
                if (bkavResult.Status != 0)
                {
                    var errMsg = bkavResult.Object != null ? bkavResult.Object.ToString() : "Unknown";

                    Logger.Warn($"[BkavInvoice.Create] Bkav FAILED | " +
                                $"ID: {entity.ID} | Status: {bkavResult.Status} | Error: {errMsg}");

                    await UpdateStatusAsync(entity.ID, InvoiceStatus.Failed, errMsg);
                    throw new UserFriendlyException("Lỗi tạo hóa đơn Bkav: " + errMsg);
                }

                // SỬA: Bkav trả về ARRAY → deserialize thành List
                var bkavInvoices = _bkavService
                    .DeserializeBkavResult<List<BkavInvoiceResult>>(bkavResult.Object);

                // LOG BUG: Parse fail
                if (bkavInvoices == null || bkavInvoices.Count == 0)
                {
                    Logger.Warn($"[BkavInvoice.Create] Cannot parse Bkav result (empty list) | " +
                                $"ID: {entity.ID} | Object: {bkavResult.Object}");

                    await UpdateStatusAsync(entity.ID, InvoiceStatus.Failed, "Parse error");
                    throw new UserFriendlyException("Không parse được kết quả từ Bkav");
                }

                // Lấy kết quả đầu tiên
                var bkavInvoice = bkavInvoices[0];

                // LOG BUG: Kiểm tra Status tầng 2 (Status = 1 là lỗi hóa đơn con)
                if (bkavInvoice.Status != 0)
                {
                    var childErrMsg = bkavInvoice.MessLog ?? "Unknown";

                    Logger.Warn($"[BkavInvoice.Create] Bkav child FAILED | " +
                                $"ID: {entity.ID} | Status: {bkavInvoice.Status} | MessLog: {childErrMsg}");

                    await UpdateStatusAsync(entity.ID, InvoiceStatus.Failed, childErrMsg);
                    throw new UserFriendlyException("Lỗi Bkav: " + childErrMsg);
                }


                // 6. Update thông tin Bkav vào DB — TRUYỀN 3 PARAMS JSON
                var successEntity = BkavInvoicePersistenceHelper.BuildEntity(input, bkavInvoice, InvoiceStatus.Created);

                successEntity.ID = entity.ID;

                var updParams = new
                {
                    p_INVOICE_DATA = JsonSerializer.Serialize(successEntity),
                    p_ITEMS_DATA = (string)null,
                    p_MAKER_ID = GetCurrentUserName()
                };

                    var updResult = (await storeProcedureProvider.GetMultiResultValueFromStore(
                BkavStoreProcedureConsts.BKAV_INVOICE_UPD, updParams)).FirstOrDefault();
                    if (updResult == null || updResult.Result != "1")
                    {
                        Logger.Error($"[BkavInvoice.Create] SP Update Success FAILED | ID: {entity.ID} | Error: {updResult?.ErrorDesc}");
                        // Hóa đơn đã tạo trên Bkav, nhưng DB chưa cập nhật. Cần Job đối soát xử lý.
                        throw new UserFriendlyException("Hóa đơn đã được tạo nhưng chưa thể cập nhật vào hệ thống. Vui lòng liên hệ Admin.");
                    }
                }
            catch (UserFriendlyException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error($"[BkavInvoice.Create] Exception | ID: {entity.ID}", ex);
                await UpdateStatusAsync(entity.ID, InvoiceStatus.Failed, ex.Message);
                throw new UserFriendlyException("Không thể kết nối Bkav. Vui lòng thử lại.");
            }

            return await GetAsync(entity.ID);
        }

        [AbpAuthorize]
        public async Task<BatchCreateInvoiceResponse> BatchCreateInvoiceAsync(BatchCreateInvoiceRequest input)
        {
            // 1. Validate cơ bản
            if (input?.RecordIds == null || !input.RecordIds.Any())
                throw new UserFriendlyException("Vui lòng chọn ít nhất một hồ sơ.");
            if (input.RecordIds.Count > 500)
                throw new UserFriendlyException("Chỉ hỗ trợ tối đa 500 hồ sơ mỗi lần.");

            var invoiceInputs = new List<BkavCreateInvoiceInput>();
            var notFoundIds = new List<string>();
            var alreadyHasInvoiceIds = new List<string>();

            foreach (var recordId in input.RecordIds)
            {
                var detail = await _emrService.MED_RECORD_DRAFT_GetById(recordId);

                if (detail == null)
                {
                    notFoundIds.Add(recordId);
                    continue;
                }

                var customer = detail.Customer;
                var exam = detail.Examination;
                var recordDetails = detail.RecordDetails ?? new List<MED_RECORD_DETAIL_ENTITY>();

                // 2. Check xem hồ sơ đã có hóa đơn chưa
                var invoiceStatus = exam?.BKAV_INVOICE_STATUS ?? 0;
                if (invoiceStatus > 0)
                {
                    alreadyHasInvoiceIds.Add(recordId);
                    continue;
                }

                // 3. Map dữ liệu người mua dựa theo Tuỳ chọn (Options)
                var invoiceInput = new BkavCreateInvoiceInput
                {
                    InvoiceDate = input.Options.InvoiceDate ?? DateTime.Now,
                    BillCode = recordId,
                    PayMethodID = input.Options.PayMethodID,
                    ReceiveTypeID = input.Options.ReceiveTypeID,
                    CurrencyID = "VND",
                    ExchangeRate = 1,
                    Note = input.Options.Note ?? $"Hoá đơn dịch vụ nha khoa theo hồ sơ #{recordId}",

                    // Idempotency key sinh 1 lần
                    PartnerInvoiceStringID = Guid.NewGuid().ToString("N"),
                };

                // 3.1. Xử lý thông tin Người mua (Buyer) & Người nhận (Receiver)
                if (input.Options.InvoiceType == "company")
                {
                    // Nếu xuất cho Công ty -> Áp dụng thông tin Cty nhập từ Modal
                    invoiceInput.BuyerName = customer?.CUS_NAME ?? exam?.PATIENT_NAME ?? "Khách vãng lai";
                    invoiceInput.BuyerUnitName = input.Options.CompanyUnitName;
                    invoiceInput.BuyerTaxCode = input.Options.CompanyTaxCode;
                    invoiceInput.BuyerAddress = input.Options.CompanyAddress;

                    // Người nhận (nếu không gửi email/sms riêng thì lấy theo người mua)
                    invoiceInput.ReceiverName = invoiceInput.BuyerName;
                    invoiceInput.ReceiverAddress = invoiceInput.BuyerAddress;
                }
                else if (input.Options.InvoiceType == "consumer")
                {
                    // Nếu xuất cho Cá nhân (Bệnh nhân) -> Lấy tự động từ hồ sơ
                    invoiceInput.BuyerName = customer?.CUS_NAME ?? exam?.PATIENT_NAME ?? "Khách vãng lai";
                    invoiceInput.BuyerUnitName = null; // Cá nhân không có tên đơn vị
                    invoiceInput.BuyerTaxCode = exam?.CUS_TAX_CODE;
                    invoiceInput.BuyerAddress = customer?.CUS_ADDRESS_FULL ?? customer?.CUS_ADDRESS;

                    invoiceInput.ReceiverName = invoiceInput.BuyerName;
                    invoiceInput.ReceiverAddress = invoiceInput.BuyerAddress;
                }
                else // "personal"
                {
                    // Trường hợp 3: Xuất cho Cá nhân (Bệnh nhân)
                    invoiceInput.BuyerName = customer?.CUS_NAME ?? exam?.PATIENT_NAME ?? "Bán cho người tiêu dùng";
                    invoiceInput.BuyerUnitName = null; // Cá nhân không có tên đơn vị
                    invoiceInput.BuyerTaxCode = exam?.CUS_TAX_CODE; // MST cá nhân hoặc CCCD (nếu có)
                    invoiceInput.BuyerAddress = customer?.CUS_ADDRESS_FULL ?? customer?.CUS_ADDRESS;

                    invoiceInput.ReceiverName = invoiceInput.BuyerName;
                    invoiceInput.ReceiverAddress = invoiceInput.BuyerAddress;
                }

                // 3.2. Kênh nhận Email / SMS
                if (input.Options.IsSendEmail)
                {
                    // Nếu user nhập Email cụ thể thì dùng, không thì lấy từ DB
                    invoiceInput.ReceiverEmail = customer?.CUS_EMAIL;
                }

                if (input.Options.IsSendSms)
                {
                    invoiceInput.ReceiverMobile = customer?.CUS_PHONE;
                }

                // 4. Map Items (Dịch vụ)
                if (recordDetails.Any())
                {
                    invoiceInput.Items = recordDetails.Select(d => new BkavInvoiceItemDto
                    {
                        ItemName = d.SRV_NAME ?? "Dịch vụ nha khoa",
                        UnitName = d.SRV_UNIT ?? "Lần",
                        Qty = d.QUANTITY,
                        Price = d.UNIT_PRICE,
                        Amount = d.LINE_TOTAL > 0 ? d.LINE_TOTAL : (d.QUANTITY * d.UNIT_PRICE),
                        TaxRateID = 1,
                        TaxRate = d.VAT_RATE,
                        TaxAmount = d.VAT_AMOUNT,
                        IsDiscount = false,
                        IsIncrease = false,
                        ItemTypeID = 0,
                        DentalServiceId = Guid.TryParse(d.SRV_ID, out var parsedGuid) ? parsedGuid : (Guid?)null,
                    }).ToList();
                }
                else
                {
                    // Fallback nếu không có chi tiết
                    var totalAmount = exam?.TOTAL_AMOUNT ?? 0;
                    invoiceInput.Items = new List<BkavInvoiceItemDto>
            {
                new BkavInvoiceItemDto
                {
                    ItemName = "Khám và điều trị nha khoa",
                    UnitName = "Gói",
                    Qty = 1,
                    Price = totalAmount,
                    Amount = totalAmount,
                    TaxRateID = 1,
                    TaxRate = 0,
                    TaxAmount = 0,
                    IsDiscount = false,
                    IsIncrease = false,
                    ItemTypeID = 0
                }
            };
                }

                invoiceInputs.Add(invoiceInput);
            }

            // 5. Kiểm tra lỗi
            if (notFoundIds.Any())
                throw new UserFriendlyException($"Không tìm thấy hồ sơ: {string.Join(", ", notFoundIds)}");

            if (alreadyHasInvoiceIds.Any())
                throw new UserFriendlyException($"Các hồ sơ sau đã có HĐĐT: {string.Join(", ", alreadyHasInvoiceIds)}");

            if (!invoiceInputs.Any())
                throw new UserFriendlyException("Không có hồ sơ hợp lệ nào để tạo hoá đơn.");

            // 6. Tạo BatchJob trong DB
            var batchId = Guid.NewGuid();
            await _batchJobRepository.InsertAsync(new BatchJob
            {
                Id = batchId,
                Status = BatchJobStatus.Queued,
                TotalCount = invoiceInputs.Count,
                CreatorUserId = AbpSession.UserId,
                StartedAt = null
            });
            await CurrentUnitOfWork.SaveChangesAsync();

            // 7. Enqueue Background Job
            //await _backgroundJobManager.EnqueueAsync<BatchCreateInvoiceJob, BatchCreateInvoiceArgs>(new BatchCreateInvoiceArgs
            //{
            //    BatchId = batchId,
            //    Invoices = invoiceInputs, // Lưu ý: Data này đã được map đầy đủ từng bệnh nhân
            //    ChunkSize = 50,
            //    CreatorUserId = AbpSession.UserId,
            //    TenantId = AbpSession.TenantId,
            //    CreatorUserName = GetCurrentUserName() ?? "system"
            //});

            var args = new BatchCreateInvoiceArgs
            {
                BatchId = batchId,
                Invoices = invoiceInputs,
                ChunkSize = 50,
                CreatorUserId = AbpSession.UserId,
                TenantId = AbpSession.TenantId,
                CreatorUserName = GetCurrentUserName() ?? "system"
            };

            Hangfire.BackgroundJob.Enqueue<BatchCreateInvoiceJob>(
                "batch",
                j => j.ExecuteAsync(args)
            );

            return new BatchCreateInvoiceResponse
            {
                BatchId = batchId,
                TotalRecords = invoiceInputs.Count
            };
        }

        public async Task<BatchJobStatusDto> GetBatchStatus(Guid batchId)
        {
            var batch = await _batchJobRepository.GetAsync(batchId);

            // Tự động đánh Failed nếu kẹt quá 20 phút
            if (batch.Status == BatchJobStatus.Processing
                && batch.StartedAt.HasValue
                && batch.StartedAt.Value < DateTime.Now.AddMinutes(-20))
            {
                batch.Status = BatchJobStatus.Failed;
                batch.ErrorMessage = "Job treo quá 20 phút, đã đánh dấu thất bại tự động.";
                batch.CompletedAt = DateTime.Now;
                await _batchJobRepository.UpdateAsync(batch);
            }

            return new BatchJobStatusDto
            {
                BatchId = batch.Id,
                Status = batch.Status.ToString(), // "Completed", "Failed", "Processing"
                TotalCount = batch.TotalCount,
                SuccessCount = batch.SuccessCount,
                FailedCount = batch.FailedCount,
                ErrorMessage = batch.ErrorMessage
            };
        }

        [AbpAuthorize]
        public async Task<BkavInvoiceDto> UpdateAsync(Guid id, BkavUpdateInvoiceInput input)
        {
            var current = await GetAsync(id);

            if (current.Status != InvoiceStatus.Draft &&
                current.Status != InvoiceStatus.Created)
            {
                throw new UserFriendlyException("Chỉ có thể cập nhật hóa đơn chưa phát hành");
            }

            // 1. DÙNG HELPER: Lấy lại Input chuẩn từ DB (để không bị mất các field không cho sửa như BILL_CODE, PATIENT_ID...)
            var bKavCreateInput = new BkavCreateInvoiceInput
            {
                InvoiceDate = input.InvoiceDate,
                Note = input.Note,
                BillCode = current.BillCode, // Quan trọng: Giữ nguyên mã hồ sơ để SP update MED_RECORD_DRAFTS
                CurrencyID = current.CurrencyID ?? "VND",
                ExchangeRate = current.ExchangeRate,
                BuyerName = input.BuyerName,
                BuyerTaxCode = input.BuyerTaxCode,
                BuyerUnitName = input.BuyerUnitName,
                BuyerAddress = input.BuyerAddress,
                BuyerBankAccount = input.BuyerBankAccount,
                PayMethodID = input.PayMethodID,
                ReceiveTypeID = input.ReceiveTypeID,
                ReceiverEmail = input.ReceiverEmail,
                ReceiverMobile = input.ReceiverMobile,
                ReceiverAddress = input.ReceiverAddress,
                ReceiverName = input.ReceiverName,
                PatientId = current.PatientId,
                AppointmentId = current.AppointmentId,
                PartnerInvoiceStringID = current.PartnerInvoiceStringID,
                Items = input.Items
            };

            // 2. Map sang Entity bằng Helper (Tự động tính SUB_TOTAL, TAX_AMOUNT...)
            var entity = BkavInvoicePersistenceHelper.BuildEntity(
                bKavCreateInput,
                bkavResult: null,
                status: (InvoiceStatus)current.Status
            );

            // Gán lại ID để SP Update đúng bản ghi
            entity.ID = id;

            // 3. Gọi SP Update — TRUYỀN 3 PARAMS JSON ĐÚNG CHUẨN SP
            var updParams = new
            {
                p_INVOICE_DATA = JsonSerializer.Serialize(entity),
                p_ITEMS_DATA = BkavInvoicePersistenceHelper.SerializeItemsToJson(input.Items), // Phải truyền items
                p_MAKER_ID = GetCurrentUserName()
            };

            var updateResult = (await storeProcedureProvider
                .GetMultiResultValueFromStore(BkavStoreProcedureConsts.BKAV_INVOICE_UPD, updParams))
                .FirstOrDefault();

            if (updateResult == null || updateResult.Result != "1")
            {
                Logger.Warn($"[BkavInvoice.Update] SP Update FAILED | ID: {id} | Error: {updateResult?.ErrorDesc}");
                throw new UserFriendlyException("Lỗi cập nhật hóa đơn: " + (updateResult?.ErrorDesc ?? "Unknown"));
            }

            // 4. Gọi Bkav cập nhật (CmdType 200) nếu hóa đơn đã được tạo trên Bkav
            if (!string.IsNullOrEmpty(current.BkavInvoiceGUID))
            {
                try
                {
                    var invoiceData = MapToInvoiceDataWs(entity, input.Items);
                    var result = await _bkavService.ExecCommandAsync(200, invoiceData);

                    if (result.Status != 0)
                    {
                        var errMsg = result.Object?.ToString() ?? "Unknown";
                        Logger.Warn($"[BkavInvoice.Update] Bkav FAILED | ID: {id} | Error: {errMsg}");

                        // Cập nhật trạng thái lỗi vào DB
                        await UpdateStatusAsync(entity.ID, InvoiceStatus.Failed, errMsg);
                        throw new UserFriendlyException("Lỗi cập nhật Bkav: " + errMsg);
                    }
                }
                catch (UserFriendlyException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Logger.Error($"[BkavInvoice.Update] Exception | ID: {id}", ex);
                    await UpdateStatusAsync(entity.ID, InvoiceStatus.Failed, ex.Message);
                    throw new UserFriendlyException("Không thể kết nối Bkav. Vui lòng thử lại.");
                }
            }

            return await GetAsync(id);
        }

        //[AbpAuthorize(AppPermissions.Pages_BkavInvoice_Delete)]
        public async Task DeleteAsync(Guid id)
        {
            var invoice = await GetAsync(id);

            if (invoice.Status != InvoiceStatus.Draft &&
                invoice.Status != InvoiceStatus.Created)
            {
                throw new UserFriendlyException("Chỉ có thể xóa hóa đơn chưa phát hành");
            }

            if (!string.IsNullOrEmpty(invoice.BkavInvoiceGUID))
            {

                var result = await _bkavService.ExecCommandAsync(202, new[]
                {
                    new
                    {
                        PartnerInvoiceID = 0,
                        PartnerInvoiceStringID = invoice.PartnerInvoiceStringID
                    }
                });
                if (result.Status != 0)
                    throw new UserFriendlyException("Lỗi xóa Bkav: " + result.Object);
            }

            await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_DEL,
                    new { p_ID = id, p_MAKER_ID = GetCurrentUserName() });
        }

        //=======================================================
        //  NGHIỆP VỤ BKAV
        //=======================================================

        //[AbpAuthorize(AppPermissions.Pages_BkavInvoice_Publish)]
        public async Task<BkavInvoiceDto> PublishAsync(Guid id)
        {
            var invoice = await GetAsync(id);

            if (invoice.Status != InvoiceStatus.Created)
                throw new UserFriendlyException("Chỉ có thể phát hành hóa đơn đã tạo");

            var statusResult = await _bkavService.ExecCommandAsync(801, invoice.BkavInvoiceGUID);
            if (statusResult.Status != 0)
                throw new UserFriendlyException("Lỗi kiểm tra trạng thái: " + statusResult.Object);

            var bkavStatus = _bkavService.DeserializeBkavResult<int>(statusResult.Object);

            if (bkavStatus == 2)
            {
                await UpdateStatusAsync(id, InvoiceStatus.Published, null, bkavStatus);
                return await GetAsync(id);
            }

            throw new UserFriendlyException(
                "Bkav chưa hỗ trợ phát hành qua API. Vui lòng phát hành trên trang van.ehoadon.vn");
        }


        //[AbpAuthorize(AppPermissions.Pages_BkavInvoice_Cancel)]
        public async Task<BkavInvoiceDto> CancelAsync(Guid id, BkavCancelInvoiceInput input)
        {
            var invoice = await GetAsync(id);

            if (invoice.Status != InvoiceStatus.Published)
                throw new UserFriendlyException("Chỉ có thể hủy hóa đơn đã phát hành");

            var result = await _bkavService.CancelInvoiceAsync(invoice.PartnerInvoiceStringID);
            if (result.Status != 0)
                throw new UserFriendlyException("Lỗi hủy Bkav: " + result.Object);

            var entity = new BKAV_INVOICE_ENTITY
            {
                ID = id,
                STATUS = (int)InvoiceStatus.Cancelled,
                CANCEL_REASON = input.Reason,
                CANCELLED_AT = DateTime.Now
            };


            await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_UPD,
                    new
                    {
                        p_INVOICE_DATA = JsonSerializer.Serialize(entity),
                        p_ITEMS_DATA = (string)null,
                        p_MAKER_ID = GetCurrentUserName()
                    });

            return await GetAsync(id);
        }

        //=======================================================
        //  ĐỒNG BỘ VỚI BKAV
        //=======================================================

        public async Task<BkavInvoiceDto> SyncStatusAsync(Guid id)
        {
            var invoice = await GetAsync(id);

            if (string.IsNullOrEmpty(invoice.BkavInvoiceGUID))
                throw new UserFriendlyException("Hóa đơn chưa được tạo trên Bkav");

            var result = await _bkavService.GetInvoiceStatusAsync(invoice.BkavInvoiceGUID);
            if (result.Status != 0)
                throw new UserFriendlyException("Lỗi lấy trạng thái: " + result.Object);

            var bkavStatus = _bkavService.DeserializeBkavResult<int>(result.Object);
            var newStatus = MapBkavStatusToInvoiceStatus(bkavStatus);

            await UpdateStatusAsync(id, newStatus, null, bkavStatus);

            return await GetAsync(id);
        }

        /// <summary>
        /// Đồng bộ trạng thái + Mã CQT từ Bkav (CmdType 850).
        /// </summary>
        public async Task<BkavInvoiceDto> SyncStatusWithCqtAsync(Guid id)
        {
            // 1. Lấy HĐ
            var invoice = await GetAsync(id);

            if (string.IsNullOrEmpty(invoice.BkavInvoiceGUID))
                throw new UserFriendlyException("Hóa đơn chưa được tạo trên Bkav");

            // 2. Gọi Bkav CmdType 850
            Logger.Info($"[BkavInvoice.SyncCqt] Bắt đầu | ID: {id}");

            var result = await _bkavService.GetInvoiceStatusWithCqtAsync(invoice.BkavInvoiceGUID);

            if (result.Status != 0)
            {
                Logger.Warn($"[BkavInvoice.SyncCqt] Bkav FAILED | " +
                            $"ID: {id} | Error: {result.Object}");
                throw new UserFriendlyException("Lỗi lấy trạng thái: " + result.Object);
            }

            // SỬA: Deserialize thành OBJECT (không phải List)
            var cqtResult = _bkavService
                .DeserializeBkavResult<BkavInvoiceCqtResult>(result.Object);

            if (cqtResult == null)
            {
                Logger.Warn($"[BkavInvoice.SyncCqt] Empty result | ID: {id}");
                throw new UserFriendlyException("Không lấy được trạng thái từ Bkav");
            }

            Logger.Info($"[BkavInvoice.SyncCqt] Bkav response | " +
                        $"ID: {id} | " +
                        $"BkavStatus: {cqtResult.BkavStatus} | " +
                        $"TaxStatus: {cqtResult.TaxStatus} | " +
                        $"CQT Code: {cqtResult.TaxAuthorityCode} | " +
                        $"Error: {cqtResult.ErrorContent}");

            // 3. Update DB
            var entity = new BKAV_INVOICE_ENTITY
            {
                ID = id,
                BKAV_STATUS = cqtResult.BkavStatus,
                TAX_STATUS = cqtResult.TaxStatus,
                TAX_AUTHORITY_CODE = cqtResult.TaxAuthorityCode,
                ERROR_MESSAGE = cqtResult.ErrorContent,
                STATUS = (int)MapBkavStatusToInvoiceStatus(cqtResult.BkavStatus)
            };

            await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_UPD,
                    new
                    {
                        p_INVOICE_DATA = JsonSerializer.Serialize(entity),
                        p_ITEMS_DATA = (string)null,
                        p_MAKER_ID = GetCurrentUserName()
                    });

            return await GetAsync(id);
        }

        public async Task<bool> SyncPendingInvoicesAsync(List<string> recordIds)
        {
            if (recordIds == null || !recordIds.Any())
                throw new UserFriendlyException("Vui lòng chọn ít nhất một hồ sơ.");

            // Đẩy vào Background Job
            await _backgroundJobManager.EnqueueAsync<SyncPendingInvoicesJob, SyncPendingInvoicesArgs>(
                new SyncPendingInvoicesArgs
                {
                    //RecordIds = recordIds,
                    CreatorUserId = AbpSession.UserId,
                    TenantId = AbpSession.TenantId
                }
            );

            return true;
        }

        public async Task<List<BkavInvoiceHistoryDto>> GetHistoryAsync(Guid id)
        {
            var invoice = await GetAsync(id);

            if (string.IsNullOrEmpty(invoice.BkavInvoiceGUID))
                return new List<BkavInvoiceHistoryDto>();

            var result = await _bkavService.ExecCommandAsync(802, invoice.BkavInvoiceGUID);
            if (result.Status != 0)
                throw new UserFriendlyException("Lỗi lấy lịch sử: " + result.Object);

            var history = _bkavService.DeserializeBkavResult<List<BkavHistoryItem>>(result.Object);
            return history != null
                ? ObjectMapper.Map<List<BkavInvoiceHistoryDto>>(history)
                : new List<BkavInvoiceHistoryDto>();
        }

        //=======================================================
        //  FILE HÓA ĐƠN
        //=======================================================

        public async Task<BkavInvoiceFileDto> GetPdfAsync(Guid id)
        {
            var invoice = await GetAsync(id);

            // Check trước khi gọi BKAV
            if (string.IsNullOrEmpty(invoice.PartnerInvoiceStringID))
                throw new UserFriendlyException("Hóa đơn chưa được tạo trên Bkav");

            var result = await _bkavService.ExecCommandAsync(808, invoice.PartnerInvoiceStringID);

            if (result.Status != 0)
            {
                Logger.Warn($"[BkavInvoice.GetPdf] Bkav FAILED | ID: {id} | Status: {result.Status} | Error: {result.Object}");
                throw new UserFriendlyException("Lỗi lấy PDF: " + result.Object);
            }

            var fileInfo = _bkavService.DeserializeBkavResult<BkavFileInfo>(result.Object);

            var pdf = fileInfo?.PDF;
            if (string.IsNullOrEmpty(pdf))
            {
                Logger.Warn($"[BkavInvoice.GetPdf] No PDF in response | ID: {id} | Object: {result.Object}");
                throw new UserFriendlyException("Bkav không trả về file PDF");
            }

            return new BkavInvoiceFileDto
            {
                Content = pdf,
                Format = "pdf",
                FileName = string.Format("VAT_INVOICE_{0}_{1}.pdf",
                    invoice.BkavInvoiceSerial, invoice.BkavInvoiceNo)
            };
        }

        public async Task<BkavInvoiceFileDto> GetXmlAsync(Guid id)
        {
            var invoice = await GetAsync(id);

            if (string.IsNullOrEmpty(invoice.PartnerInvoiceStringID))
                throw new UserFriendlyException("Hóa đơn chưa được tạo trên Bkav");

            // CmdType 808: CommandObject là CHUỖI PartnerInvoiceStringID (mục 3.7.1)
            var result = await _bkavService.ExecCommandAsync(809, invoice.PartnerInvoiceStringID);

            if (result.Status != 0)
            {
                Logger.Warn($"[BkavInvoice.GetXml] Bkav FAILED | ID: {id} | Status: {result.Status} | Error: {result.Object}");
                throw new UserFriendlyException("Lỗi lấy XML: " + result.Object);
            }

            // Object là CHUỖI chứa JSON mảng -> parse thành List
            var fileInfo = _bkavService.DeserializeBkavResult<BkavFileInfo>(result.Object);

            if (fileInfo == null)
            {
                Logger.Warn($"[BkavInvoice.GetXml] Empty Object | ID: {id} | Object: {result.Object}");
                throw new UserFriendlyException("Bkav không trả về dữ liệu file.");
            }

            // 808 trả PDF base64; XML có thể null
            if (!string.IsNullOrEmpty(fileInfo.PDF))
            {
                // Trả file PDF (base64)
                return new BkavInvoiceFileDto
                {
                    Content = fileInfo.PDF,
                    Format = "pdf",
                    FileName = string.Format("Invoice_{0}_{1}.pdf",
                        invoice.BkavInvoiceSerial, invoice.BkavInvoiceNo)
                };
            }

            if (!string.IsNullOrEmpty(fileInfo.XML))
            {
                return new BkavInvoiceFileDto
                {
                    Content = fileInfo.XML,
                    Format = "xml",
                    FileName = string.Format("Invoice_{0}_{1}.xml",
                        invoice.BkavInvoiceSerial, invoice.BkavInvoiceNo)
                };
            }

            Logger.Warn($"[BkavInvoice.GetXml] No PDF/XML in response | ID: {id} | Object: {result.Object}");
            throw new UserFriendlyException("Bkav không trả về file PDF/XML.");
        }

        public async Task<string> GetViewerLinkAsync(Guid id)
        {
            var invoice = await GetAsync(id);

            if (string.IsNullOrEmpty(invoice.PartnerInvoiceStringID))
                throw new UserFriendlyException("Hóa đơn chưa được tạo trên Bkav");

            // SỬA: Bọc CommandObject vào trong mảng [] theo đúng tài liệu BKAV (CmdType 804)
            var result = await _bkavService.ExecCommandAsync(804, new[]
            {
                new
                {
                    PartnerInvoiceID = 0,
                    PartnerInvoiceStringID = invoice.PartnerInvoiceStringID
                }
            });

            if (result.Status != 0)
            {
                Logger.Warn($"[BkavInvoice.GetViewerLink] Bkav FAILED | ID: {id} | Status: {result.Status} | Error: {result.Object}");
                throw new UserFriendlyException("Lỗi lấy link: " + result.Object);
            }

            var bkavInvoices = _bkavService
                .DeserializeBkavResult<List<BkavInvoiceResult>>(result.Object);

            if (bkavInvoices == null || bkavInvoices.Count == 0)
            {
                throw new UserFriendlyException("Không parse được kết quả link từ Bkav");
            }

            var bkavInvoice = bkavInvoices[0];

            if (bkavInvoice.Status != 0)
            {
                var childErrMsg = bkavInvoice.MessLog ?? "Unknown";
                throw new UserFriendlyException("Lỗi BKAV: " + childErrMsg);
            }

            return bkavInvoice.MessLog;
        }

        //=======================================================
        //  TIỆN ÍCH
        //=======================================================

        public async Task<bool> CanCancelAsync(Guid id)
        {
            var invoice = await GetAsync(id);
            return invoice.Status == InvoiceStatus.Published;
        }

        public async Task<bool> CanUpdateAsync(Guid id)
        {
            var invoice = await GetAsync(id);
            return invoice.Status == InvoiceStatus.Draft ||
                   invoice.Status == InvoiceStatus.Created;
        }

        public async Task ResendEmailAsync(Guid id, string email)
        {
            var entity = new BKAV_INVOICE_ENTITY
            {
                ID = id,
                RECEIVER_EMAIL = email
            };

            await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_UPD, entity);
        }

        //=======================================================
        //  PRIVATE HELPERS
        //=======================================================

        private async Task UpdateStatusAsync(Guid id, InvoiceStatus status,
            string errorMessage, int? bkavStatus = null)
        {
            await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(
                    BkavStoreProcedureConsts.BKAV_INVOICE_UPDATE_STATUS,
                    new
                    {
                        p_ID = id,
                        p_STATUS = (int)status,
                        p_BKAV_STATUS = bkavStatus,
                        p_ERROR_MSG = errorMessage,
                        p_MAKER_ID = GetCurrentUserName()
                    });
        }

        /// <summary>
        /// Serialize danh sách items sang JSON — khớp với SP OPENJSON.
        /// Key JSON dùng UPPER_SNAKE_CASE để SP JSON_VALUE parse trực tiếp.
        /// </summary>
        private static string SerializeItemsToJson(List<BkavInvoiceItemDto> items)
        {
            if (items == null || !items.Any())
                return "[]";

            var jsonItems = items.Select(i => new
            {
                ITEM_NAME = i.ItemName,
                UNIT_NAME = i.UnitName,
                QTY = i.Qty,
                PRICE = i.Price,
                AMOUNT = i.Amount,
                TAX_RATE_ID = i.TaxRateID,
                TAX_RATE = i.TaxRate,
                TAX_AMOUNT = i.TaxAmount,
                IS_DISCOUNT = i.IsDiscount,
                IS_INCREASE = i.IsIncrease,
                ITEM_TYPE_ID = i.ItemTypeID,
                DENTAL_SERVICE_ID = i.DentalServiceId
            }).ToList();

            return JsonSerializer.Serialize(jsonItems, new JsonSerializerOptions
            {
                WriteIndented = false,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });
        }

        private static InvoiceDataWs MapToInvoiceDataWs(BKAV_INVOICE_ENTITY entity,
            List<BkavInvoiceItemDto> items)
        {
            return new InvoiceDataWs
            {
                Invoice = new BkavInvoice
                {
                    InvoiceTypeID = entity.INVOICE_TYPE_ID,
                    InvoiceDate = entity.INVOICE_DATE,
                    BuyerName = entity.BUYER_NAME,
                    BuyerTaxCode = entity.BUYER_TAX_CODE,
                    BuyerUnitName = entity.BUYER_UNIT_NAME,
                    BuyerAddress = entity.BUYER_ADDRESS,
                    BuyerBankAccount = entity.BUYER_BANK_ACCOUNT,
                    PayMethodID = entity.PAY_METHOD_ID,
                    ReceiveTypeID = entity.RECEIVE_TYPE_ID,
                    ReceiverEmail = entity.RECEIVER_EMAIL,
                    ReceiverMobile = entity.RECEIVER_MOBILE,
                    ReceiverAddress = entity.RECEIVER_ADDRESS,
                    ReceiverName = entity.RECEIVER_NAME,
                    Note = entity.NOTE,
                    BillCode = entity.BILL_CODE,
                    CurrencyID = entity.CURRENCY_ID,
                    ExchangeRate = entity.EXCHANGE_RATE
                },
                ListInvoiceDetailsWS = items.Select(i => new InvoiceDetailWs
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
                PartnerInvoiceStringID = entity.PARTNER_INVOICE_STRING_ID
            };
        }

        private InvoiceStatus MapBkavStatusToInvoiceStatus(int? bkavStatus)
        {
            if (!bkavStatus.HasValue)
                return InvoiceStatus.Failed;

            return bkavStatus.Value switch
            {
                // Bkav ID 1: Mới tạo (Chưa gửi thuế) -> Draft
                1 => InvoiceStatus.Created,

                // Bkav ID 2: Đã phát hành -> Published
                2 => InvoiceStatus.Published,

                // Bkav ID 3: Đã hủy -> Cancelled
                3 => InvoiceStatus.Cancelled,

                // Các trạng thái liên quan đến thay thế / điều chỉnh (5, 6, 7, 8, 9, 10, 14, 15)
                // Theo logic nghiệp vụ thông thường, khi hóa đơn đang chờ hoặc đã điều chỉnh, nó vẫn được coi là "đã phát hành" trên hệ thống thuế.
                // Bạn có thể gán chúng vào Published hoặc Created tùy thuộc vào quy trình của bạn.
                5 or 6 or 7 or 8 or 9 or 10 or 14 or 15 => InvoiceStatus.Published,

                // Bkav ID 11: Trống (Đã cấp số, chờ ký) -> Created (Bkav đã tạo HĐ)
                11 => InvoiceStatus.Created,

                // Bkav ID 12: Không sử dụng -> Failed
                12 => InvoiceStatus.Failed,

                // Bkav ID 13: Chờ hủy -> Cancelled (Đang chờ hủy thường được coi là đã hủy hoặc xử lý riêng)
                13 => InvoiceStatus.Cancelled,

                // Mặc định nếu không khớp
                _ => InvoiceStatus.Failed
            };
        }
    }
}