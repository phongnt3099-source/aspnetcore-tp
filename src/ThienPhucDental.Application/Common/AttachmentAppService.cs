using Abp.Auditing;
using Abp.Authorization;
using Abp.UI;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ThienPhucDental.Common.Dto;
using ThienPhucDental.Common.Storage;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.CoreModule.Utils;
using ThienPhucDental.ProcedureHelpers;

namespace ThienPhucDental.Common
{
    public class AttachmentAppService : ThienPhucDentalAppServiceBase, IAttachmentAppService
    {
        private readonly IMinioStorageService _minioStorageService;

        // Whitelist định dạng cho phép (tuyệt đối cấm .svg, .html, .exe, .aspx...)
        private static readonly string[] PermittedExtensions = { ".jpg", ".jpeg", ".png", ".pdf", ".dcm", ".zip" };
        private const long MaxProxyUploadSize = 10L * 1024 * 1024;   // 10MB qua Backend
        private const long MaxDirectUploadSize = 200L * 1024 * 1024; // 200MB qua Presigned URL

        public AttachmentAppService(IMinioStorageService minioStorageService)
        {
            _minioStorageService = minioStorageService;
        }

        #region LUỒNG 1: FILE <= 10MB (BACKEND TRUNG GIAN -> MINIO TEMP -> MINIO CHÍNH THỨC)

        /// <summary>
        /// Bước 1: Nhận file từ client, kiểm tra Magic Bytes trên RAM và đẩy vào vùng temp/ trên MinIO.
        /// </summary>
        [AbpAuthorize]
        [HttpPost]
        public async Task<UploadTempOutput> UploadTempFileAsync([FromForm] IFormFile file)
        {
            if (file == null || file.Length == 0)
                throw new UserFriendlyException("Tệp tin không hợp lệ.");

            if (file.Length > MaxProxyUploadSize)
                throw new UserFriendlyException("Tệp tin vượt quá 10MB. Vui lòng sử dụng luồng tải lên trực tiếp.");

            string safeOriginalName = Path.GetFileName(file.FileName ?? string.Empty);
            string extension = Path.GetExtension(safeOriginalName)?.ToLowerInvariant();
            string contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;

            if (string.IsNullOrEmpty(extension) || !PermittedExtensions.Contains(extension))
                throw new UserFriendlyException("Định dạng tệp tin không được hỗ trợ.");

            using var fileStream = file.OpenReadStream();
            using var memoryStream = new MemoryStream();
            await fileStream.CopyToAsync(memoryStream);
            byte[] fileBytes = memoryStream.ToArray();

            if (!IsValidHeaderSignature(fileBytes, extension))
                throw new UserFriendlyException("Nội dung tệp tin không khớp với định dạng cho phép (Magic Bytes không hợp lệ).");

            memoryStream.Position = 0;

            var fileToken = Guid.NewGuid().ToString("N");
            var minioTempRelativePath = $"temp/{fileToken}{extension}";

            await _minioStorageService.UploadFileAsync(
                memoryStream,
                minioTempRelativePath,
                contentType,
                AbpSession.TenantId
            );

            return new UploadTempOutput
            {
                FileToken = fileToken,
                FileName = SanitizeDisplayFileName(safeOriginalName),
                FileSize = fileBytes.Length
            };
        }

        /// <summary>
        /// Bước 2: Chuyển file từ phân vùng temp/ sang thư mục chính thức trên MinIO và ghi DB.
        /// Nếu truyền kèm input.ExmId, tự động tạo thêm bản ghi liên kết với phiếu khám (dùng chung PATH_NEW).
        /// </summary>
        [AbpAuthorize]
        public async Task<List<string>> ConfirmUploadAsync(ConfirmUploadInput input)
        {
            if (input?.Files == null || !input.Files.Any()) return new List<string>();

            string folderCategory = ResolveFolderCategory(input.RefType);
            string dateFolder = DateTime.Now.ToString("yyyy/MM");

            var createdMinioPaths = new List<string>();
            var tempMinioPathsToClean = new List<string>();
            var createdAttachIds = new List<string>();

            try
            {
                foreach (var file in input.Files)
                {
                    // 1. Chống Path Traversal: kiểm tra FileToken (GUID) và extension
                    string tempObjectPath = BuildSafeMinioTempPath(file.FileToken, file.OriginalFileName);

                    // 2. Xác thực file tạm tồn tại trên MinIO và lấy kích thước thật
                    long actualFileSize = await _minioStorageService.VerifyAndGetFileSizeAsync(tempObjectPath);

                    string safeOriginalName = SanitizeDisplayFileName(file.OriginalFileName);
                    string extension = Path.GetExtension(Path.GetFileName(file.OriginalFileName)).ToLowerInvariant();
                    string secureFileName = $"{Guid.NewGuid()}{extension}";
                    string targetRelativePath = $"{folderCategory}/{dateFolder}/{secureFileName}";

                    // 3. Copy trực tiếp nội bộ trên MinIO
                    string fullTargetMinioPath = await _minioStorageService.CopyFileAsync(
                        tempObjectPath,
                        targetRelativePath,
                        AbpSession.TenantId
                    );

                    createdMinioPaths.Add(fullTargetMinioPath);
                    tempMinioPathsToClean.Add(tempObjectPath);

                    // 4. Lưu bản ghi chính vào Database (RefId = cuS_ID)
                    string primaryAttachId = await InsertAttachmentToDbAsync(
                        input.RefId,
                        input.RefType,
                        fullTargetMinioPath,
                        safeOriginalName,
                        secureFileName,
                        actualFileSize,
                        file.ContentType,
                        input.Note
                    );
                    createdAttachIds.Add(primaryAttachId);

                    // 5. Nếu đang ở phiếu khám (có ExmId) -> Lưu thêm bản ghi liên kết cho ExmId (dùng chung PATH_NEW)
                    if (!string.IsNullOrWhiteSpace(input.ExmId) &&
                        !string.Equals(input.ExmId, input.RefId, StringComparison.OrdinalIgnoreCase))
                    {
                        await InsertAttachmentToDbAsync(
                            input.ExmId,
                            input.RefType,
                            fullTargetMinioPath,
                            safeOriginalName,
                            secureFileName,
                            actualFileSize,
                            file.ContentType,
                            input.Note
                        );
                    }
                }

                // 6. Xóa các object tạm trong temp/ trên MinIO
                foreach (var tempPath in tempMinioPathsToClean)
                {
                    try { await _minioStorageService.DeleteFileAsync(tempPath); } catch { }
                }

                return createdAttachIds;
            }
            catch (Exception ex)
            {
                // ROLLBACK: Xóa sạch các object đích đã copy trên MinIO nếu DB lỗi
                foreach (var minioPath in createdMinioPaths)
                {
                    try { await _minioStorageService.DeleteFileAsync(minioPath); } catch { }
                }
                Logger.Error($"Lỗi khi xác nhận upload tệp tin trên MinIO. Đã rollback: {ex.Message}", ex);
                throw;
            }
        }

        #endregion

        #region LUỒNG 2: FILE > 10MB (CẤP PHÉP PRESIGNED URL ĐẨY THẲNG LÊN MINIO)

        /// <summary>
        /// Bước 1 (Direct): Cấp phép Presigned PUT URL để trình duyệt đẩy thẳng X-Quang/CT nặng lên MinIO.
        /// </summary>
        [AbpAuthorize]
        public async Task<RequestDirectUploadOutput> RequestDirectUploadAsync(RequestDirectUploadInput input)
        {
            if (input.FileSize <= 0 || input.FileSize > MaxDirectUploadSize)
                throw new UserFriendlyException("Dung lượng tệp tin phải từ 1B đến 200MB.");

            string safeOriginalName = Path.GetFileName(input.OriginalFileName ?? string.Empty);
            string extension = Path.GetExtension(safeOriginalName)?.ToLowerInvariant();

            if (string.IsNullOrEmpty(extension) || !PermittedExtensions.Contains(extension))
                throw new UserFriendlyException("Định dạng tệp tin không được phép tải lên.");

            string folderCategory = ResolveFolderCategory(input.RefType);
            string secureFileName = $"{Guid.NewGuid()}{extension}";
            string relativePath = $"{folderCategory}/{DateTime.Now:yyyy/MM}/{secureFileName}";

            var (presignedUrl, fullObjectPath) = await _minioStorageService.GetPresignedUploadUrlAsync(
                relativePath,
                900,
                AbpSession.TenantId
            );

            return new RequestDirectUploadOutput
            {
                UploadUrl = presignedUrl,
                ObjectPath = fullObjectPath,
                SecureFileName = secureFileName
            };
        }

        /// <summary>
        /// Bước 2 (Direct): Xác thực Path Traversal, dung lượng và Magic Bytes (256 bytes đầu) trên MinIO trước khi ghi DB.
        /// </summary>
        [AbpAuthorize]
        public async Task<List<string>> ConfirmDirectUploadAsync(ConfirmDirectUploadInput input)
        {
            if (input?.Files == null || !input.Files.Any()) return new List<string>();

            var createdAttachIds = new List<string>();

            try
            {
                foreach (var file in input.Files)
                {
                    // 1. Chống Path Traversal & Cross-Tenant
                    ValidateMinioOfficialPath(file.ObjectPath, _minioStorageService.BucketName, AbpSession.TenantId);

                    // 2. Xác thực file tồn tại trên MinIO & lấy dung lượng thật
                    long actualFileSize = await _minioStorageService.VerifyAndGetFileSizeAsync(file.ObjectPath);

                    if (actualFileSize <= 0 || actualFileSize > MaxDirectUploadSize)
                    {
                        await _minioStorageService.DeleteFileAsync(file.ObjectPath);
                        throw new UserFriendlyException($"Tệp '{file.OriginalFileName}' có dung lượng không hợp lệ.");
                    }

                    // 3. Kiểm tra Magic Bytes 256 bytes đầu
                    string safeOriginalName = SanitizeDisplayFileName(file.OriginalFileName);
                    string extension = Path.GetExtension(Path.GetFileName(file.OriginalFileName))?.ToLowerInvariant();

                    byte[] headerBytes = await _minioStorageService.GetFileHeaderBytesAsync(file.ObjectPath, 256);
                    if (!IsValidHeaderSignature(headerBytes, extension))
                    {
                        await _minioStorageService.DeleteFileAsync(file.ObjectPath);
                        Logger.Warn($"Từ chối tệp giả mạo Magic Bytes qua Direct Upload. User: {AbpSession.UserId}, Path: {file.ObjectPath}");
                        throw new UserFriendlyException($"Nội dung tệp '{safeOriginalName}' không khớp với định dạng {extension} và đã bị xóa.");
                    }

                    // 4. Lưu bản ghi chính vào Database (RefId = cuS_ID)
                    string actualSecureFileName = Path.GetFileName(file.ObjectPath);
                    string primaryAttachId = await InsertAttachmentToDbAsync(
                        input.RefId,
                        input.RefType,
                        file.ObjectPath,
                        safeOriginalName,
                        actualSecureFileName,
                        actualFileSize,
                        file.ContentType,
                        input.Note
                    );
                    createdAttachIds.Add(primaryAttachId);

                    // 5. Nếu đang ở phiếu khám (có ExmId) -> Lưu thêm bản ghi liên kết cho ExmId
                    if (!string.IsNullOrWhiteSpace(input.ExmId) &&
                        !string.Equals(input.ExmId, input.RefId, StringComparison.OrdinalIgnoreCase))
                    {
                        await InsertAttachmentToDbAsync(
                            input.ExmId,
                            input.RefType,
                            file.ObjectPath,
                            safeOriginalName,
                            actualSecureFileName,
                            actualFileSize,
                            file.ContentType,
                            input.Note
                        );
                    }
                }

                return createdAttachIds;
            }
            catch (Exception ex)
            {
                foreach (var file in input.Files)
                {
                    if (!string.IsNullOrWhiteSpace(file.ObjectPath))
                    {
                        try { await _minioStorageService.DeleteFileAsync(file.ObjectPath); } catch { }
                    }
                }
                Logger.Error($"Lỗi khi xác nhận Direct Upload trên MinIO: {ex.Message}", ex);
                throw;
            }
        }

        #endregion

        #region LẤY DANH SÁCH, LIÊN KẾT PHIẾU KHÁM, XEM TRƯỚC, TẢI VỀ & XÓA FILE

        [AbpAuthorize]
        public async Task<List<AttachmentDto>> GetFilesAsync(string refId, string refType)
        {
            var result = (await storeProcedureProvider.GetDataFromStoredProcedure<AttachmentDto>(
                "CM_ATTACH_FILE_GetByRef",
                new
                {
                    P_REF_ID = refId,
                    P_REF_TYPE = refType,
                    p_TENANT_ID = AbpSession.TenantId
                })).ToList();

            foreach (var item in result)
            {
                if (!string.IsNullOrEmpty(item.AttachId))
                {
                    item.PreviewUrl = $"/api/services/app/Attachment/PreviewFile?attachId={item.AttachId}";
                }

                // Không lộ đường dẫn bucket/tenant nội bộ; dùng FileNameNew (GUID) để FE đối chiếu liên kết EXM_ID an toàn
                item.PathNew = item.FileNameNew;
            }

            return result;
        }

        /// <summary>
        /// Nhân bản bản ghi metadata gắn vào EXM_ID (dùng chung PATH_NEW trên MinIO, không tốn thêm dung lượng).
        /// Dùng khi bác sĩ tải tệp lên lúc tạo mới phiếu khám (chưa có EXM_ID), sau đó bấm Lưu phiếu khám.
        /// </summary>
        [AbpAuthorize]
        [HttpPost]
        public async Task LinkAttachmentsToExaminationAsync(LinkAttachmentsInput input)
        {
            if (string.IsNullOrWhiteSpace(input?.ExmId) || input.AttachIds == null || !input.AttachIds.Any())
            {
                return;
            }

            string effectiveRefType = string.IsNullOrWhiteSpace(input.RefType) ? "XRAY" : input.RefType;

            var existingExmFiles = (await storeProcedureProvider.GetDataFromStoredProcedure<AttachmentDto>(
                "CM_ATTACH_FILE_GetByRef",
                new
                {
                    P_REF_ID = input.ExmId,
                    P_REF_TYPE = effectiveRefType,
                    p_TENANT_ID = AbpSession.TenantId
                })).ToList();

            var existingFileNames = new HashSet<string>(
                existingExmFiles.Where(f => !string.IsNullOrWhiteSpace(f.FileNameNew)).Select(f => f.FileNameNew),
                StringComparer.OrdinalIgnoreCase
            );

            foreach (var attachId in input.AttachIds.Distinct())
            {
                if (string.IsNullOrWhiteSpace(attachId)) continue;

                // Lấy bản ghi gốc từ DB (còn nguyên PathNew thật trên MinIO)
                var sourceFile = await GetAttachmentByIdAsync(attachId);
                if (sourceFile == null || string.IsNullOrWhiteSpace(sourceFile.PathNew)) continue;

                // Chống trùng lặp nếu tệp này đã được gắn vào ExmId rồi
                if (!string.IsNullOrWhiteSpace(sourceFile.FileNameNew) && existingFileNames.Contains(sourceFile.FileNameNew))
                {
                    continue;
                }

                await InsertAttachmentToDbAsync(
                    input.ExmId,
                    effectiveRefType,
                    sourceFile.PathNew,
                    sourceFile.FileNameOld,
                    sourceFile.FileNameNew,
                    sourceFile.FileSize,
                    sourceFile.FileType,
                    sourceFile.Notes
                );

                if (!string.IsNullOrWhiteSpace(sourceFile.FileNameNew))
                {
                    existingFileNames.Add(sourceFile.FileNameNew);
                }
            }
        }

        [AbpAuthorize]
        [HttpPost]
        public async Task UpdateAttachmentNoteAsync(UpdateAttachmentNoteInput input)
        {
            if (string.IsNullOrWhiteSpace(input?.AttachId))
                throw new UserFriendlyException("Mã tệp đính kèm không hợp lệ.");

            string safeNote = string.IsNullOrWhiteSpace(input.Notes)
                ? null
                : WebUtility.HtmlEncode(input.Notes.Trim());

            var dbResult = (await storeProcedureProvider.GetDataFromStoredProcedure<InsertResult>(
                            CommonStoreProcedureConsts.CM_ATTACH_FILE_NOTE_UPD,
                            new
                            {
                                p_ATTACH_ID = input.AttachId,
                                p_NOTES = safeNote,
                                p_TENANT_ID = AbpSession.TenantId,
                                p_USER_NAME = AbpSession.UserId,
                                p_IP_ADDRESS = GetClientIpAddress()
                            })).FirstOrDefault();

            if (dbResult != null && dbResult.Result != "0")
            {
                throw new UserFriendlyException(dbResult.ErrorDesc ?? "Không thể cập nhật ghi chú tệp đính kèm.");
            }
        }

        [AbpAuthorize]
        public async Task<AttachmentDto> GetAttachmentByIdAsync(string attachId)
        {
            if (string.IsNullOrWhiteSpace(attachId))
                throw new UserFriendlyException("Mã tệp đính kèm không hợp lệ.");

            var parameters = new
            {
                p_ATTACH_ID = attachId,
                p_TENANT_ID = AbpSession.TenantId
            };

            var list = await storeProcedureProvider.GetDataFromStoredProcedure<AttachmentDto>(
                CommonStoreProcedureConsts.CM_ATTACH_FILE_BY_ID,
                parameters
            );

            var item = list.FirstOrDefault();
            if (item == null)
                throw new UserFriendlyException("Không tìm thấy tệp đính kèm hoặc tệp đã bị xóa.");

            item.PreviewUrl = $"/api/services/app/Attachment/PreviewFile?attachId={item.AttachId}";
            return item;
        }

        [AbpAuthorize]
        [HttpDelete]
        public async Task DeleteFileAsync(string attachId)
        {
            var fileInfo = await GetAttachmentByIdAsync(attachId);
            if (fileInfo == null) return;

            // 1. Xóa mềm bản ghi DB (Lưu ý: nếu SP CM_ATTACH_FILE_Del của bạn có thể xóa theo FileNameNew/PathNew,
            // sẽ tự động dọn sạch cả 2 dòng liên kết CUS_ID và EXM_ID)
            await DeleteAttachmentRecordInDbAsync(attachId);

            // 2. Xóa file vật lý trên MinIO
            try
            {
                string objectKey = ResolveMinioObjectKey(fileInfo);
                if (!string.IsNullOrWhiteSpace(objectKey))
                {
                    await _minioStorageService.DeleteFileAsync(objectKey);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn($"Không thể xóa object trên MinIO cho attachId={attachId}: {ex.Message}");
            }
        }

        [AbpAuthorize]
        [HttpGet]
        public async Task<FileStreamResult> PreviewFileAsync(string attachId)
        {
            if (string.IsNullOrWhiteSpace(attachId))
            {
                throw new UserFriendlyException("Mã tệp đính kèm không hợp lệ.");
            }

            var fileInfo = await GetAttachmentByIdAsync(attachId);
            if (fileInfo == null)
            {
                throw new UserFriendlyException("Không tìm thấy thông tin tệp đính kèm.");
            }

            string objectKey = ResolveMinioObjectKey(fileInfo);

            try
            {
                var stream = await _minioStorageService.GetFileStreamAsync(objectKey);
                string contentType = ResolveMimeType(fileInfo);
                return new FileStreamResult(stream, contentType);
            }
            catch (Minio.Exceptions.ObjectNotFoundException)
            {
                Logger.Warn($"MinIO ObjectNotFound: attachId={attachId}, objectKey={objectKey}");
                throw new UserFriendlyException("Tệp đính kèm không tồn tại trên máy chủ lưu trữ.");
            }
            catch (Minio.Exceptions.MinioException ex)
            {
                Logger.Error($"MinIO Error khi đọc attachId={attachId}, objectKey={objectKey}: {ex.Message}", ex);
                throw new UserFriendlyException("Không thể truy xuất tệp từ hệ thống lưu trữ.");
            }
        }

        [AbpAuthorize]
        [HttpGet]
        public async Task<FileStreamResult> DownloadFileAsync(string attachId)
        {
            var fileInfo = await GetAttachmentByIdAsync(attachId);
            string objectKey = ResolveMinioObjectKey(fileInfo);

            try
            {
                var stream = await _minioStorageService.GetFileStreamAsync(objectKey);
                string contentType = ResolveMimeType(fileInfo);

                return new FileStreamResult(stream, contentType)
                {
                    FileDownloadName = WebUtility.HtmlDecode(fileInfo.FileNameOld ?? "download")
                };
            }
            catch (Minio.Exceptions.ObjectNotFoundException)
            {
                throw new UserFriendlyException("Tệp đính kèm không tồn tại trên máy chủ lưu trữ.");
            }
        }

        private async Task<string> InsertAttachmentToDbAsync(
            string refId,
            string refType,
            string fullMinioPath,
            string fileNameOld,
            string fileNameNew,
            long fileSize,
            string fileType,
            string notes)
        {
            var parameters = new
            {
                p_TENANT_ID = AbpSession.TenantId,
                p_REF_ID = refId,
                p_REF_TYPE = refType,
                p_FILE_PATH = fullMinioPath,
                p_FILE_NAME_OLD = fileNameOld,
                p_FILE_NAME_NEW = fileNameNew,
                p_PATH_NEW = fullMinioPath,
                p_FILE_SIZE = fileSize,
                p_FILE_TYPE = fileType,
                p_NOTES = notes,
                p_CREATOR_USER_ID = AbpSession.UserId,
                p_IP_ADDRESS = GetClientIpAddress()
            };

            var dbResult = (await storeProcedureProvider.GetDataFromStoredProcedure<InsertResult>(
                CommonStoreProcedureConsts.CM_ATTACH_FILE_INS,
                parameters)).FirstOrDefault();

            if (dbResult == null || dbResult.Result != "0")
            {
                throw new Exception(dbResult?.ErrorDesc ?? "Lỗi lưu trữ thông tin tệp tin vào cơ sở dữ liệu.");
            }

            return dbResult.Id;
        }

        private async Task DeleteAttachmentRecordInDbAsync(string attachId)
        {
            await storeProcedureProvider.GetDataFromStoredProcedure<InsertResult>(
                CommonStoreProcedureConsts.CM_ATTACH_FILE_DEL,
                new
                {
                    p_ATTACH_ID = attachId,
                    p_TENANT_ID = AbpSession.TenantId,
                    p_USER_ID = AbpSession.UserId,
                    p_IP_ADDRESS = GetClientIpAddress()
                });
        }

        #endregion

        #region SECURITY & VALIDATION HELPERS (CHỐNG RCE, PATH TRAVERSAL, XSS)

        private string ResolveFolderCategory(string refType)
        {
            return refType?.ToUpperInvariant() switch
            {
                "XRAY" => "xray",
                "LAB_TEST" => "lab-tests",
                _ => "attachments"
            };
        }

        private string BuildSafeMinioTempPath(string fileToken, string originalFileName)
        {
            if (!Guid.TryParseExact(fileToken, "N", out _))
                throw new UserFriendlyException("Mã định danh tệp tin tạm không hợp lệ.");

            string safeName = Path.GetFileName(originalFileName ?? string.Empty);
            string extension = Path.GetExtension(safeName)?.ToLowerInvariant();

            if (string.IsNullOrEmpty(extension) || !PermittedExtensions.Contains(extension))
                throw new UserFriendlyException("Phần mở rộng tệp tin không hợp lệ.");

            string tenantSegment = AbpSession.TenantId.HasValue
                ? $"tenants/{AbpSession.TenantId.Value}"
                : "tenants/system";

            return $"/{_minioStorageService.BucketName}/{tenantSegment}/temp/{fileToken}{extension}";
        }

        private void ValidateMinioOfficialPath(string objectPath, string bucketName, int? currentTenantId)
        {
            if (string.IsNullOrWhiteSpace(objectPath))
                throw new UserFriendlyException("Đường dẫn lưu trữ trống.");

            if (objectPath.Contains("..") || objectPath.Contains("\\") || objectPath.Contains("\0"))
                throw new AbpAuthorizationException("Đường dẫn đối tượng chứa ký tự không hợp lệ.");

            string tenantSegment = currentTenantId.HasValue ? currentTenantId.Value.ToString() : "system";
            string pattern = $@"^/{Regex.Escape(bucketName)}/tenants/{Regex.Escape(tenantSegment)}/(xray|lab-tests|attachments)/\d{{4}}/\d{{2}}/[a-f0-9\-]{{36}}\.(jpg|jpeg|png|pdf|dcm|zip)$";

            if (!Regex.IsMatch(objectPath, pattern, RegexOptions.IgnoreCase))
            {
                throw new AbpAuthorizationException("Đường dẫn tệp tin không hợp lệ hoặc không thuộc quyền quản lý của phòng khám.");
            }
        }

        private bool IsValidHeaderSignature(byte[] header, string extension)
        {
            if (header == null || header.Length < 4) return false;

            switch (extension.ToLowerInvariant())
            {
                case ".jpg":
                case ".jpeg":
                    return header.Length >= 3 &&
                           header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

                case ".png":
                    return header.Length >= 8 &&
                           header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                           header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;

                case ".pdf":
                    return header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46;

                case ".zip":
                    return header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04;

                case ".dcm":
                    return header.Length >= 132 &&
                           header[128] == 0x44 && header[129] == 0x49 && header[130] == 0x43 && header[131] == 0x4D;

                default:
                    return false;
            }
        }

        private string ResolveMimeType(AttachmentDto fileInfo)
        {
            if (!string.IsNullOrWhiteSpace(fileInfo.FileType) && fileInfo.FileType.Contains("/"))
            {
                return fileInfo.FileType;
            }

            string fileName = (fileInfo.FileNameNew ?? fileInfo.FileNameOld ?? string.Empty).ToLowerInvariant();
            if (fileName.EndsWith(".pdf")) return "application/pdf";
            if (fileName.EndsWith(".png")) return "image/png";
            if (fileName.EndsWith(".jpg") || fileName.EndsWith(".jpeg")) return "image/jpeg";
            if (fileName.EndsWith(".webp")) return "image/webp";
            if (fileName.EndsWith(".gif")) return "image/gif";

            return "application/octet-stream";
        }

        private string SanitizeDisplayFileName(string rawFileName)
        {
            string fileNameOnly = Path.GetFileName(rawFileName ?? "unknown_file");
            string cleaned = Regex.Replace(fileNameOnly, @"[<>""'&/\\]", "_");
            return WebUtility.HtmlEncode(cleaned);
        }

        private string ResolveMinioObjectKey(AttachmentDto fileInfo)
        {
            if (string.IsNullOrWhiteSpace(fileInfo?.PathNew))
            {
                throw new UserFriendlyException("Đường dẫn tệp tin không tồn tại.");
            }

            string key = fileInfo.PathNew.Replace('\\', '/').TrimStart('/');

            if (!string.IsNullOrWhiteSpace(_minioStorageService.BucketName))
            {
                string bucketPrefix = $"{_minioStorageService.BucketName.Trim('/')}/";
                if (key.StartsWith(bucketPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    key = key.Substring(bucketPrefix.Length);
                }
            }

            return key;
        }

        #endregion
    }
}