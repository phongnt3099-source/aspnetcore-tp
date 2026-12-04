using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ThienPhucDental.Bkav
{
    public class BkavOptions
    {
        public string Endpoint { get; set; }
        public string PartnerGuid { get; set; }
        public string PartnerToken { get; set; }
        public int TimeoutSeconds { get; set; } = 60;
    }
}
