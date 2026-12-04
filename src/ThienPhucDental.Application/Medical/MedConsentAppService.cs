using Abp.Authorization;
using Abp.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.Medical.Dto;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using System.Data;
using Abp.BackgroundJobs;
using Abp.Dependency;
using ThienPhucDental.Jobs;
using System.IO;
using ThienPhucDental.Common.Dto;
using ThienPhucDental.Common;
using System.Text.RegularExpressions;
using Dapper;
using ThienPhucDental.MultiTenancy;
using Abp.Runtime.Caching;
using Abp.Timing;
using OpenCvSharp;
using Stripe;

namespace ThienPhucDental.Medical
{
    [AbpAuthorize]
    public class MedConsentAppService : ThienPhucDentalAppServiceBase, IMedConsentAppService
    {
        private readonly IMinioStorageService _minioStorageService;
        private readonly IKmsService _kms;
        private readonly ICacheManager _cacheManager;
        private const string QrSignCacheName = "MedConsentQrSignCache";

        // Inject MinioStorageService vào Constructor
        public MedConsentAppService(IMinioStorageService minioStorageService, IKmsService kms, ICacheManager cacheManager)
        {
            _minioStorageService = minioStorageService;
            _kms = kms;
            _cacheManager = cacheManager;
        }

        public async Task<List<ProcedureRiskDto>> GetConsentRisksAsync(GetConsentDataInput input)
        {
            var result = (await storeProcedureProvider.GetDataFromStoredProcedure<ProcedureRiskDto>(CommonStoreProcedureConsts.MED_PROCEDURE_RISKS_GET_CONSENT_DATA, new
            {
                P_TENANT_ID = AbpSession.TenantId,
                P_EXM_ID = input.ExmId,
                P_CUS_ID = input.CusId
            })).ToList();

            return result;
        }

        /// <summary>
        /// Băm SHA-256 toàn vẹn nội dung và nét ký, sau đó gọi MED_SIGNED_DOCUMENTS_Ins
        /// </summary>
        [AbpAuthorize]
        public async Task<List<SignedDocumentBatchResultDto>> SaveSignedDocumentBatchAsync(SaveSignedDocumentBatchInput input)
        {
            if (input.Items == null || !input.Items.Any())
            {
                throw new UserFriendlyException("Không có danh mục thủ thuật nào được chỉ định để ký.");
            }

            // ===== 1. Build DataTable khớp TYPE dbo.SignedDocumentInputType =====
            // Thứ tự cột PHẢI khớp định nghĩa TYPE trong SQL.
            var table = new DataTable();
            table.Columns.Add("TreatmentDetailId", typeof(Guid));
            table.Columns.Add("DocumentContent", typeof(string));
            table.Columns.Add("ProcedureName", typeof(string));
            table.Columns.Add("RelevantTeeth", typeof(string));
            table.Columns.Add("Sha256Hash", typeof(string));
            table.Columns.Add("DocTitle", typeof(string));
            table.Columns.Add("DocType", typeof(string));
            input.SignerIp = GetClientIpAddress();

            foreach (var item in input.Items)
            {
                string rawDataToHash = BuildCanonicalForSave(item, input);
                var hmacBytes = await _kms.HmacSha256Async(Encoding.Unicode.GetBytes(rawDataToHash), "consent-content");
                string contentHmac = Convert.ToHexString(hmacBytes);


                string docTitle = $"Phiếu cam kết: {item.ProcedureName}"
                    + (string.IsNullOrWhiteSpace(item.RelevantTeeth)
                        ? ""
                        : $" (Răng {item.RelevantTeeth})");

                table.Rows.Add(
                    item.TreatmentDetailId,
                    item.DocumentContent,
                    item.ProcedureName,
                    item.RelevantTeeth?.Trim(),
                    contentHmac,
                    docTitle,
                    "CONSENT_SURGERY");
            }

            // Mã hóa chữ ký
            object encSignature = DBNull.Value;
            object sigIv = DBNull.Value;
            object sigTag = DBNull.Value;
            object sigWdek = DBNull.Value;
            string minioSignaturePath = null;

            if (!string.IsNullOrWhiteSpace(input.PatientSignatureData))
            {
                var base64Data = input.PatientSignatureData.Trim();
                int commaIndex = base64Data.IndexOf(',');
                if (commaIndex >= 0)
                {
                    base64Data = base64Data.Substring(commaIndex + 1);
                }

                byte[] plainSig;
                try
                {
                    plainSig = Convert.FromBase64String(base64Data);
                }
                catch (FormatException)
                {
                    throw new UserFriendlyException("Dữ liệu hình ảnh chữ ký không đúng định dạng Base64.");
                }

                if (plainSig.Length > 200 * 1024)
                    throw new UserFriendlyException("Chữ ký quá lớn (tối đa 200KB)");

                var enc = await _kms.EncryptAsync(plainSig, "patient-signature");
                encSignature = enc.Ciphertext;
                sigIv = enc.Iv;
                sigTag = enc.Tag;
                sigWdek = enc.WrappedDek;


                string objectName = $"signatures/{DateTime.Now:yyyy/MM}/{input.PatientId}/{Guid.NewGuid()}.enc";
                using (var ms = new MemoryStream((byte[])encSignature))
                {
                    minioSignaturePath = await _minioStorageService.UploadFileAsync(
                        ms,
                        objectName,
                        "application/octet-stream",
                        AbpSession.TenantId
                    );
                }

                CryptographicOperations.ZeroMemory(plainSig);
            }

            // ===== 2. Đóng gói TVP =====
            var tvpParam = new SqlParameter
            {
                ParameterName = "@p_Items",
                SqlDbType = SqlDbType.Structured,
                TypeName = "dbo.SignedDocumentInputType",
                Value = table
            };

            // ===== 3. Tham số chung (giống bản cũ, bỏ các param per-item) =====
            var parameters = new
            {
                P_TENANT_ID = AbpSession.TenantId,
                P_EXM_ID = input.ExmId?.Trim(),
                P_PATIENT_ID = input.PatientId?.Trim(),
                P_DOCTOR_ID = input.DoctorId?.Trim(),

                // Ép kiểu bằng SqlParameter để Provider nhận diện đúng Varbinary
                P_SIGNATURE_MINIO_PATH = minioSignaturePath,
                P_SIG_IV = new SqlParameter("@p_SIG_IV", SqlDbType.VarBinary, 16) { Value = (object)sigIv ?? DBNull.Value },
                P_SIG_TAG = new SqlParameter("@p_SIG_TAG", SqlDbType.VarBinary, 16) { Value = (object)sigTag ?? DBNull.Value },
                P_SIG_WDEK = new SqlParameter("@p_SIG_WDEK", SqlDbType.VarBinary, 128) { Value = (object)sigWdek ?? DBNull.Value },

                P_SIGNER_NAME = input.SignerName?.Trim(),
                P_SIGNER_RELATIONSHIP = string.IsNullOrWhiteSpace(input.SignerRelationship) ? "SELF" : input.SignerRelationship.Trim(),
                P_SIGNER_CCCD = input.SignerCccd?.Trim(),
                P_SIGNER_PHONE = input.SignerPhone?.Trim(),
                P_SIGNER_IP = GetClientIpAddress(),
                P_IS_DOCTOR_VERIFIED = input.IsDoctorVerified,
                P_MAKER_ID = AbpSession.UserId?.ToString(),
                P_Items = tvpParam
            };

            // ===== 4. Gọi SP batch 1 lần =====
            var spResults = await storeProcedureProvider
                .GetDataFromStoredProcedure<SignedDocumentBatchResultDto>(
                    CommonStoreProcedureConsts.MED_SIGNED_DOCUMENTS_INS,
                    parameters);

            // ===== 5. Kiểm tra lỗi toàn batch =====
            if (spResults == null || !spResults.Any())
            {
                throw new UserFriendlyException("Không nhận được kết quả từ hệ thống khi lưu cam kết.");
            }

            // SP batch đã rollback toàn bộ nếu có lỗi và trả 1 dòng Result='0'.
            // Vì DTO cũ không có Result, ta kiểm tra: nếu số dòng trả về != số item
            // hoặc có dòng DOC_ID rỗng → coi như lỗi.
            if (spResults.Count != input.Items.Count
                || spResults.Any(x => string.IsNullOrWhiteSpace(x.DocId)))
            {
                // Nếu bạn thêm ErrorDesc vào DTO, dùng nó; không thì message chung.
                throw new UserFriendlyException("Lỗi khi lưu cam kết hàng loạt. Vui lòng thử lại.");
            }

            var backgroundJobManager = IocManager.Instance.Resolve<IBackgroundJobManager>();
            foreach (var spResult in spResults)
            {
                // Đẩy Job vào Queue "pdf"
                var jobArgs = new PdfJobArgs
                {
                    DocId = spResult.DocId,
                    UserId = AbpSession.UserId,
                    TenantId = AbpSession.TenantId
                };

                backgroundJobManager.Enqueue<ExportPdfJob, PdfJobArgs>(jobArgs);
            }

            return spResults;
        }

        [AbpAuthorize]
        public async Task<string> SaveSignedDocumentAsync(SaveSignedDocumentBatchInput input)
        {
            if (input.Items == null || input.Items.Count != 1)
            {
                throw new UserFriendlyException("Dữ liệu ký đơn lẻ không hợp lệ (chỉ được phép gửi 1 thủ thuật).");
            }

            // Gọi lại hàm Batch ở trên với 1 item
            var results = await SaveSignedDocumentBatchAsync(input);

            var result = results.FirstOrDefault();
            if (result == null || string.IsNullOrWhiteSpace(result.DocId))
            {
                throw new UserFriendlyException("Lỗi không xác định khi lưu chứng từ.");
            }

            return result.DocId;
        }

        /// <summary>
        /// Tra cứu chi tiết chứng từ cam kết theo DOC_ID
        /// </summary>
        public async Task<MedSignedDocumentDto> GetSignedDocumentByIdAsync(string docId)
        {
            if (string.IsNullOrWhiteSpace(docId))
            {
                throw new UserFriendlyException("Mã chứng từ không hợp lệ.");
            }

            var parameters = new
            {
                p_DOC_ID = docId.Trim(),
                p_MAKER_ID = AbpSession.UserId?.ToString()
            };

            var dataList = await storeProcedureProvider.GetDataFromStoredProcedure<dynamic>(
                CommonStoreProcedureConsts.MED_SIGNED_DOCUMENT_BYID,
                parameters
            );

            var firstRow = dataList?.FirstOrDefault();
            if (firstRow == null)
            {
                throw new UserFriendlyException($"Không tìm thấy tài liệu cam kết mã [{docId}].");
            }

            // Kiểm tra cờ Result nếu SP trả về lỗi
            var rowDict = (System.Collections.Generic.IDictionary<string, object>)firstRow;
            if (rowDict.ContainsKey("Result") && rowDict["Result"]?.ToString() == "0")
            {
                throw new UserFriendlyException(rowDict["ErrorDesc"]?.ToString() ?? "Không tìm thấy dữ liệu.");
            }
            var PatientSignatureData = await GetSignatureImageAsync(docId, "PATIENT");

            var dto = new MedSignedDocumentDto
            {
                Id = Convert.ToString(firstRow.DOC_ID),
                TenantId = firstRow.TENANT_ID != null ? (int?)Convert.ChangeType(firstRow.TENANT_ID, typeof(int)) : null,
                TreatmentDetailId = firstRow.TD_ID != null ? (Guid?)Convert.ChangeType(firstRow.TD_ID, typeof(Guid)) : null,
                TreatmentName = Convert.ToString(firstRow.TREATMENT_NAME),
                ExmId = Convert.ToString(firstRow.EXM_ID),
                PatientId = Convert.ToString(firstRow.PATIENT_ID),
                PatientName = Convert.ToString(firstRow.PATIENT_NAME),
                PatientPhone = Convert.ToString(firstRow.PATIENT_PHONE),
                PatientCccd = Convert.ToString(firstRow.PATIENT_CCCD),
                PatientDob = firstRow.PATIENT_DOB != null ? (DateTime?)firstRow.PATIENT_DOB : null,
                PatientGender = Convert.ToString(firstRow.PATIENT_GENDER), 
                DoctorId = Convert.ToString(firstRow.DOCTOR_ID),
                DoctorName = Convert.ToString(firstRow.DOCTOR_NAME),
                DocType = Convert.ToString(firstRow.DOC_TYPE),
                DocTitle = Convert.ToString(firstRow.DOC_TITLE),
                RelevantTeeth = Convert.ToString(firstRow.RELEVANT_TEETH),
                DocumentContent = Convert.ToString(firstRow.DOCUMENT_CONTENT),
                PatientSignatureData = PatientSignatureData,
                PatientSignedDt = firstRow.PATIENT_SIGNED_DT != null ? (DateTime)firstRow.PATIENT_SIGNED_DT : DateTime.MinValue,
                SignerName = Convert.ToString(firstRow.SIGNER_NAME),
                SignerRelationship = Convert.ToString(firstRow.SIGNER_RELATIONSHIP),
                SignerCccd = Convert.ToString(firstRow.SIGNER_CCCD),
                SignerPhone = Convert.ToString(firstRow.SIGNER_PHONE),
                SignerIp = Convert.ToString(firstRow.SIGNER_IP),
                IsDoctorVerified = firstRow.IS_DOCTOR_VERIFIED != null && Convert.ToBoolean(firstRow.IS_DOCTOR_VERIFIED),
                DoctorSignedDt = firstRow.DOCTOR_SIGNED_DT != null ? (DateTime?)firstRow.DOCTOR_SIGNED_DT : null,
                DoctorSignatureData = Convert.ToString(firstRow.DOCTOR_SIGNATURE_DATA),
                Sha256Hash = Convert.ToString(firstRow.SHA256_HASH),
                StoragePath = Convert.ToString(firstRow.STORAGE_PATH),
                DocStatus = Convert.ToString(firstRow.DOC_STATUS),
                PatientAddress = Convert.ToString(firstRow.PATIENT_ADDRESS),
                Diagnosis = Convert.ToString(firstRow.EXM_DIAGNOSIS),
                CreateDt = firstRow.CREATE_DT != null ? (DateTime)firstRow.CREATE_DT : DateTime.MinValue,
                MakerId = Convert.ToString(firstRow.MAKER_ID)
            };


            if (dto.DocStatus == "ADJUSTED" || dto.DocStatus == "CANCELLED")
            {
                throw new UserFriendlyException($"Chứng từ [{docId}] đã bị hủy hoặc điều chỉnh, không thể xem bản này.");
            }

            var expectedHmacBytes = await _kms.HmacSha256Async(Encoding.Unicode.GetBytes(BuildCanonicalForVerify(dto)), "consent-content");
            var expectedHmac = Convert.ToHexString(expectedHmacBytes);

            if (!string.Equals(expectedHmac, dto.Sha256Hash, StringComparison.OrdinalIgnoreCase))
                throw new UserFriendlyException($"Chứng từ [{docId}] không toàn vẹn. Dữ liệu có thể đã bị chỉnh sửa.");

            return dto;
        }

        public async Task<FileDownloadDto> DownloadConsentPdfAsync(string docId)
        {
            var doc = await GetSignedDocumentByIdAsync(docId);
            var fileBytes = await GetConsentPdfBytesAsync(docId, doc.TenantId);
            

            // Đặt tên file đẹp (Xóa dấu tiếng Việt)
            string patientName = RemoveSign4VietnameseString(doc.PatientName ?? "BenhNhan");
            string dateStr = doc.PatientSignedDt.ToString("yyyyMMdd");

            return new FileDownloadDto
            {
                FileName = $"PhieuCamKet_{patientName}_{dateStr}.pdf",
                FileBytes = fileBytes
            };
        }

        [AbpAuthorize] // (Nên đổi thành Permission riêng)
        public async Task<string> GetSignatureImageAsync(string docId, string type)
        {
            var parameters = new { p_DOC_ID = docId.Trim() };
            var dataList = await storeProcedureProvider.GetDataFromStoredProcedure<dynamic>(
                CommonStoreProcedureConsts.MED_SIGNED_DOCUMENT_BYID, parameters);

            var firstRow = dataList?.FirstOrDefault();
            if (firstRow == null) throw new UserFriendlyException("Không tìm thấy chứng từ.");

            byte[]  iv = null, tag = null, wdek = null;

            string minioPath = Convert.ToString(firstRow.SIGNATURE_MINIO_PATH);
            if (string.IsNullOrWhiteSpace(minioPath))
                throw new UserFriendlyException("Chứng từ này không có dữ liệu chữ ký đính kèm.");

            if (type == "PATIENT")
            {
                iv = firstRow.SIG_IV as byte[];
                tag = firstRow.SIG_TAG as byte[];
                wdek = firstRow.SIG_WDEK as byte[];
            }

            if (iv == null || tag == null || wdek == null)
                throw new UserFriendlyException("Dữ liệu khóa giải mã chữ ký không đầy đủ.");

            byte[] encryptedBytes = null;

            // Lưu ý: MinioStorageService.GetFileAsync của bạn đang nhận objectName (đã bỏ prefix bucket)
            // Nếu minioPath đang có dạng /bucket/tenants/... thì cần cắt bỏ phần /bucket/ đi.
            string bucketPrefix = $"/{_minioStorageService.BucketName}/";
            string objectName = minioPath.StartsWith(bucketPrefix)
                ? minioPath.Substring(bucketPrefix.Length)
                : minioPath;

            // Xóa dấu '/' ở đầu nếu có
            if (objectName.StartsWith("/")) objectName = objectName.Substring(1);

            try
            {
                // Lấy TenantId từ DB (để đảm bảo lấy đúng file, kể cả khi người xem đang đăng nhập sai tenant)
                int? docTenantId = firstRow.TENANT_ID != null ? (int?)Convert.ChangeType(firstRow.TENANT_ID, typeof(int)) : null;

                using (var stream = await _minioStorageService.GetFileAsync(objectName, docTenantId))
                using (var ms = new MemoryStream())
                {
                    await stream.CopyToAsync(ms);
                    encryptedBytes = ms.ToArray();
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Lỗi tải file chữ ký từ MinIO. Path: {objectName}", ex);
                throw new UserFriendlyException("Không thể tải dữ liệu chữ ký từ máy chủ lưu trữ. Vui lòng thử lại sau.");
            }

            if (encryptedBytes == null || encryptedBytes.Length == 0)
                throw new UserFriendlyException("Dữ liệu chữ ký bị rỗng.");

            var payload = new EncryptedPayload { Ciphertext = encryptedBytes, Iv = iv, Tag = tag, WrappedDek = wdek };
            var plainBytes = await _kms.DecryptAsync(payload, "patient-signature");

            try
            {
                return "data:image/png;base64," + Convert.ToBase64String(plainBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plainBytes);
            }
        }

        public async Task<CreateQrSignSessionOutput> CreateQrSignSession(CreateQrSignSessionInput input)
        {
            if (input == null || string.IsNullOrWhiteSpace(input.ConsentPayloadJson))
            {
                throw new UserFriendlyException("Dữ liệu phiếu cam kết không hợp lệ.");
            }

            var sessionId = Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant();
            var pinCode = new Random().Next(100000, 999999).ToString();
            var now = Clock.Now;
            var expireDuration = TimeSpan.FromMinutes(5);

            var sessionData = new QrQuickSignSessionDto
            {
                SessionId = sessionId,
                PinCode = pinCode,
                TenantId = AbpSession.TenantId, // null nếu chưa bật Multi-tenant
                ExmId = input.ExmId,
                PatientId = input.PatientId,
                DoctorId = input.DoctorId,
                ConsentPayloadJson = input.ConsentPayloadJson,
                CreatedAt = now,
                ExpiresAt = now.Add(expireDuration)
            };

            await GetQrCache().SetAsync(
                sessionId,
                sessionData,
                slidingExpireTime: null,
                absoluteExpireTime: DateTimeOffset.UtcNow.Add(expireDuration)
            );

            return new CreateQrSignSessionOutput
            {
                SessionId = sessionId,
                PinCode = pinCode,
                ExpireSeconds = (int)expireDuration.TotalSeconds
            };
        }

        /// <summary>
        /// 2. Điện thoại khách hàng quét QR và nhập PIN để tải nội dung phiếu (Không cần đăng nhập)
        /// </summary>
        [AbpAllowAnonymous]
        public async Task<QrQuickSignSessionPublicOutput> GetQrSignSession(string sessionId, string pinCode)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                throw new UserFriendlyException("Mã phiên ký không hợp lệ.");
            }

            var normalizedId = sessionId.Trim().ToUpperInvariant();
            var cacheItem = await GetQrCache().GetOrDefaultAsync(normalizedId);

            if (cacheItem == null || Clock.Now > cacheItem.ExpiresAt)
            {
                throw new UserFriendlyException("Mã QR đã hết hiệu lực (quá 5 phút). Vui lòng yêu cầu bác sĩ tạo mã QR mới.");
            }

            if (!string.Equals(cacheItem.PinCode, pinCode?.Trim(), StringComparison.Ordinal))
            {
                throw new UserFriendlyException("Mã PIN xác nhận không chính xác.");
            }

            var remaining = (int)Math.Max(0, (cacheItem.ExpiresAt - Clock.Now).TotalSeconds);

            return new QrQuickSignSessionPublicOutput
            {
                SessionId = cacheItem.SessionId,
                ExmId = cacheItem.ExmId,
                PatientId = cacheItem.PatientId,
                DoctorId = cacheItem.DoctorId,
                ConsentPayloadJson = cacheItem.ConsentPayloadJson,
                RemainingSeconds = remaining
            };
        }

        /// <summary>
        /// 3. Khách hàng ký hoặc từ chối ký từ xa qua điện thoại (Không cần đăng nhập)
        /// </summary>
        [AbpAllowAnonymous]
        public async Task<bool> SubmitQrSignature(SubmitQrSignatureInput input)
        {
            if (input == null || string.IsNullOrWhiteSpace(input.SessionId))
            {
                throw new UserFriendlyException("Mã phiên ký không hợp lệ.");
            }

            var normalizedId = input.SessionId.Trim().ToUpperInvariant();
            var cacheItem = await GetQrCache().GetOrDefaultAsync(normalizedId);

            if (cacheItem == null || Clock.Now > cacheItem.ExpiresAt)
            {
                throw new UserFriendlyException("Phiên ký đã hết hạn hoặc đã bị hủy bởi phòng khám.");
            }

            if (!string.IsNullOrWhiteSpace(cacheItem.PinCode) && !string.IsNullOrWhiteSpace(input.PinCode))
            {
                if (!string.Equals(cacheItem.PinCode, input.PinCode.Trim(), StringComparison.Ordinal))
                {
                    throw new UserFriendlyException("Mã PIN xác nhận không chính xác.");
                }
            }

            if (input.IsRefused)
            {
                cacheItem.IsRefused = true;
                cacheItem.RefusalReason = input.RefusalReason?.Trim();
                cacheItem.SignedAt = Clock.Now;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(input.SignatureImage))
                {
                    throw new UserFriendlyException("Vui lòng cung cấp chữ ký điện tử.");
                }

                cacheItem.IsSigned = true;
                cacheItem.SignatureImage = input.SignatureImage;
                cacheItem.SignerName = input.SignerName?.Trim();
                cacheItem.SignerRelationship = string.IsNullOrWhiteSpace(input.SignerRelationship) ? "SELF" : input.SignerRelationship.Trim();
                cacheItem.SignerCccd = input.SignerCccd?.Trim();
                cacheItem.SignerPhone = input.SignerPhone?.Trim();
                cacheItem.SignedAt = Clock.Now;
            }
            
            // Đảm bảo cache tồn tại tối thiểu 3 phút để PC Bác sĩ kịp nhận
            var expireTime = DateTimeOffset.UtcNow.AddMinutes(3);
            await GetQrCache().SetAsync(
                normalizedId,
                cacheItem,
                slidingExpireTime: null,
                absoluteExpireTime: expireTime
            );

            return true;
        }

        /// <summary>
        /// 4. Bác sĩ (PC) hoặc Bệnh nhân (Mobile) kiểm tra trạng thái phiên ký
        /// </summary>
        [AbpAllowAnonymous]
        public async Task<QrSignStatusOutput> GetQrSignStatus(string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                return new QrSignStatusOutput { IsExpired = true, IsSigned = false, IsRefused = false };
            }

            var normalizedId = sessionId.Trim().ToUpperInvariant();
            var cacheItem = await GetQrCache().GetOrDefaultAsync(normalizedId);

            if (cacheItem == null || Clock.Now > cacheItem.ExpiresAt)
            {
                return new QrSignStatusOutput
                {
                    SessionId = normalizedId,
                    IsExpired = true,
                    IsSigned = false,
                    IsRefused = false
                };
            }

            return new QrSignStatusOutput
            {
                SessionId = cacheItem.SessionId,
                IsSigned = cacheItem.IsSigned,
                IsRefused = cacheItem.IsRefused,
                RefusalReason = cacheItem.RefusalReason,
                IsExpired = false,
                SignatureImage = cacheItem.SignatureImage,
                SignerName = cacheItem.SignerName,
                SignerRelationship = cacheItem.SignerRelationship,
                SignerCccd = cacheItem.SignerCccd,
                SignerPhone = cacheItem.SignerPhone,
                SignedAt = cacheItem.SignedAt
            };
        }

        /// <summary>
        /// 5. Hủy phiên ngay sau khi khách đã ký xong hoặc Bác sĩ đóng modal để dọn dẹp cache
        /// </summary>
        [AbpAllowAnonymous]
        public async Task InvalidateQrSignSession(string sessionId)
        {
            if (!string.IsNullOrWhiteSpace(sessionId))
            {
                await GetQrCache().RemoveAsync(sessionId.Trim().ToUpperInvariant());
            }
        }

        [AbpAuthorize]
        [Microsoft.AspNetCore.Mvc.HttpGet]
        public async Task<Microsoft.AspNetCore.Mvc.FileContentResult> PreviewConsentPdfAsync(string docId)
        {
            var doc = await GetSignedDocumentByIdAsync(docId);
            var fileBytes = await GetConsentPdfBytesAsync(docId, doc.TenantId);

            return new Microsoft.AspNetCore.Mvc.FileContentResult(fileBytes, "application/pdf");
        }

        /// <summary>
        /// Hàm băm SHA-256 chuỗi UTF-8 trả về chuỗi Hex in hoa đúng 64 ký tự
        /// </summary>
        /// 
        private static string ComputeSha256Hex(string rawData)
        {
            using (var sha256 = SHA256.Create())
            {
                // Dùng Unicode (UTF-16LE) để đồng nhất toàn hệ thống
                byte[] bytes = sha256.ComputeHash(Encoding.Unicode.GetBytes(rawData));
                var sb = new StringBuilder(64);
                foreach (byte b in bytes) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }

        private static string BuildCanonicalForSave(ProcedureDetailSignItem item, SaveSignedDocumentBatchInput input)
        {
            var sb = new StringBuilder();
            // \u001F tương đương NCHAR(31)
            void A(string v) => sb.Append(v ?? string.Empty).Append('\u001F');

            A("v2");
            A(item.TreatmentDetailId.ToString());
            A(input.ExmId?.Trim());
            A(input.PatientId?.Trim());
            A(input.DoctorId?.Trim());
            A("CONSENT_SURGERY"); // item.DocType
            A($"Phiếu cam kết: {item.ProcedureName}" + (string.IsNullOrWhiteSpace(item.RelevantTeeth) ? "" : $" (Răng {item.RelevantTeeth})")); // item.DocTitle
            A(item.RelevantTeeth?.Trim());
            A(item.DocumentContent);
            A(input.SignerName?.Trim());
            A(string.IsNullOrWhiteSpace(input.SignerRelationship) ? "SELF" : input.SignerRelationship.Trim());
            A(input.SignerCccd?.Trim());
            A(input.SignerPhone?.Trim());
            A(input.SignerIp?.Trim());
            A(input.IsDoctorVerified ? "1" : "0");

            return sb.ToString();
        }

        private static string BuildCanonicalForVerify(MedSignedDocumentDto d)
        {
            var sb = new StringBuilder();
            void A(string v) => sb.Append(v ?? string.Empty).Append('\u001F');

            A("v2");
            A(d.TreatmentDetailId?.ToString());
            A(d.ExmId);
            A(d.PatientId);
            A(d.DoctorId);
            A(d.DocType);
            A(d.DocTitle);
            A(d.RelevantTeeth);
            A(d.DocumentContent);
            A(d.SignerName);
            A(d.SignerRelationship);
            A(d.SignerCccd);
            A(d.SignerPhone);
            A(d.SignerIp);
            A(d.IsDoctorVerified ? "1" : "0");

            return sb.ToString();
        }

        private async Task<byte[]> GetConsentPdfBytesAsync(string docId, int? tenantId)
        {
            // 1. Lấy đường dẫn lưu trữ nội bộ từ bảng CM_ATTACH_FILE
            var attachFiles = await storeProcedureProvider.GetDataFromStoredProcedure<AttachmentDto>(
                CommonStoreProcedureConsts.CM_ATTACH_FILE_GET_BY_REF,
                new
                {
                    p_REF_ID = docId,
                    p_REF_TYPE = "CONSENT_PDF",
                    p_TENANT_ID = tenantId
                }
            );

            var attachFile = attachFiles.FirstOrDefault();

            // Nếu chưa có file (Job Hangfire đang chạy ngầm chưa xong) thì báo lỗi
            if (attachFile == null || string.IsNullOrWhiteSpace(attachFile.PathNew))
            {
                throw new UserFriendlyException("File PDF đang được khởi tạo hoặc chưa có sẵn. Vui lòng thử lại sau giây lát.");
            }

            // 2. Chuẩn hóa object key trên MinIO (cắt bỏ tên bucket ở đầu nếu có)
            string bucketName = _minioStorageService.BucketName;
            string objectName = attachFile.PathNew.TrimStart('/');

            if (!string.IsNullOrWhiteSpace(bucketName))
            {
                string bucketPrefix = $"{bucketName.Trim('/')}/";
                if (objectName.StartsWith(bucketPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    objectName = objectName.Substring(bucketPrefix.Length);
                }
            }

            // 3. Tải file từ MinIO
            using (var stream = await _minioStorageService.GetFileAsync(objectName, tenantId))
            using (var ms = new MemoryStream())
            {
                await stream.CopyToAsync(ms);
                return ms.ToArray();
            }
        }
        private string RemoveSign4VietnameseString(string str)
        {
            if (string.IsNullOrEmpty(str)) return "";

            // Bảng mã chuyển đổi
            string[] VietnameseSigns = new string[]
            {
                "aAeEoOuUiIdDyY",
                "áàạảãâấầậẩẫăắằặẳẵ", "ÁÀẠẢÃÂẤẦẬẨẪĂẮẰẶẲẴ",
                "éèẹẻẽêếềệểễ", "ÉÈẸẺẼÊẾỀỆỂỄ",
                "óòọỏõôốồộổỗơớờợởỡ", "ÓÒỌỎÕÔỐỒỘỔỖƠỚỜỢỞỠ",
                "úùụủũưứừựửữ", "ÚÙỤỦŨƯỨỪỰỬỮ",
                "íìịỉĩ", "ÍÌỊỈĨ",
                "đ", "Đ",
                "ýỳỵỷỹ", "ÝỲỴỶỸ"
            };

            // Duyệt qua từng ký tự có dấu và thay thế bằng ký tự không dấu tương ứng
            for (int i = 1; i < VietnameseSigns.Length; i++)
            {
                for (int j = 0; j < VietnameseSigns[i].Length; j++)
                    str = str.Replace(VietnameseSigns[i][j], VietnameseSigns[0][i - 1]);
            }

            // (Tùy chọn) Xóa các ký tự đặc biệt và thay thế khoảng trắng bằng dấu gạch dưới
            // str = Regex.Replace(str, @"[^a-zA-Z0-9\s]", ""); // Xóa ký tự lạ
            // str = Regex.Replace(str, @"\s+", "_"); // Đổi khoảng trắng thành _

            // Loại bỏ khoảng trắng (nếu bạn muốn tên file liền mạch: BUI_THI_THUY)
            str = Regex.Replace(str, @"\s+", "_");

            return str;
        }
        private ITypedCache<string, QrQuickSignSessionDto> GetQrCache()
        {
            return _cacheManager.GetCache<string, QrQuickSignSessionDto>(QrSignCacheName);
        }
    }
}
