using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Invoices.Dto
{
    public class BKAV_INVOICE_ITEM_ENTITY
    {
        public Guid ID { get; set; }
        public Guid INVOICE_ID { get; set; }

        public string ITEM_NAME { get; set; }
        public string UNIT_NAME { get; set; }
        public decimal QTY { get; set; }
        public decimal PRICE { get; set; }
        public decimal AMOUNT { get; set; }
        public int TAX_RATE_ID { get; set; }
        public decimal TAX_RATE { get; set; }
        public decimal TAX_AMOUNT { get; set; }
        public bool IS_DISCOUNT { get; set; }
        public bool? IS_INCREASE { get; set; }
        public int ITEM_TYPE_ID { get; set; }
        public Guid? DENTAL_SERVICE_ID { get; set; }
        public string DENTAL_SERVICE_NAME { get; set; }
    }
}
