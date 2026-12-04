using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ThienPhucDental.Common.Dto
{
    #region Luồng 1: Upload trung gian qua Backend (<= 10MB)

    public class UploadTempOutput
    {
        public string FileToken { get; set; }
        public string FileName { get; set; }
        public long FileSize { get; set; }
    }

    public class PendingFileInput
    {
        [Required]
        public string FileToken { get; set; }

        [Required]
        public string OriginalFileName { get; set; }

        public string ContentType { get; set; }
    }

    public class ConfirmUploadInput
    {
        public string RefId { get; set; }
        public string ExmId { get; set; } // Thêm: nếu có sẽ tự động tạo thêm 1 bản ghi liên kết với EXM_ID
        public string RefType { get; set; }
        public string Note { get; set; }
        public List<PendingFileInput> Files { get; set; }
    }

    #endregion

    #region Luồng 2: Cấp phép Upload trực tiếp lên MinIO (> 10MB)

    public class RequestDirectUploadInput
    {
        [Required]
        public string OriginalFileName { get; set; }

        public string ContentType { get; set; }

        [Range(1, 200 * 1024 * 1024)]
        public long FileSize { get; set; }

        [Required]
        public string RefType { get; set; } // "XRAY" hoặc "LAB_TEST"
    }

    public class RequestDirectUploadOutput
    {
        /// <summary>
        /// Presigned PUT URL để trình duyệt tải thẳng file lên MinIO.
        /// </summary>
        public string UploadUrl { get; set; }

        /// <summary>
        /// Đường dẫn object đầy đủ trên MinIO dùng để xác nhận lưu DB.
        /// </summary>
        public string ObjectPath { get; set; }

        /// <summary>
        /// Tên file GUID đã được Backend định danh an toàn.
        /// </summary>
        public string SecureFileName { get; set; }
    }

    public class DirectUploadedFileItem
    {
        [Required]
        public string OriginalFileName { get; set; }

        [Required]
        public string SecureFileName { get; set; }

        [Required]
        public string ObjectPath { get; set; }

        public string ContentType { get; set; }
    }

    public class ConfirmDirectUploadInput
    {
        public string RefId { get; set; }
        public string ExmId { get; set; } // Thêm: nếu có sẽ tự động tạo thêm 1 bản ghi liên kết với EXM_ID
        public string RefType { get; set; }
        public string Note { get; set; }
        public List<DirectUploadedFileItem> Files { get; set; }
    }

    #endregion

    #region DTO hiển thị danh sách tệp đính kèm

    public class AttachmentDto
    {
        public string AttachId { get; set; }
        public string RefId { get; set; }
        public string RefType { get; set; }
        public string FileNameOld { get; set; }
        public string FileNameNew { get; set; }
        public string PathNew { get; set; }
        public long FileSize { get; set; }
        public string FileType { get; set; }
        public string Notes { get; set; }
        public string CreateDt { get; set; }
        public int? TenantId { get; set; }

        /// <summary>
        /// Presigned GET URL tạm thời từ MinIO để xem trước ảnh X-Quang/PDF hoặc tải về.
        /// </summary>
        public string PreviewUrl { get; set; }
    }

    #endregion

    public class LinkAttachmentsInput
    {
        public string ExmId { get; set; }
        public string RefType { get; set; }
        public List<string> AttachIds { get; set; }
    }

    public class UpdateAttachmentNoteInput
    {
        public string AttachId { get; set; }
        public string Notes { get; set; }
    }
}