using Abp.Application.Services;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Common.Dto;

namespace ThienPhucDental.Common
{
    public interface IAttachmentAppService : IApplicationService
    {
        Task<UploadTempOutput> UploadTempFileAsync(IFormFile file);
        Task<List<string>> ConfirmUploadAsync(ConfirmUploadInput input);
        Task<RequestDirectUploadOutput> RequestDirectUploadAsync(RequestDirectUploadInput input);
        Task<List<string>> ConfirmDirectUploadAsync(ConfirmDirectUploadInput input);
        Task<List<AttachmentDto>> GetFilesAsync(string refId, string refType);
        Task LinkAttachmentsToExaminationAsync(LinkAttachmentsInput input);
        Task<AttachmentDto> GetAttachmentByIdAsync(string attachId);
        Task DeleteFileAsync(string attachId);
    }
}
