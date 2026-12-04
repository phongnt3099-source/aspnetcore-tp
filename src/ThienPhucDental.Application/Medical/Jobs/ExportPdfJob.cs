using Abp.BackgroundJobs;
using Abp.Collections.Extensions;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Runtime.Session;
using Abp.Threading;
using Hangfire;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ThienPhucDental.Common;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.CoreModule.Utils;
using ThienPhucDental.Medical;
using ThienPhucDental.Medical.Dto;
using ThienPhucDental.ProcedureHelpers;

namespace ThienPhucDental.Jobs
{
    [Queue("pdf")]
    [AutomaticRetry(Attempts = 3, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public class ExportPdfJob : BackgroundJob<PdfJobArgs>, ITransientDependency
    {

        private readonly IStoreProcedureProvider _storeProcedureProvider;
        private readonly IMedConsentAppService _medConsentAppService; // Gọi để lấy data
        private readonly IPdfSignatureService _pdfSignatureService;
        private readonly IMinioStorageService _minioStorageService;
        private readonly IAbpSession _session;

        public ExportPdfJob(
            IMedConsentAppService medConsentAppService,
            IPdfSignatureService pdfSignatureService,
            IMinioStorageService minioStorageService,
            IAbpSession session,
            IStoreProcedureProvider storeProcedureProvider)
        {
            _medConsentAppService = medConsentAppService;
            _pdfSignatureService = pdfSignatureService;
            _minioStorageService = minioStorageService;
            _storeProcedureProvider = storeProcedureProvider;
            _session = session;
        }

        public override void Execute(PdfJobArgs args)
        {
            using (_session.Use(args.TenantId, args.UserId))
            {
                // 1. Lấy dữ liệu chứng từ (đã bao gồm verify hash)
                // Lưu ý: Hàm GetSignedDocumentByIdAsync của bạn là async, nhưng Job chạy đồng bộ
                var doc = AsyncHelper.RunSync(() => _medConsentAppService.GetSignedDocumentByIdAsync(args.DocId));

                string risksFromOne = "";

                if (!string.IsNullOrEmpty(doc.DocumentContent))
                {
                    // Normalize lại chuỗi để đảm bảo xuống dòng luôn là \n
                    string normalizedContent = doc.DocumentContent.Replace("\r\n", "\n");

                    var match = Regex.Match(
                        normalizedContent,
                        @"(?:II\.|CÁC NGUY CƠ).*?\n(?<content>.*?)(?=\n\s*-{5,}|\n\s*(?:III\.|CAM KẾT)|$)",
                        RegexOptions.Singleline | RegexOptions.IgnoreCase
                    );

                    if (match.Success)
                    {
                        // 1. Xoá các tag [COMMON]...
                        var rawRisks = Regex.Replace(
                            match.Groups["content"].Value,
                            @"\[(COMMON|RARE_SEVERE|PATIENT_SPECIFIC)\]\s*",
                            string.Empty
                        );

                        // 2. Tách thành từng dòng, Trim sạch khoảng trắng ở đầu và cuối MỖI DÒNG
                        var lines = rawRisks.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                                            .Select(l => l.Trim()) // <--- QUAN TRỌNG: Xoá space đầu dòng
                                            .Where(l => !string.IsNullOrWhiteSpace(l)); // Bỏ các dòng trống

                        // 3. Nối lại thành chuỗi
                        risksFromOne = string.Join("\n", lines);
                    }
                    else
                    {
                        // Nếu vẫn thất bại, ghi log để debug xem data thực tế đang là gì
                        Logger.Warn("Không tìm thấy phần II trong DocumentContent. Data: " + doc.DocumentContent);
                    }
                }


                // 2. Cắt các thông tin phụ để truyền vào Template
                string treatmentName = doc.TreatmentName;
                string risks = risksFromOne;
                string address = doc.PatientAddress;
                string diagnosis = doc.Diagnosis;

                // 3. Sinh file PDF (Có chữ ký + niêm phong)
                byte[] pdfBytes = AsyncHelper.RunSync(() =>
                    _pdfSignatureService.GenerateSignedPdfAsync(doc, treatmentName, risks, address, diagnosis));

                // 4. Upload lên MinIO
                string fileName = $"consents/{DateTime.Now:yyyy/MM}/{args.DocId}.pdf";
                using (var stream = new MemoryStream(pdfBytes))
                {
                    var storagePath = AsyncHelper.RunSync(() =>
                        _minioStorageService.UploadFileAsync(stream, fileName, "application/pdf", null));

                    // 5. Cập nhật STORAGE_PATH vào DB 
                    var upsertParams = new
                    {
                        p_TENANT_ID = args.TenantId,
                        p_REF_ID = args.DocId,
                        p_REF_TYPE = "CONSENT_PDF",
                        p_FILE_NAME_OLD = Path.GetFileName(fileName),
                        p_FILE_NAME_NEW = Path.GetFileName(fileName),
                        p_PATH_NEW = storagePath,
                        p_FILE_SIZE = (long)pdfBytes.Length,
                        p_FILE_TYPE = "application/pdf",
                        p_NOTES = "PDF chứng từ ký số",
                        p_CREATOR_USER_ID = args.UserId
                    };

                    var upsertResult = AsyncHelper.RunSync(() =>
                        _storeProcedureProvider.GetDataFromStoredProcedure<InsertResult>(
                            CommonStoreProcedureConsts.CM_ATTACH_FILE_UPD, upsertParams))
                        .FirstOrDefault();

                    if (upsertResult == null || upsertResult.Result != "0")
                    {
                        Logger.Error($"Lỗi lưu trữ thông tin tệp tin PDF vào cơ sở dữ liệu. DocId: {args.DocId}, Error: {upsertResult?.ErrorDesc}");
                    }

                }
            }
        }
    }
}