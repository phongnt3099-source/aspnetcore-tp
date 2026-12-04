using Abp.Application.Services;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Medical.Dto;


namespace ThienPhucDental.Medical
{
    public interface IMedConsentAppService : IApplicationService
    {
        Task<List<ProcedureRiskDto>> GetConsentRisksAsync(GetConsentDataInput input);

        Task<List<SignedDocumentBatchResultDto>> SaveSignedDocumentBatchAsync(SaveSignedDocumentBatchInput input);

        Task<MedSignedDocumentDto> GetSignedDocumentByIdAsync(string docId);

        Task<FileDownloadDto> DownloadConsentPdfAsync(string docId);

        Task<CreateQrSignSessionOutput> CreateQrSignSession(CreateQrSignSessionInput input);

        Task<QrQuickSignSessionPublicOutput> GetQrSignSession(string sessionId, string pinCode);

        Task<bool> SubmitQrSignature(SubmitQrSignatureInput input);

        Task<QrSignStatusOutput> GetQrSignStatus(string sessionId);

        Task InvalidateQrSignSession(string sessionId);
    }
}
