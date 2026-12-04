using Abp.Runtime.Session;
using Microsoft.Extensions.Configuration;
using Minio;
using Minio.DataModel.Args;
using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Abp.UI;
using Abp.Authorization;
using System.Text.RegularExpressions;
using System.Collections.Generic;

namespace ThienPhucDental.Common.Storage
{
    [AbpAuthorize]
    public class MinioStorageService : IMinioStorageService
    {
        private readonly IMinioClient _minioClient;
        private readonly string _bucketName;
        private readonly IAbpSession _abpSession;
        public ILogger Logger { get; set; }

        public string BucketName => _bucketName;

        public MinioStorageService(IConfiguration configuration, IAbpSession abpSession, ILogger<MinioStorageService> logger)
        {
            _abpSession = abpSession;
            Logger = logger;

            // Đọc cấu hình
            var minioConfig = configuration.GetSection("MinioSettings");
            _bucketName = minioConfig["BucketName"];
            var endpoint = minioConfig["Endpoint"];

            // FALLBACK: Nếu IConfiguration bị null (do Hangfire không load), đọc trực tiếp từ file appsettings
            if (string.IsNullOrEmpty(endpoint))
            {
                var builder = new ConfigurationBuilder()
                    .SetBasePath(AppContext.BaseDirectory)
                    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                var config = builder.Build();
                minioConfig = config.GetSection("MinioSettings");
                _bucketName = minioConfig["BucketName"];
                endpoint = minioConfig["Endpoint"];
            }

            if (string.IsNullOrEmpty(endpoint))
            {
                throw new Exception("LỖI: Không tìm thấy MinioSettings:Endpoint trong appsettings.json");
            }

            _minioClient = new MinioClient()
                .WithEndpoint(endpoint)
                .WithCredentials(minioConfig["AccessKey"], minioConfig["SecretKey"])
                .WithSSL(bool.Parse(minioConfig["UseSSL"] ?? "false"))
                .Build();
        }
        public async Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, int? tenantId = null)
        {
            // Sử dụng tenantId truyền vào, nếu null thì lấy từ AbpSession
            int? currentTenantId = tenantId ?? _abpSession.TenantId;
            string tenantPrefix = currentTenantId.HasValue
                    ? $"tenants/{currentTenantId.Value}"
                    : "tenants/system";

            // Đường dẫn object trên MinIO: tenants/1/consents/2023/11/DOC001.pdf
            string objectName = $"{tenantPrefix}/{fileName}";

            // 1. Kiểm tra bucket tồn tại chưa, nếu chưa thì tạo mới
            bool found = await _minioClient.BucketExistsAsync(new BucketExistsArgs().WithBucket(_bucketName));
            if (!found)
            {
                await _minioClient.MakeBucketAsync(new MakeBucketArgs().WithBucket(_bucketName));
            }

            // 2. Upload file
            await _minioClient.PutObjectAsync(new PutObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(objectName)
                .WithStreamData(fileStream)
                .WithObjectSize(fileStream.Length)
                .WithContentType(contentType));

            // 3. Trả về đường dẫn để lưu vào DB (Bao gồm cả prefix tenant)
            return $"/{_bucketName}/{objectName}";
        }

        public async Task<Stream> GetFileAsync(string fileName, int? tenantId = null)
        {
            int? currentTenantId = tenantId ?? _abpSession.TenantId;

            var memoryStream = new MemoryStream();
            try
            {
                await _minioClient.GetObjectAsync(new GetObjectArgs()
                    .WithBucket(_bucketName)
                    .WithObject(fileName)
                    .WithCallbackStream(stream =>
                    {
                        stream.CopyTo(memoryStream);
                    }));

                memoryStream.Position = 0;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Lỗi khi tải file từ MinIO. Bucket: {Bucket}, FileName: {FileName}",_bucketName, fileName);
                throw;
            }

            memoryStream.Position = 0;
            return memoryStream;
        }

        public async Task DeleteFileAsync(string objectPath)
        {
            if (string.IsNullOrWhiteSpace(objectPath)) return;

            string objectName = NormalizeObjectName(objectPath);

            try
            {
                await _minioClient.RemoveObjectAsync(new RemoveObjectArgs()
                    .WithBucket(_bucketName)
                    .WithObject(objectName));
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Lỗi khi xóa file trên MinIO. Bucket: {Bucket}, Object: {Object}", _bucketName, objectName);
                throw;
            }
        }

        public async Task<string> GetPresignedUrlAsync(string objectPath,string originalFileName = null,bool forceDownload = false,int expiryInSeconds = 3600)
        {
            string objectName = NormalizeObjectName(objectPath);

            string rawName = string.IsNullOrWhiteSpace(originalFileName)
                ? Path.GetFileName(objectName)
                : Path.GetFileName(originalFileName);
            string safeDownloadName = Regex.Replace(rawName, @"[^\w\.\-\s]", "_");
            string dispositionType = forceDownload ? "attachment" : "inline";

            var reqParams = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "response-content-disposition", $"{dispositionType}; filename=\"{safeDownloadName}\"" }
            };

            return await _minioClient.PresignedGetObjectAsync(new PresignedGetObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(objectName)
                .WithExpiry(expiryInSeconds)
                .WithHeaders(reqParams));
        }

        public async Task<(string PresignedUrl, string FullObjectPath)> GetPresignedUploadUrlAsync(
            string relativePath,
            int expiryInSeconds = 900,
            int? tenantId = null)
        {
            int? currentTenantId = tenantId ?? _abpSession.TenantId;
            string tenantPrefix = currentTenantId.HasValue
                ? $"tenants/{currentTenantId.Value}"
                : "tenants/system";

            string objectName = $"{tenantPrefix}/{relativePath.TrimStart('/')}";

            await EnsureBucketExistsAsync();

            string presignedUrl = await _minioClient.PresignedPutObjectAsync(new PresignedPutObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(objectName)
                .WithExpiry(expiryInSeconds));

            string fullObjectPath = $"/{_bucketName}/{objectName}";
            return (presignedUrl, fullObjectPath);
        }

        public async Task<long> VerifyAndGetFileSizeAsync(string fullObjectPath)
        {
            string objectName = NormalizeObjectName(fullObjectPath);

            try
            {
                var objectStat = await _minioClient.StatObjectAsync(new StatObjectArgs()
                    .WithBucket(_bucketName)
                    .WithObject(objectName));

                return objectStat.Size;
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Không tìm thấy file trên MinIO khi xác nhận: {Object}", objectName);
                throw new UserFriendlyException("Tệp tin chưa được tải lên hệ thống lưu trữ hoặc phiên tải lên đã hết hạn.");
            }
        }

        public async Task<byte[]> GetFileHeaderBytesAsync(string fullObjectPath, int byteCount = 256)
        {
            string objectName = NormalizeObjectName(fullObjectPath);

            using var memoryStream = new MemoryStream();
            try
            {
                await _minioClient.GetObjectAsync(new GetObjectArgs()
                    .WithBucket(_bucketName)
                    .WithObject(objectName)
                    .WithOffsetAndLength(0, byteCount)
                    .WithCallbackStream(stream =>
                    {
                        stream.CopyTo(memoryStream);
                    }));

                return memoryStream.ToArray();
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Lỗi khi đọc header bytes từ MinIO. Bucket: {Bucket}, Object: {Object}", _bucketName, objectName);
                throw;
            }
        }

        public async Task<Stream> GetFileStreamAsync(string objectPath)
        {
            if (string.IsNullOrWhiteSpace(objectPath))
            {
                throw new ArgumentException("Đường dẫn tệp trên MinIO không được để trống.", nameof(objectPath));
            }

            string normalizedKey = objectPath.TrimStart('/');

            // Cắt bỏ tên bucket nếu objectPath truyền vào đang dính kèm tên bucket ở đầu
            string bucketPrefix = $"{_bucketName}/";
            if (normalizedKey.StartsWith(bucketPrefix, StringComparison.OrdinalIgnoreCase))
            {
                normalizedKey = normalizedKey.Substring(bucketPrefix.Length);
            }

            var memoryStream = new MemoryStream();

            var getObjectArgs = new GetObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(normalizedKey)
                .WithCallbackStream(async (stream, cancellationToken) =>
                {
                    await stream.CopyToAsync(memoryStream, cancellationToken);
                });

            await _minioClient.GetObjectAsync(getObjectArgs);
            memoryStream.Position = 0;
            return memoryStream;
        }

        public async Task<string> CopyFileAsync(string sourceFullPath, string destinationRelativePath, int? tenantId = null)
        {
            int? currentTenantId = tenantId ?? _abpSession.TenantId;
            string tenantPrefix = currentTenantId.HasValue
                ? $"tenants/{currentTenantId.Value}"
                : "tenants/system";

            string sourceObjectName = NormalizeObjectName(sourceFullPath);
            string cleanDestRelativePath = NormalizeObjectName(destinationRelativePath);
            string destObjectName = $"{tenantPrefix}/{cleanDestRelativePath}";

            await EnsureBucketExistsAsync();

            var copySourceArgs = new CopySourceObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(sourceObjectName);

            await _minioClient.CopyObjectAsync(new CopyObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(destObjectName)
                .WithCopyObjectSource(copySourceArgs));

            return $"/{_bucketName}/{destObjectName}";
        }

        #region Private Helpers

        private async Task EnsureBucketExistsAsync()
        {
            bool found = await _minioClient.BucketExistsAsync(new BucketExistsArgs().WithBucket(_bucketName));
            if (!found)
            {
                await _minioClient.MakeBucketAsync(new MakeBucketArgs().WithBucket(_bucketName));
            }
        }

        /// <summary>
        /// Chuẩn hóa đường dẫn lưu trong DB ("/bucket-name/tenants/1/...") về object key chuẩn của MinIO ("tenants/1/...").
        /// </summary>
        private string NormalizeObjectName(string fullOrRelativePath)
        {
            if (string.IsNullOrWhiteSpace(fullOrRelativePath)) return string.Empty;

            // Chặn ký tự Path Traversal và Null Byte
            if (fullOrRelativePath.Contains("..") || fullOrRelativePath.Contains("\\") || fullOrRelativePath.Contains("\0"))
            {
                throw new AbpAuthorizationException("Đường dẫn đối tượng không hợp lệ.");
            }

            string prefix = $"/{_bucketName}/";
            if (fullOrRelativePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return fullOrRelativePath.Substring(prefix.Length);
            }

            string prefixNoLeadingSlash = $"{_bucketName}/";
            if (fullOrRelativePath.StartsWith(prefixNoLeadingSlash, StringComparison.OrdinalIgnoreCase))
            {
                return fullOrRelativePath.Substring(prefixNoLeadingSlash.Length);
            }

            return fullOrRelativePath.TrimStart('/');
        }

        #endregion
    }
}
