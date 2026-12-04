using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;
using ThienPhucDental.Common.Dto;

namespace ThienPhucDental.Medical.Dto
{
    public class MED_RECORD_DRAFT_ENTITY: PagedAndSortedInputDto
    {
        public string RECORD_ID { get; set; }

        public string CUS_ID { get; set; }

        public string CUS_NAME { get; set; }

        public string CUS_DOB { get; set; }

        public string CUS_NATIONALITY { get; set; }

        public byte? CUS_GENDER { get; set; }

        public string CUS_ADDRESS { get; set; }

        public string CUS_TAX_CODE { get; set; }

        public string CUS_PHONE { get; set; }

        public string VISIT_DATE { get; set; }

        public string DOCTOR_ID { get; set; }

        public string DOCTOR_NAME { get; set; }

        public decimal TOTAL_SERVICE_AMOUNT { get; set; }
        public decimal TOTAL_DISCOUNT { get; set; }
        public decimal TOTAL_VAT { get; set; }
        public decimal TOTAL_AMOUNT { get; set; }

        public byte PAYMENT_STATUS { get; set; }
        public byte SIGN_STATUS { get; set; }
        public byte BKAV_INVOICE_STATUS { get; set; }

        public string BKAV_INVOICE_NO { get; set; }

        public string BKAV_INVOICE_CODE { get; set; }

        public string BKAV_SENT_DT { get; set; }

        public string MAKER_ID { get; set; }

        public string CREATE_DT { get; set; }
        public string UPDATE_DT { get; set; }

        public string SIGNED_BY { get; set; }

        public string SIGNED_DT { get; set; }

        public string PATIENT_ID { get; set; }
        public string PATIENT_NAME { get; set; }
        public string CUS_PHONE_OWNER { get; set; }

        // Filter parameters
        public string KEYWORDS { get; set; }
        public string SIGNING_STATUS { get; set; }
        public string INVOICE_STATUS { get; set; }
        public string FROM_DATE { get; set; }
        public string TO_DATE { get; set; }
    }
}
