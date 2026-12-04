using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace ThienPhucDental.Medical.Dto
{
    public class MedSignedDocumentDto : EntityDto<string>
    {
        [Column("DOC_ID")]
        public string DocId
        {
            get => Id;
            set => Id = value;
        }


        [Column("EXM_ID")]
        public string ExmId { get; set; }

        [Column("TENANT_ID")]
        public int? TenantId { get; set; }


        [Column("TD_ID")]
        public Guid? TreatmentDetailId { get; set; }

        [Column("TREATMENT_NAME")]
        public string TreatmentName { get; set; }

        [Column("PATIENT_ID")]
        public string PatientId { get; set; }

        [Column("PATIENT_NAME")]
        public string PatientName { get; set; }

        [Column("PATIENT_PHONE")]
        public string PatientPhone { get; set; }

        [Column("PATIENT_CCCD")]
        public string PatientCccd { get; set; }

        [Column("PATIENT_DOB")]
        public DateTime? PatientDob { get; set; }

        [Column("PATIENT_GENDER")]
        public string PatientGender { get; set; }

        [Column("PATIENT_ADDRESS")]
        public string PatientAddress { get; set; }

        [Column("DOCTOR_ID")]
        public string DoctorId { get; set; }

        [Column("DOCTOR_NAME")]
        public string DoctorName { get; set; }

        [Column("DOC_TYPE")]
        public string DocType { get; set; }

        [Column("EXM_DIAGNOSIS")]
        public string Diagnosis { get; set; }

        [Column("DOC_TITLE")]
        public string DocTitle { get; set; }

        [Column("RELEVANT_TEETH")]
        public string RelevantTeeth { get; set; }

        [Column("DOCUMENT_CONTENT")]
        public string DocumentContent { get; set; }

        [Column("PATIENT_SIGNATURE_DATA")]
        public string PatientSignatureData { get; set; }

        [Column("PATIENT_SIGNED_DT")]
        public DateTime PatientSignedDt { get; set; }

        [Column("SIGNER_NAME")]
        public string SignerName { get; set; }

        [Column("SIGNER_RELATIONSHIP")]
        public string SignerRelationship { get; set; }

        [Column("SIGNER_CCCD")]
        public string SignerCccd { get; set; }

        [Column("SIGNER_PHONE")]
        public string SignerPhone { get; set; }

        [Column("SIGNER_IP")]
        public string SignerIp { get; set; }

        [Column("IS_DOCTOR_VERIFIED")]
        public bool IsDoctorVerified { get; set; }

        [Column("DOCTOR_SIGNED_DT")]
        public DateTime? DoctorSignedDt { get; set; }

        [Column("DOCTOR_SIGNATURE_DATA")]
        public string DoctorSignatureData { get; set; }

        [Column("SHA256_HASH")]
        public string Sha256Hash { get; set; }

        [Column("STORAGE_PATH")]
        public string StoragePath { get; set; }

        [Column("DOC_STATUS")]
        public string DocStatus { get; set; }

        [Column("CREATE_DT")]
        public DateTime CreateDt { get; set; }

        [Column("MAKER_ID")]
        public string MakerId { get; set; }

        [Column("ENC_SIGNATURE")]
        public string EncSignature { get; set; }

        [Column("SIG_IV")]
        public string SigIV { get; set; }

        [Column("SIG_TAG")]
        public string SigTag { get; set; }

        [Column("SIG_WDEK")]
        public string SigWdek { get; set; }

        [Column("Result")]
        public string Result { get; set; }

        [Column("ErrorDesc")]
        public string ErrorDesc { get; set; }
    }

    public class ProcedureDetailSignItem
    {
        [Required]
        public Guid TreatmentDetailId { get; set; }
        public string ProcedureName { get; set; }
        public string RelevantTeeth { get; set; }
        public string DocumentContent { get; set; } // Nội dung điều khoản + nguy cơ riêng của thủ thuật này
    }

    public class SaveSignedDocumentBatchInput
    {
        [Required]
        public string ExmId { get; set; }

        [Required]
        public string PatientId { get; set; }

        public string DoctorId { get; set; }

        [Required]
        public string PatientSignatureData { get; set; }

        [Required]
        public string SignerName { get; set; }

        public string SignerRelationship { get; set; } = "SELF";
        public string SignerCccd { get; set; }
        public string SignerPhone { get; set; }
        public string SignerIp { get; set; }
        public bool IsDoctorVerified { get; set; } = true;

        [Required]
        [MinLength(1, ErrorMessage = "Phải chọn ít nhất một thủ thuật để ký cam kết.")]
        public List<ProcedureDetailSignItem> Items { get; set; }
    }

    public class SignedDocumentBatchResultDto
    {
        public Guid TD_ID { get; set; }
        public string DocId { get; set; }
        public string Result { get; set; }
        public string ErrorDesc { get; set; }
    }

    /// <summary>
    /// DTO hứng kết quả chuẩn (Result/ErrorDesc) từ Stored Procedure
    /// </summary>
    public class SpExecuteResultDto
    {
        public string Result { get; set; }
        public string DOC_ID { get; set; }
        public string ErrorDesc { get; set; }
    }
    public class PdfJobArgs
    {
        public string DocId { get; set; }
        public long? UserId { get; set; }
        public int? TenantId { get; set; }
    }

    public class FileDownloadDto
    {
        public string FileName { get; set; }
        public byte[] FileBytes { get; set; }
    }

    public class QrQuickSignSessionDto
    {
        public QrQuickSignSessionDto() { }

        public string SessionId { get; set; }
        public string PinCode { get; set; }
        public int? TenantId { get; set; } // Hỗ trợ cả null (Single-tenant) lẫn Multi-tenant
        public string ExmId { get; set; }
        public string PatientId { get; set; }
        public string DoctorId { get; set; }
        public string ConsentPayloadJson { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }

        public bool IsSigned { get; set; }
        public bool IsRefused { get; set; }
        public string RefusalReason { get; set; }
        public string SignatureImage { get; set; }
        public string SignerName { get; set; }
        public string SignerRelationship { get; set; }
        public string SignerCccd { get; set; }
        public string SignerPhone { get; set; }
        public DateTime? SignedAt { get; set; }
    }

    public class CreateQrSignSessionInput
    {
        public string ExmId { get; set; }
        public string PatientId { get; set; }
        public string DoctorId { get; set; }
        public string ConsentPayloadJson { get; set; }
    }

    public class CreateQrSignSessionOutput
    {
        public string SessionId { get; set; }
        public string PinCode { get; set; }
        public int ExpireSeconds { get; set; }
    }

    public class QrQuickSignSessionPublicOutput
    {
        public string SessionId { get; set; }
        public string ExmId { get; set; }
        public string PatientId { get; set; }
        public string DoctorId { get; set; }
        public string ConsentPayloadJson { get; set; }
        public int RemainingSeconds { get; set; }
    }

    public class SubmitQrSignatureInput
    {
        [Required]
        public string SessionId { get; set; }
        public string PinCode { get; set; }
        public bool IsRefused { get; set; }
        public string RefusalReason { get; set; }
        public string SignatureImage { get; set; }
        public string SignerName { get; set; }
        public string SignerRelationship { get; set; }
        public string SignerCccd { get; set; }
        public string SignerPhone { get; set; }
    }

    public class QrSignStatusOutput
    {
        public string SessionId { get; set; }
        public bool IsSigned { get; set; }
        public bool IsRefused { get; set; }
        public string RefusalReason { get; set; }
        public bool IsExpired { get; set; }
        public string SignatureImage { get; set; }
        public string SignerName { get; set; }
        public string SignerRelationship { get; set; }
        public string SignerCccd { get; set; }
        public string SignerPhone { get; set; }
        public DateTime? SignedAt { get; set; }
    }
}
