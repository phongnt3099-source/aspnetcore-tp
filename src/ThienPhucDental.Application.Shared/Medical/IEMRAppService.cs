using Abp.Application.Services;
using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Medical.Dto;

namespace ThienPhucDental.Medical
{
    public interface IEMRAppService: IApplicationService
    {
        Task<PagedResultDto<MED_RECORD_DRAFT_ENTITY>> MED_RECORD_DRAFT_Search(MED_RECORD_DRAFT_ENTITY input);
        Task<EncounterDetailDto> MED_RECORD_DRAFT_GetById(string Id);
    }
}
