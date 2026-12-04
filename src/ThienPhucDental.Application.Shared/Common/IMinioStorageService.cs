using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace ThienPhucDental.Common
{
    public interface IMinioStorageService
    {
        // Thêm tham số tenantId để phân tách thư mục
        string BucketName { get; }
        Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, int? tenantId = null);
        Task<Stream> GetFileAsync(string fileName, int? tenantId);

        /// <summary>
        /// Đọc luồng dữ liệu (Stream) của file trên MinIO theo đường dẫn lưu trong DB để Backend proxy về client.
        /// </summary>
        Task<Stream> GetFileStreamAsync(string objectPath);

        /// <summary>
        /// Xóa file trên MinIO theo đường dẫn lưu trong DB.
        /// </summary>
        Task DeleteFileAsync(string objectPath);

        /// <summary>
        /// Tạo Presigned GET URL có thời hạn để xem/tải ảnh X-Quang hoặc PDF trên trình duyệt.
        /// </summary>
        Task<string> GetPresignedUrlAsync(
            string objectPath,
            string originalFileName = null,
            bool forceDownload = false,
            int expiryInSeconds = 3600);

        /// <summary>
        /// Cấp phép upload trực tiếp (Presigned PUT URL) cho file dung lượng lớn (> 10MB).
        /// </summary>
        Task<(string PresignedUrl, string FullObjectPath)> GetPresignedUploadUrlAsync(
            string relativePath,
            int expiryInSeconds = 900,
            int? tenantId = null);

        /// <summary>
        /// Xác thực file đã tồn tại trên MinIO và trả về dung lượng thực tế (bytes).
        /// </summary>
        Task<long> VerifyAndGetFileSizeAsync(string fullObjectPath);

        /// <summary>
        /// Chỉ tải một lượng byte đầu tiên của file trên MinIO để kiểm tra Magic Bytes.
        /// </summary>
        Task<byte[]> GetFileHeaderBytesAsync(string fullObjectPath, int byteCount = 256);

        /// <summary>
        /// Sao chép nội bộ object trực tiếp trên server MinIO (không tải stream qua Backend).
        /// </summary>
        Task<string> CopyFileAsync(string sourceFullPath, string destinationRelativePath, int? tenantId = null);
    }
}
