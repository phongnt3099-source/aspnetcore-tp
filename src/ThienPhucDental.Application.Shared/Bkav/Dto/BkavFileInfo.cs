using System;
using System.Collections.Generic;
using System.Text;

namespace ThienPhucDental.Bkav.Dto
{
    public class BkavFileInfo
    {
        /// <summary>
        /// File PDF Base64 (nếu yêu cầu PDF).
        /// </summary>
        public string PDF { get; set; }

        /// <summary>
        /// File XML Base64 (nếu yêu cầu XML).
        /// </summary>
        public string XML { get; set; }
    }
}
