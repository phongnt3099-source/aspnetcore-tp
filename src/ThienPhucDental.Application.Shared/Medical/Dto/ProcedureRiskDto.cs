using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace ThienPhucDental.Medical.Dto
{
    public class ProcedureRiskDto
    {
        [Column("RISK_ID")]
        public Guid RiskId { get; set; }

        [Column("GROUP_ID")]
        public string GroupId { get; set; }

        [Column("RISK_CATEGORY")]
        public string RiskCategory { get; set; }     // "COMMON", "RARE_SEVERE", "PATIENT_SPECIFIC"

        [Column("RISK_SEVERITY")]
        public string RiskSeverity { get; set; }     // "LOW", "MEDIUM", "HIGH", "CRITICAL"

        [Column("RISK_TITLE")]
        public string RiskTitle { get; set; }

        [Column("RISK_DESCRIPTION")]
        public string RiskDescription { get; set; }

        [Column("IS_MANDATORY")]
        public bool IsMandatory { get; set; }

        [Column("IS_AUTO_CHECKED")]
        public bool IsAutoChecked { get; set; }

        [Column("LSTODR")]
        public int LstOdr { get; set; }

        // Bổ sung cờ trạng thái phục vụ hiển thị & người dùng tích chọn trên Tablet
        public bool IsSelected { get; set; }
    }

    public class GetConsentDataInput
    {
        public string ExmId { get; set; }
        public string CusId { get; set; }
    }
}
