using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    public class BkavResult
    {
        public int Status { get; set; }
        public object Object { get; set; }
        public bool IsOk { get; set; }
        public bool IsError { get; set; }
    }
}
