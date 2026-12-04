using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    public class BkavHistoryItem
    {
        public int FuncId { get; set; }
        public int STT { get; set; }
        public string UserName { get; set; }
        public int ID { get; set; }
        public DateTime CreateDate { get; set; }
        public string IP { get; set; }
        public int UserID { get; set; }
        public string ObjectGUID { get; set; }
        public string LogContent { get; set; }
    }
}
