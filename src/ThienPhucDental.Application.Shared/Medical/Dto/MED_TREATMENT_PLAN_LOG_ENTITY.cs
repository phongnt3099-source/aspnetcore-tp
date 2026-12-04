using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace ThienPhucDental.Medical.Dto
{
    public class MED_TREATMENT_PLAN_LOG_ENTITY
    {
        public string TPL_ID { get; set; }

        public int? TENANT_ID { get; set; }

        public string TPL_EXM_ID { get; set; }

        public string TPL_TD_ID { get; set; }

        public int TPL_SESSION_NO { get; set; } = 1;

        public string TPL_ACTION_TYPE { get; set; }

        public string TPL_PLANNED_DATE { get; set; }

        public string TPL_ACTUAL_DATE { get; set; }

        public string TPL_TOOTH_NUMBER { get; set; }

        public string TPL_CONTENT { get; set; }

        public string TPL_NEXT_STEP_NOTE { get; set; }

        public string TPL_REASON_CHANGE { get; set; }

        public string TPL_DOCTOR_ID { get; set; }

        public int TPL_STATUS { get; set; } = 0;

        public string MAKER_ID { get; set; }

        public string CREATE_DT { get; set; }

        public string RECORD_STATUS { get; set; }

        public string SRV_NAME { get; set; }
        public string DOCTOR_NAME { get; set; }
        public string MAKER_NAME { get; set; }
    }
}
