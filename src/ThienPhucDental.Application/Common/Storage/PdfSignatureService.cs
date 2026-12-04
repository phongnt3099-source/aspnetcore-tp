using Aspose.Words;
using Aspose.Words.Drawing;
using Aspose.Words.Fields;
using Aspose.Words.MailMerging;
using Aspose.Words.Saving;
using System;
using System.IO;
using System.Threading.Tasks;
using ThienPhucDental.Medical.Dto;

namespace ThienPhucDental.Common.Storage
{
    public class PdfSignatureService : ThienPhucDentalAppServiceBase,IPdfSignatureService
    {
        public Task<byte[]> GenerateSignedPdfAsync(
            MedSignedDocumentDto doc,
            string treatmentName,
            string risks,
            string address,
            string diagnosis)
        {
            // Chạy đồng bộ vì Aspose không hỗ trợ Async tự nhiên
            return Task.FromResult(GeneratePdf(doc, treatmentName, risks, address, diagnosis));
        }

        private byte[] GeneratePdf(
            MedSignedDocumentDto doc,
            string treatmentName,
            string risks,
            string address,
            string diagnosis)
        {
            // 1. Đường dẫn file Template (Đảm bảo file đã được copy vào thư mục bin)
            string templatePath = Path.Combine(AppContext.BaseDirectory, "TempStorage", "MedicalFilesTemp", "ConsentTemplate.docx");
            if (!File.Exists(templatePath))
                throw new FileNotFoundException($"Không tìm thấy file mẫu tại: {templatePath}");

            // 2. Load Template
            var asposeDoc = new Document(templatePath);

            var isSelfSigner = string.Equals(doc.SignerRelationship, "SELF", StringComparison.OrdinalIgnoreCase);

            var signerName = doc.SignerName.ToUpper() ?? "";
            var relationship = ToTitleCaseVietnamese(doc.SignerRelationship);

            var signerDisplay = isSelfSigner
                                ? signerName
                                : $"({relationship}) {signerName}";


            // 3. Chuẩn bị dữ liệu để điền (Khớp với các thẻ MergeField trong Word)
            var fieldNames = new string[]
            {
                "PatientName", "PatientDob", "PatientAddress",
                "Diagnosis", "TreatmentName", "Risks",
                "Day", "Month", "Year","SignerName"
            };

            var fieldValues = new object[]
            {
                doc.PatientName ?? "",
                doc.PatientDob?.Year.ToString() ?? "", // Chỉ lấy năm sinh
                address ?? "",
                diagnosis ?? "Chỉ định điều trị nha khoa",
                treatmentName ?? "",
                risks ?? "",
                doc.PatientSignedDt.Day.ToString("00"),
                doc.PatientSignedDt.Month.ToString("00"),
                doc.PatientSignedDt.Year.ToString(),
                signerDisplay
            };

            // 4. Thực hiện điền dữ liệu chữ
            asposeDoc.MailMerge.Execute(fieldNames, fieldValues);

            // 5. Xử lý chèn ảnh chữ ký (Visual Signature)
            if (!string.IsNullOrEmpty(doc.PatientSignatureData))
            {
                // Cắt bỏ prefix base64 nếu có (ví dụ: data:image/png;base64,...)
                string base64Data = doc.PatientSignatureData.Contains(",")
                    ? doc.PatientSignatureData.Substring(doc.PatientSignatureData.IndexOf(",") + 1)
                    : doc.PatientSignatureData;

                try
                {
                    byte[] signatureBytes = Convert.FromBase64String(base64Data);

                    // Đăng ký callback để chèn ảnh vào đúng vị trí
                    asposeDoc.MailMerge.FieldMergingCallback = new HandleMergeImageField();
                    asposeDoc.MailMerge.Execute(new string[] { "SignatureImage" }, new object[] { signatureBytes });
                }
                catch (FormatException ex)
                {
                    // Bỏ qua nếu chuỗi base64 không hợp lệ (tránh làm hỏng cả Job)
                     Logger.Error("Lỗi parse base64 ảnh chữ ký", ex);
                }
            }

            // 6. Niêm phong file (Metadata chống sửa đổi)
            asposeDoc.BuiltInDocumentProperties.Author = "ThienPhucDental System";
            asposeDoc.BuiltInDocumentProperties.Keywords = $"DOC_ID:{doc.Id}; SHA256:{doc.Sha256Hash}";
            asposeDoc.BuiltInDocumentProperties.Comments = "Tài liệu được niêm phong điện tử bởi Hệ thống Nha Khoa Thiện Phúc.";

            // 7. Xuất ra PDF
            using (var ms = new MemoryStream())
            {
                asposeDoc.Save(ms, SaveFormat.Pdf);
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Class phụ trợ để xử lý việc chèn ảnh (Byte array) vào thẻ MergeField
        /// </summary>
        private class HandleMergeImageField : IFieldMergingCallback
        {
            public void FieldMerging(FieldMergingArgs args)
            {
                if (args.FieldName == "SignatureImage" && args.FieldValue is byte[] imageBytes)
                {
                    DocumentBuilder builder = new DocumentBuilder(args.Document);
                    builder.MoveToMergeField(args.FieldName);
                    builder.InsertImage(imageBytes, 110, 45);
                }
            }

            public void ImageFieldMerging(ImageFieldMergingArgs args)
            {
                if (args.FieldName == "SignatureImage" && args.FieldValue is byte[] imageBytes)
                {
                    var builder = new DocumentBuilder(args.Document);
                    builder.MoveToMergeField(args.FieldName);

                    // Chèn ảnh với chiều rộng tự động (-1) và chiều cao cố định 45pt (~1.6 cm)
                    // Giúp chữ ký vừa vặn, không bao giờ đẩy tên khách hàng sang trang 2
                    builder.InsertImage(imageBytes, RelativeHorizontalPosition.Character, 0,
                        RelativeVerticalPosition.Line, 0, -1, 45, WrapType.Inline);
                }
            }
        }
        static string ToTitleCaseVietnamese(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "";
            var s = input.Trim().ToLowerInvariant();
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
