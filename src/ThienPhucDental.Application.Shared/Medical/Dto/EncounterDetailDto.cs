using System;
using System.Collections.Generic;
using System.Text;
using ThienPhucDental.Common.Dto;

namespace ThienPhucDental.Medical.Dto
{
    public class EncounterDetailDto
    {
        public CM_CUSTOMER_ENTITY Customer { get; set; }
        public List<MED_APPOINTMENT_ENTITY> Appointments { get; set; }
        public List<MED_RECORD_DETAIL_ENTITY> RecordDetails { get; set; }
        public MED_RECORD_DRAFT_ENTITY Examination { get; set; }
    }
}
