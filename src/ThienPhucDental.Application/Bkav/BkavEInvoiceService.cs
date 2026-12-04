using Abp.Dependency;
using Castle.Core.Logging;
using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ThienPhucDental.Bkav.Crypto;
using ThienPhucDental.Bkav.Dto;

namespace ThienPhucDental.Bkav
{
    public class BkavEInvoiceService : IBkavEInvoiceService, ITransientDependency
    {
        private static readonly HttpClient _httpClient = new HttpClient();

        private readonly BkavOptions _options;
        public ILogger Logger { get; set; }

        public BkavEInvoiceService(BkavOptions options)
        {
            _options = options;

            // Set timeout cho HttpClient (1 lần duy nhất vì static)
            if (_httpClient.Timeout == TimeSpan.FromSeconds(100))   // default
            {
                _httpClient.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            }
        }

        // ============================================================
        //  CORE — ExecCommand
        // ============================================================

        public async Task<BkavResult> ExecCommandAsync(int cmdType, object commandObject)
        {
            try
            {
                // ===== 1. Build CommandData =====
                var commandData = new
                {
                    CmdType = cmdType,
                    CommandObject = commandObject
                };

                // ===== 2. Serialize → JSON =====
                var json = JsonConvert.SerializeObject(commandData, new JsonSerializerSettings
                {
                    NullValueHandling = NullValueHandling.Ignore,
                    Formatting = Formatting.None
                });

                Logger.Debug($"[Bkav] Request JSON: {json}");

                // ===== 3. Mã hóa: JSON → GZIP → AES → Base64 =====
                var encryptedData = BkavCrypto.Encrypt(json, _options.PartnerToken);

                // ===== 4. Chuẩn bị request body — theo format demo =====
                var requestBody = new
                {
                    partnerGUID = _options.PartnerGuid,
                    CommandData = encryptedData
                };

                var content = new StringContent(
                    JsonConvert.SerializeObject(requestBody),
                    Encoding.UTF8,
                    "application/json");

                // ===== 5. POST tới /ExecCommand =====
                var url = _options.Endpoint.TrimEnd('/') + "/ExecCommand";

                Logger.Info($"[Bkav] POST {url} | CmdType: {cmdType}");

                var response = await _httpClient.PostAsync(url, content);
                var responseText = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Logger.Error($"[Bkav] HTTP {response.StatusCode}: {responseText}");
                    throw new Exception($"Bkav HTTP error: {response.StatusCode} - {responseText}");
                }

                // ===== 6. Parse response (ASMX wrapper: { "d": "..." }) =====
                var responseObj = JsonConvert.DeserializeObject<BkavJsonResponse>(responseText);

                if (responseObj == null || string.IsNullOrEmpty(responseObj.d))
                {
                    Logger.Error($"[Bkav] Response empty: {responseText}");
                    throw new Exception("Bkav response empty");
                }

                // ===== 7. Giải mã: Base64 → AES → UnZip → JSON =====
                var decryptedJson = BkavCrypto.Decrypt(responseObj.d, _options.PartnerToken);

                Logger.Debug($"[Bkav] Response JSON: {decryptedJson}");

                // ===== 8. Parse → BkavResult =====
                var result = JsonConvert.DeserializeObject<BkavResult>(decryptedJson);

                if (result == null)
                {
                    throw new Exception("Cannot parse Bkav result");
                }

                Logger.Info($"[Bkav] OK | Status: {result.Status}");

                return result;
            }
            catch (Exception ex)
            {
                Logger.Error($"[Bkav] ExecCommand error: {ex.Message}", ex);
                throw;
            }
        }

        // ============================================================
        //  WRAPPER METHODS
        // ============================================================

        public Task<BkavResult> CreateInvoiceAsync(InvoiceDataWs invoice)
        {
            // CmdType 100: Bkav tự cấp InvoiceForm, InvoiceSerial
            return ExecCommandAsync(100, new[] { invoice });
        }

        public Task<BkavResult> GetInvoiceStatusAsync(string invoiceGuid)
        {
            // CmdType 801: Lấy trạng thái
            return ExecCommandAsync(801, invoiceGuid);
        }

        public Task<BkavResult> GetInvoiceDetailAsync(string invoiceGuid)
        {
            // CmdType 800: Lấy chi tiết
            return ExecCommandAsync(800, invoiceGuid);
        }

        public Task<BkavResult> CancelInvoiceAsync(string partnerInvoiceStringId)
        {
            // CmdType 202: Hủy hóa đơn
            // Lưu ý: CommandObject phải là MẢNG theo tài liệu Bkav (mục 3.2.1)
            return ExecCommandAsync(202, new[]
            {
                new
                {
                    PartnerInvoiceID = 0,
                    PartnerInvoiceStringID = partnerInvoiceStringId
                }
            });
        }

        public Task<BkavResult> GetInvoiceStatusWithCqtAsync(string invoiceGuid)
        {
            // CmdType 850 — Lấy trạng thái + Mã CQT
            Logger.Info($"[Bkav.GetStatusWithCqt] InvoiceGUID: {invoiceGuid}");

            return ExecCommandAsync(850, invoiceGuid);
        }

        public Task<BkavResult> DeleteInvoiceAsync(string partnerInvoiceStringId)
        {
            // CmdType 301: Xóa hóa đơn chưa phát hành
            return ExecCommandAsync(301, new
            {
                PartnerInvoiceID = 0,
                PartnerInvoiceStringID = partnerInvoiceStringId
            });
        }

        public Task<BkavResult> GetInvoiceHistoryAsync(string invoiceGuid)
        {
            // CmdType 802: Lịch sử xử lý
            return ExecCommandAsync(802, invoiceGuid);
        }

        public Task<BkavResult> GetInvoicePdfAsync(string partnerInvoiceStringId)
        {
            // CmdType 808: File PDF Base64
            return ExecCommandAsync(808, partnerInvoiceStringId);
        }

        public Task<BkavResult> GetInvoiceXmlAsync(string partnerInvoiceStringId)
        {
            // CmdType 809: File XML Base64
            return ExecCommandAsync(809, partnerInvoiceStringId);
        }

        public Task<BkavResult> GetInvoiceViewerLinkAsync(string partnerInvoiceStringId)
        {
            // CmdType 804: Link tra cứu
            return ExecCommandAsync(804, new
            {
                PartnerInvoiceID = 0,
                PartnerInvoiceStringID = partnerInvoiceStringId
            });
        }

        public Task<BkavResult> GetBusinessInfoAsync(string taxCode)
        {
            // CmdType 904: Thông tin doanh nghiệp
            return ExecCommandAsync(904, taxCode);
        }

        // ============================================================
        //  HELPER — Deserialize BkavResult.Object
        // ============================================================

        /// <summary>
        /// Deserialize BkavResult.Object (thường là JsonElement) thành T.
        /// 
        /// VD:
        ///   var bkavInvoice = _bkavService.DeserializeBkavResult&lt;BkavInvoiceResult&gt;(result.Object);
        ///   var history = _bkavService.DeserializeBkavResult&lt;List&lt;BkavHistoryItem&gt;&gt;(result.Object);
        /// </summary>
        public T DeserializeBkavResult<T>(object bkavObject)
        {
            if (bkavObject == null)
                return default(T);

            try
            {
                // Nếu bkavObject là JsonElement (từ System.Text.Json)
                if (bkavObject is System.Text.Json.JsonElement jsonElement)
                {
                    return JsonConvert.DeserializeObject<T>(
                        jsonElement.GetRawText());
                }

                // Nếu là string
                if (bkavObject is string str)
                {
                    return JsonConvert.DeserializeObject<T>(str);
                }

                // Fallback: convert sang string rồi parse
                return JsonConvert.DeserializeObject<T>(bkavObject.ToString());
            }
            catch (Exception ex)
            {
                Logger.Error($"[Bkav] Deserialize error: {ex.Message}", ex);
                return default(T);
            }
        }
    }

    // ============================================================
    //  RESPONSE WRAPPER cho ASMX WebMethod
    // ============================================================

    /// <summary>
    /// Response wrapper từ ASMX — ASP.NET WebMethod trả về dưới dạng { "d": "..." }
    /// </summary>
    public class BkavJsonResponse
    {
        public string d { get; set; }
    }
}