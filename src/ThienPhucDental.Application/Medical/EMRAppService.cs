using Abp.Application.Services.Dto;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Common.Dto;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.Medical.Dto;
using Twilio.TwiML.Voice;

namespace ThienPhucDental.Medical
{
    public class EMRAppService: ThienPhucDentalAppServiceBase, IEMRAppService
    {
        public async Task<PagedResultDto<MED_RECORD_DRAFT_ENTITY>> MED_RECORD_DRAFT_Search(MED_RECORD_DRAFT_ENTITY input)
        {
            var result = await storeProcedureProvider.GetPagingData<MED_RECORD_DRAFT_ENTITY>(CommonStoreProcedureConsts.MED_RECORD_DRAFT_SEARCH, input);
            return result;
        }

        public async Task<EncounterDetailDto> MED_RECORD_DRAFT_GetById(string Id)
        {
            var result = new EncounterDetailDto();

            await storeProcedureProvider.ProcessMultiResultFromStoredProcedureAsync(
                CommonStoreProcedureConsts.MED_RECORD_DRAFT_BYID,
                new { P_RECORD_ID = Id },
                async (reader) =>
                {
                    result.Customer = await reader.ReadFirstOrDefaultAsync<CM_CUSTOMER_ENTITY>();

                    result.Examination = await reader.ReadFirstOrDefaultAsync<MED_RECORD_DRAFT_ENTITY>();

                    var details = await reader.ReadAsync<MED_RECORD_DETAIL_ENTITY>();
                    result.RecordDetails = details.ToList();
                }
            );
            return result;
        }
    }
}
