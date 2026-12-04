using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using ThienPhucDental.Bkav.Dto;
using ThienPhucDental.Invoices.Dto;

namespace ThienPhucDental.Bkav.Helpers
{
    public static class BkavInvoicePersistenceHelper
    {
        /// <summary>
        /// Build Entity từ Input. 
        /// Nếu đã có kết quả từ Bkav (bkavResult), truyền vào để map luôn thông tin hóa đơn.
        /// </summary>
        public static BKAV_INVOICE_ENTITY BuildEntity(BkavCreateInvoiceInput input, BkavInvoiceResult bkavResult = null, InvoiceStatus status = InvoiceStatus.Pending)
        {
            var entity = new BKAV_INVOICE_ENTITY
            {
                ID = Guid.NewGuid(),
                INVOICE_TYPE_ID = 1,
                INVOICE_DATE = input.InvoiceDate,
                NOTE = input.Note,
                BILL_CODE = input.BillCode,
                CURRENCY_ID = input.CurrencyID ?? "VND",
                EXCHANGE_RATE = input.ExchangeRate,

                BUYER_NAME = input.BuyerName,
                BUYER_TAX_CODE = input.BuyerTaxCode ?? "",
                BUYER_UNIT_NAME = input.BuyerUnitName ?? "",
                BUYER_ADDRESS = input.BuyerAddress ?? "",
                BUYER_BANK_ACCOUNT = input.BuyerBankAccount ?? "",

                PAY_METHOD_ID = input.PayMethodID,
                RECEIVE_TYPE_ID = input.ReceiveTypeID,
                RECEIVER_EMAIL = input.ReceiverEmail ?? "",
                RECEIVER_MOBILE = input.ReceiverMobile ?? "",
                RECEIVER_ADDRESS = input.ReceiverAddress ?? "",
                RECEIVER_NAME = input.ReceiverName ?? "",

                PATIENT_ID = input.PatientId,
                APPOINTMENT_ID = input.AppointmentId,

                STATUS = (int)status,
                PARTNER_INVOICE_STRING_ID = input.PartnerInvoiceStringID ?? Guid.NewGuid().ToString("N"),

                // KHÔNG CẦN ITEMS_JSON Ở ĐÂY VÌ SP ĐÃ CÓ @p_ITEMS_DATA
            };

            if (bkavResult != null)
            {
                entity.BKAV_INVOICE_GUID = bkavResult.InvoiceGUID.ToString();
                entity.BKAV_INVOICE_FORM = bkavResult.InvoiceForm;
                entity.BKAV_INVOICE_SERIAL = bkavResult.InvoiceSerial;
                entity.BKAV_INVOICE_NO = bkavResult.InvoiceNo;
                entity.BKAV_MTC = bkavResult.MTC;
                entity.ERROR_MESSAGE = bkavResult.MessLog;
            }

            ApplyTotals(entity, input.Items);
            return entity;
        }

        /// <summary>
        /// Tính tổng tiền: SUB_TOTAL, TAX_AMOUNT, DISCOUNT_AMOUNT, TOTAL_AMOUNT
        /// </summary>
        public static void ApplyTotals(BKAV_INVOICE_ENTITY entity, List<BkavInvoiceItemDto> items)
        {
            if (items == null || !items.Any())
            {
                entity.SUB_TOTAL = 0;
                entity.TAX_AMOUNT = 0;
                entity.DISCOUNT_AMOUNT = 0;
                entity.TOTAL_AMOUNT = 0;
                return;
            }

            entity.SUB_TOTAL = items.Where(x => !x.IsDiscount).Sum(x => x.Amount);
            entity.TAX_AMOUNT = items.Sum(x => x.TaxAmount);
            entity.DISCOUNT_AMOUNT = items.Where(x => x.IsDiscount).Sum(x => x.Amount);
            entity.TOTAL_AMOUNT = entity.SUB_TOTAL + entity.TAX_AMOUNT - entity.DISCOUNT_AMOUNT;
        }

        /// <summary>
        /// Serialize danh sách Items sang JSON để lưu vào cột ITEMS_JSON của DB
        /// </summary>
        public static string SerializeItemsToJson(List<BkavInvoiceItemDto> items)
        {
            if (items == null || !items.Any()) return "[]";

            var jsonItems = items.Select(i => new
            {
                ITEM_NAME = i.ItemName,
                UNIT_NAME = i.UnitName,
                QTY = i.Qty,
                PRICE = i.Price,
                AMOUNT = i.Amount,
                TAX_RATE_ID = i.TaxRateID,
                TAX_RATE = i.TaxRate,
                TAX_AMOUNT = i.TaxAmount,
                IS_DISCOUNT = i.IsDiscount,
                IS_INCREASE = i.IsIncrease,
                ITEM_TYPE_ID = i.ItemTypeID,
                DENTAL_SERVICE_ID = i.DentalServiceId
            }).ToList();

            return JsonSerializer.Serialize(jsonItems, new JsonSerializerOptions
            {
                WriteIndented = false,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            });
        }

        public static string SerializeMultiInvoiceItems(List<List<BkavInvoiceItemDto>> allItems)
        {
            if (allItems == null || !allItems.Any()) return "[]";

            // Map từng danh sách con
            var jsonData = allItems.Select(items =>
            {
                if (items == null) return new List<object>();

                return items.Select(i => new
                {
                    ITEM_NAME = i.ItemName,
                    UNIT_NAME = i.UnitName,
                    QTY = i.Qty,
                    PRICE = i.Price,
                    AMOUNT = i.Amount,
                    TAX_RATE_ID = i.TaxRateID,
                    TAX_RATE = i.TaxRate,
                    TAX_AMOUNT = i.TaxAmount,
                    IS_DISCOUNT = i.IsDiscount,
                    IS_INCREASE = i.IsIncrease,
                    ITEM_TYPE_ID = i.ItemTypeID,
                    DENTAL_SERVICE_ID = i.DentalServiceId
                }).ToList<object>();
            }).ToList();

            return JsonSerializer.Serialize(jsonData, new JsonSerializerOptions
            {
                WriteIndented = false,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            });
        }
    }
}
