using Abp.Application.Services.Dto;
using Abp.Auditing;
using Abp.Authorization;
using AutoMapper.Internal.Mappers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using ThienPhucDental.Authorization;
using ThienPhucDental.Common.Dto;
using ThienPhucDental.CoreModule.Consts;
using ThienPhucDental.CoreModule.Utils;
using ThienPhucDental.Medical.Dto;
using System.Text.Json;

namespace ThienPhucDental.Medical
{
    [AbpAuthorize]
    public class ExaminationAppService: ThienPhucDentalAppServiceBase,IExaminationAppService
    {
        public async Task<MED_EXAMINATION_ENTITY> MED_EXAMINATION_GetById(string Id)
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                return null;
            }

            MED_EXAMINATION_ENTITY examination = null;

            await storeProcedureProvider.ProcessMultiResultFromStoredProcedureAsync(
                CommonStoreProcedureConsts.MED_EXAMINATION_BYID_MULTI,
                new { p_EXM_ID = Id.Trim() },
                async (reader) =>
                {
                    // 1. Đọc Result Set 1: Thông tin ca khám
                    examination = await reader.ReadFirstOrDefaultAsync<MED_EXAMINATION_ENTITY>();

                    if (examination != null)
                    {
                        // 2. Đọc Result Set 2: Chi tiết dịch vụ kèm trạng thái cam kết
                        var details = await reader.ReadAsync<MED_TREATMENT_DETAIL_ENTITY>();
                        examination.TreatmentDetails = details.ToList();

                        // 3. Đọc Result Set 3: Kế hoạch & diễn tiến điều trị theo thời điểm
                        var plans = await reader.ReadAsync<MED_TREATMENT_PLAN_LOG_ENTITY>();
                        examination.TreatmentPlans = plans.ToList();
                    }
                }
            );

            return examination;
        }

        [AbpAuthorize(AppPermissions.Pages_Medical_Examination)]
        public async Task<PagedResultDto<MED_EXAMINATION_ENTITY>> MED_EXAMINATION_Search(MED_EXAMINATION_ENTITY input)
        {
            var result = await storeProcedureProvider.GetPagingData<MED_EXAMINATION_ENTITY>(CommonStoreProcedureConsts.MED_EXAMINATION_SEARCH, input);
            
            if (result == null)
            {
                return null;
            }
            return result;
        }

        public async Task<ExaminationStatusCountDto> MED_EXAMINATION_CountStatus(MED_EXAMINATION_ENTITY input)
        {
            var result = (await storeProcedureProvider.GetDataFromStoredProcedure<ExaminationStatusCountDto>(CommonStoreProcedureConsts.MED_EXAMINATION_COUNTSTATUS, input)).FirstOrDefault();

            return result;
        }

        public async Task<List<ExaminationTimelineDto>> MED_EXAMINATION_Timeline(string id)
        {
            var result = (await storeProcedureProvider.GetDataFromStoredProcedure<ExaminationTimelineDto>(CommonStoreProcedureConsts.MED_EXAMINATION_TIMELINE, new
            {
                P_PATIENT_ID = id
            })).ToList();

            return result;
        }

        [AbpAuthorize(AppPermissions.Pages_Medical_Examination_Create)]
        public async Task<InsertResult> MED_EXAMINATION_Ins(MED_EXAMINATION_ENTITY input)
        {
            string treatmentDetailsJson = input.TreatmentDetails != null && input.TreatmentDetails.Any()
                    ? JsonSerializer.Serialize(input.TreatmentDetails)
                    : null;
            string treatmentPlansJson = input.TreatmentPlans != null && input.TreatmentPlans.Any()
            ? JsonSerializer.Serialize(input.TreatmentPlans)
            : null;
            var parameters = new
            {
                P_EXM_PATIENT_ID = input.EXM_PATIENT_ID,
                P_EXM_DOCTOR_ID = input.EXM_DOCTOR_ID,
                P_EXM_CHIEF_COMPLAINT = input.EXM_CHIEF_COMPLAINT,
                P_EXM_CLINICAL_SIGNS = input.EXM_CLINICAL_SIGNS,
                P_EXM_DIAGNOSIS = input.EXM_DIAGNOSIS,
                P_EXM_PULSE = input.EXM_PULSE,
                P_EXM_BLOOD_PRESSURE = input.EXM_BLOOD_PRESSURE,
                P_EXM_NOTE = input.EXM_NOTE,
                P_EXM_STATUS = input.EXM_STATUS,
                P_EXM_TOTAL_DISCOUNT = input.EXM_TOTAL_DISCOUNT,
                P_EXM_DATE = input.EXM_DATE,
                P_EXM_FINAL_AMOUNT = input.EXM_FINAL_AMOUNT,
                P_EXM_SUB_TOTAL = input.EXM_SUB_TOTAL,
                P_EXM_TOTAL_RAW = input.EXM_TOTAL_RAW,
                P_MAKER_ID = input.MAKER_ID,
                P_CHANGE_REASON = input.CHANGE_REASON,
                P_IP_ADDRESS = ClientInfoProvider?.ClientIpAddress,
                P_TENANT_ID = AbpSession.TenantId,
                P_TreatmentDetailsJson = treatmentDetailsJson,
                P_TreatmentPlansJson = treatmentPlansJson
            };
            var result = (await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(CommonStoreProcedureConsts.MED_EXAMINATION_INS, parameters)).FirstOrDefault();
            return result;
        }

        [AbpAuthorize(AppPermissions.Pages_Medical_Examination_Update)]
        public async Task<InsertResult> MED_EXAMINATION_Upd(MED_EXAMINATION_ENTITY input)
        {
            string treatmentDetailsJson = input.TreatmentDetails != null && input.TreatmentDetails.Any()
                    ? JsonSerializer.Serialize(input.TreatmentDetails)
                    : null;
            var parameters = new
            {
                P_EXM_ID = input.EXM_ID,
                P_EXM_PATIENT_ID = input.EXM_PATIENT_ID,
                P_EXM_DOCTOR_ID = input.EXM_DOCTOR_ID,
                P_EXM_CHIEF_COMPLAINT = input.EXM_CHIEF_COMPLAINT,
                P_EXM_CLINICAL_SIGNS = input.EXM_CLINICAL_SIGNS,
                P_EXM_DIAGNOSIS = input.EXM_DIAGNOSIS,
                P_EXM_PULSE = input.EXM_PULSE,
                P_EXM_BLOOD_PRESSURE = input.EXM_BLOOD_PRESSURE,
                P_EXM_NOTE = input.EXM_NOTE,
                P_EXM_STATUS = input.EXM_STATUS,
                P_EXM_TOTAL_DISCOUNT = input.EXM_TOTAL_DISCOUNT,
                P_EXM_DATE = input.EXM_DATE,
                P_EXM_FINAL_AMOUNT = input.EXM_FINAL_AMOUNT,
                P_EXM_SUB_TOTAL = input.EXM_SUB_TOTAL,
                P_EXM_TOTAL_RAW = input.EXM_TOTAL_RAW,
                P_MAKER_ID = input.MAKER_ID,
                P_CHANGE_REASON = input.CHANGE_REASON,
                P_IP_ADDRESS = ClientInfoProvider?.ClientIpAddress,
                P_TreatmentDetailsJson = treatmentDetailsJson
            };
            return (await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(CommonStoreProcedureConsts.MED_EXAMINATION_UPD, parameters)).FirstOrDefault();
        }

         [AbpAuthorize(AppPermissions.Pages_Medical_Examination_Delete)]
        public async Task<CommonResult> MED_EXAMINATION_Del(string id)
        {
            var result = (await storeProcedureProvider
                .GetDataFromStoredProcedure<CommonResult>(CommonStoreProcedureConsts.MED_EXAMINATION_DEL, new
                {
                    P_EXM_ID = id,
                    P_MAKER_ID = GetCurrentUserName()
                })).FirstOrDefault();
            return result;
        }
        public async Task<List<MED_EXAMINATION_ENTITY>> MED_EXAMINATION_DROPDOWNLIST(string exm_id)
        {
            var result = await storeProcedureProvider
                .GetDataFromStoredProcedure<MED_EXAMINATION_ENTITY>(CommonStoreProcedureConsts.MED_EXAMINATION_DROPDOWNLIST, new
                {
                    P_EXM_ID = exm_id
                });

            return result;
        }

        public async Task<List<MED_TREATMENT_PLAN_LOG_ENTITY>> MED_TREATMENT_PLAN_GetByExmId(string exmId)
        {
            if (string.IsNullOrWhiteSpace(exmId))
            {
                return new List<MED_TREATMENT_PLAN_LOG_ENTITY>();
            }

            return await storeProcedureProvider.GetDataFromStoredProcedure<MED_TREATMENT_PLAN_LOG_ENTITY>(
                CommonStoreProcedureConsts.MED_TREATMENT_PLAN_BYID,
                new
                {
                    P_EXM_ID = exmId.Trim(),
                    P_TENANT_ID = AbpSession.TenantId
                }
            );
        }

        //[AbpAuthorize(AppPermissions.Pages_Medical_Examination_Update)]
        public async Task<InsertResult> MED_TREATMENT_PLAN_Ins(MED_TREATMENT_PLAN_LOG_ENTITY input)
        {
            var parameters = new
            {
                p_TENANT_ID = AbpSession.TenantId,
                p_TPL_EXM_ID = input.TPL_EXM_ID,
                p_TPL_TD_ID = input.TPL_TD_ID,
                p_TPL_SESSION_NO = input.TPL_SESSION_NO,
                p_TPL_ACTION_TYPE = input.TPL_ACTION_TYPE,
                p_TPL_PLANNED_DATE = input.TPL_PLANNED_DATE,
                p_TPL_TOOTH_NUMBER = input.TPL_TOOTH_NUMBER,
                p_TPL_CONTENT = input.TPL_CONTENT,
                p_TPL_NEXT_STEP_NOTE = input.TPL_NEXT_STEP_NOTE,
                p_TPL_REASON_CHANGE = input.TPL_REASON_CHANGE,
                p_TPL_DOCTOR_ID = input.TPL_DOCTOR_ID,
                p_TPL_STATUS = input.TPL_STATUS,
                p_MAKER_ID = GetCurrentUserName(),
                p_IP_ADDRESS = ClientInfoProvider?.ClientIpAddress
            };

            var result = (await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(CommonStoreProcedureConsts.MED_TREATMENT_PLAN_INS, parameters))
                .FirstOrDefault();

            return result;
        }

        public async Task<InsertResult> MED_TREATMENT_PLAN_Upd(MED_TREATMENT_PLAN_LOG_ENTITY input)
        {
            var parameters = new
            {
                p_TPL_ID = input.TPL_ID,
                p_TENANT_ID = AbpSession.TenantId,
                p_TPL_EXM_ID = input.TPL_EXM_ID,
                p_TPL_TD_ID = input.TPL_TD_ID,
                p_TPL_SESSION_NO = input.TPL_SESSION_NO,
                p_TPL_ACTION_TYPE = input.TPL_ACTION_TYPE,
                p_TPL_PLANNED_DATE = input.TPL_PLANNED_DATE,
                p_TPL_TOOTH_NUMBER = input.TPL_TOOTH_NUMBER,
                p_TPL_CONTENT = input.TPL_CONTENT,
                p_TPL_NEXT_STEP_NOTE = input.TPL_NEXT_STEP_NOTE,
                p_TPL_REASON_CHANGE = input.TPL_REASON_CHANGE,
                p_TPL_DOCTOR_ID = input.TPL_DOCTOR_ID,
                p_TPL_STATUS = input.TPL_STATUS,
                p_MAKER_ID = GetCurrentUserName(),
                p_IP_ADDRESS = ClientInfoProvider?.ClientIpAddress
            };

            var result = (await storeProcedureProvider
                .GetDataFromStoredProcedure<InsertResult>(CommonStoreProcedureConsts.MED_TREATMENT_PLAN_UPD, parameters))
                .FirstOrDefault();

            return result;
        }
    }
}
