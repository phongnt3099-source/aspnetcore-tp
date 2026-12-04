using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data.SqlTypes;
using System.Text;

namespace ThienPhucDental.Medical.Dto
{
    public class MED_RECORD_DETAIL_ENTITY
    {
        public string DETAIL_ID { get; set; }

        public string RECORD_ID { get; set; }

        public int LINE_NO { get; set; }

        public string SRV_ID { get; set; }

        public string SRV_CODE { get; set; }

        public string SRV_NAME { get; set; }

        public string SRV_UNIT { get; set; }

        public int QUANTITY { get; set; }
        public decimal UNIT_PRICE { get; set; }
        public decimal DISCOUNT_AMOUNT { get; set; }
        public decimal FINAL_PRICE { get; set; }
        public decimal VAT_RATE { get; set; }
        public decimal VAT_AMOUNT { get; set; }
        public decimal LINE_TOTAL { get; set; }

        public string TD_ID { get; set; }

        public string TD_TOOTH_NUMBER { get; set; }

        public string ASSIGNED_DOCTOR_ID { get; set; }
        public string ASSIGNED_DOCTOR_NAME { get; set; }
        public string NOTE { get; set; }
        public string CREATE_DT { get; set; }
    }
}
