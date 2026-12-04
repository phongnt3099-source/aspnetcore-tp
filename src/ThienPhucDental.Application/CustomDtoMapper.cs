using Abp.Application.Editions;
using Abp.Application.Features;
using Abp.Auditing;
using Abp.Authorization;
using Abp.Authorization.Users;
using Abp.DynamicEntityProperties;
using Abp.EntityHistory;
using Abp.Extensions;
using Abp.Localization;
using Abp.Notifications;
using Abp.Organizations;
using Abp.UI.Inputs;
using Abp.Webhooks;
using AutoMapper;
using ThienPhucDental.Auditing.Dto;
using ThienPhucDental.Authorization.Accounts.Dto;
using ThienPhucDental.Authorization.Delegation;
using ThienPhucDental.Authorization.Permissions.Dto;
using ThienPhucDental.Authorization.Roles;
using ThienPhucDental.Authorization.Roles.Dto;
using ThienPhucDental.Authorization.Users;
using ThienPhucDental.Authorization.Users.Delegation.Dto;
using ThienPhucDental.Authorization.Users.Dto;
using ThienPhucDental.Authorization.Users.Importing.Dto;
using ThienPhucDental.Authorization.Users.Profile.Dto;
using ThienPhucDental.Bkav.Dto;
using ThienPhucDental.Common.Dto;
using ThienPhucDental.DynamicEntityProperties.Dto;
using ThienPhucDental.Editions;
using ThienPhucDental.Editions.Dto;
using ThienPhucDental.Friendships;
using ThienPhucDental.Friendships.Cache;
using ThienPhucDental.Friendships.Dto;
using ThienPhucDental.Invoices.Dto;
using ThienPhucDental.Localization.Dto;
using ThienPhucDental.MultiTenancy;
using ThienPhucDental.MultiTenancy.Dto;
using ThienPhucDental.MultiTenancy.HostDashboard.Dto;
using ThienPhucDental.MultiTenancy.Payments;
using ThienPhucDental.MultiTenancy.Payments.Dto;
using ThienPhucDental.Notifications.Dto;
using ThienPhucDental.Organizations.Dto;
using ThienPhucDental.Sessions.Dto;
using ThienPhucDental.WebHooks.Dto;

namespace ThienPhucDental
{
    internal static class CustomDtoMapper
    {
        public static void CreateMappings(IMapperConfigurationExpression configuration)
        {
            //Inputs
            configuration.CreateMap<CheckboxInputType, FeatureInputTypeDto>();
            configuration.CreateMap<SingleLineStringInputType, FeatureInputTypeDto>();
            configuration.CreateMap<ComboboxInputType, FeatureInputTypeDto>();
            configuration.CreateMap<IInputType, FeatureInputTypeDto>()
                .Include<CheckboxInputType, FeatureInputTypeDto>()
                .Include<SingleLineStringInputType, FeatureInputTypeDto>()
                .Include<ComboboxInputType, FeatureInputTypeDto>();
            configuration.CreateMap<StaticLocalizableComboboxItemSource, LocalizableComboboxItemSourceDto>();
            configuration.CreateMap<ILocalizableComboboxItemSource, LocalizableComboboxItemSourceDto>()
                .Include<StaticLocalizableComboboxItemSource, LocalizableComboboxItemSourceDto>();
            configuration.CreateMap<LocalizableComboboxItem, LocalizableComboboxItemDto>();
            configuration.CreateMap<ILocalizableComboboxItem, LocalizableComboboxItemDto>()
                .Include<LocalizableComboboxItem, LocalizableComboboxItemDto>();


            //Feature
            configuration.CreateMap<FlatFeatureSelectDto, Feature>().ReverseMap();
            configuration.CreateMap<Feature, FlatFeatureDto>();

            //Role
            configuration.CreateMap<RoleEditDto, Role>().ReverseMap();
            configuration.CreateMap<Role, RoleListDto>();
            configuration.CreateMap<UserRole, UserListRoleDto>();

            

            //Edition
            configuration.CreateMap<EditionEditDto, SubscribableEdition>().ReverseMap();
            configuration.CreateMap<EditionCreateDto, SubscribableEdition>();
            configuration.CreateMap<EditionSelectDto, SubscribableEdition>().ReverseMap();
            configuration.CreateMap<SubscribableEdition, EditionInfoDto>();

            configuration.CreateMap<Edition, EditionInfoDto>().Include<SubscribableEdition, EditionInfoDto>();

            configuration.CreateMap<SubscribableEdition, EditionListDto>();
            configuration.CreateMap<Edition, EditionEditDto>();
            configuration.CreateMap<Edition, SubscribableEdition>();
            configuration.CreateMap<Edition, EditionSelectDto>();


            //Payment
            configuration.CreateMap<SubscriptionPaymentDto, SubscriptionPayment>()
                .ReverseMap()
                .ForMember(dto=> dto.TotalAmount, options=> options.MapFrom(e=> e.GetTotalAmount()));
            configuration.CreateMap<SubscriptionPaymentProductDto, SubscriptionPaymentProduct>().ReverseMap();
            configuration.CreateMap<SubscriptionPaymentListDto, SubscriptionPayment>().ReverseMap();
            configuration.CreateMap<SubscriptionPayment, SubscriptionPaymentInfoDto>();

            //Permission
            configuration.CreateMap<Permission, FlatPermissionDto>();
            configuration.CreateMap<Permission, FlatPermissionWithLevelDto>();

            //Language
            configuration.CreateMap<ApplicationLanguage, ApplicationLanguageEditDto>();
            configuration.CreateMap<ApplicationLanguage, ApplicationLanguageListDto>();
            configuration.CreateMap<NotificationDefinition, NotificationSubscriptionWithDisplayNameDto>();
            configuration.CreateMap<ApplicationLanguage, ApplicationLanguageEditDto>()
                .ForMember(ldto => ldto.IsEnabled, options => options.MapFrom(l => !l.IsDisabled));

            //Tenant
            configuration.CreateMap<Tenant, RecentTenant>();
            configuration.CreateMap<Tenant, TenantLoginInfoDto>();
            configuration.CreateMap<Tenant, TenantListDto>();
            configuration.CreateMap<TenantEditDto, Tenant>().ReverseMap();
            configuration.CreateMap<CurrentTenantInfoDto, Tenant>().ReverseMap();

            //User
            configuration.CreateMap<User, UserEditDto>()
                .ForMember(dto => dto.Password, options => options.Ignore())
                .ReverseMap()
                .ForMember(user => user.Password, options => options.Ignore());
            configuration.CreateMap<User, UserLoginInfoDto>();
            configuration.CreateMap<User, UserListDto>();
            configuration.CreateMap<User, OrganizationUnitUserListDto>();
            configuration.CreateMap<Role, OrganizationUnitRoleListDto>();
            configuration.CreateMap<CurrentUserProfileEditDto, User>().ReverseMap();
            configuration.CreateMap<UserLoginAttemptDto, UserLoginAttempt>().ReverseMap();
            configuration.CreateMap<ImportUserDto, User>();
            configuration.CreateMap<User, FindUsersOutputDto>();
            configuration.CreateMap<User, FindOrganizationUnitUsersOutputDto>();

            //AuditLog
            configuration.CreateMap<AuditLog, AuditLogListDto>();
            configuration.CreateMap<EntityChange, EntityChangeListDto>();
            configuration.CreateMap<EntityPropertyChange, EntityPropertyChangeDto>();

            //Friendship
            configuration.CreateMap<Friendship, FriendDto>();
            configuration.CreateMap<FriendCacheItem, FriendDto>();

            //OrganizationUnit
            configuration.CreateMap<OrganizationUnit, OrganizationUnitDto>();

            //Webhooks
            configuration.CreateMap<WebhookSubscription, GetAllSubscriptionsOutput>();
            configuration.CreateMap<WebhookSendAttempt, GetAllSendAttemptsOutput>()
                .ForMember(webhookSendAttemptListDto => webhookSendAttemptListDto.WebhookName,
                    options => options.MapFrom(l => l.WebhookEvent.WebhookName))
                .ForMember(webhookSendAttemptListDto => webhookSendAttemptListDto.Data,
                    options => options.MapFrom(l => l.WebhookEvent.Data));

            configuration.CreateMap<WebhookSendAttempt, GetAllSendAttemptsOfWebhookEventOutput>();

            configuration.CreateMap<DynamicProperty, DynamicPropertyDto>().ReverseMap();
            configuration.CreateMap<DynamicPropertyValue, DynamicPropertyValueDto>().ReverseMap();
            configuration.CreateMap<DynamicEntityProperty, DynamicEntityPropertyDto>()
                .ForMember(dto => dto.DynamicPropertyName,
                    options => options.MapFrom(entity => entity.DynamicProperty.DisplayName.IsNullOrEmpty() ? entity.DynamicProperty.PropertyName : entity.DynamicProperty.DisplayName));
            configuration.CreateMap<DynamicEntityPropertyDto, DynamicEntityProperty>();

            configuration.CreateMap<DynamicEntityPropertyValue, DynamicEntityPropertyValueDto>().ReverseMap();
            
            //User Delegations
            configuration.CreateMap<CreateUserDelegationDto, UserDelegation>();

            /* ADD YOUR OWN CUSTOM AUTOMAPPER MAPPINGS HERE */

            // BKAV_INVOICE_ENTITY → BkavInvoiceDto
            configuration.CreateMap<BKAV_INVOICE_ENTITY, BkavInvoiceDto>()
                .ForMember(d => d.Id, o => o.MapFrom(s => s.ID))
                .ForMember(d => d.InvoiceTypeID, o => o.MapFrom(s => s.INVOICE_TYPE_ID))
                .ForMember(d => d.InvoiceDate, o => o.MapFrom(s => s.INVOICE_DATE))
                .ForMember(d => d.Note, o => o.MapFrom(s => s.NOTE))
                .ForMember(d => d.BillCode, o => o.MapFrom(s => s.BILL_CODE))
                .ForMember(d => d.CurrencyID, o => o.MapFrom(s => s.CURRENCY_ID))
                .ForMember(d => d.ExchangeRate, o => o.MapFrom(s => s.EXCHANGE_RATE))
                .ForMember(d => d.BuyerName, o => o.MapFrom(s => s.BUYER_NAME))
                .ForMember(d => d.BuyerTaxCode, o => o.MapFrom(s => s.BUYER_TAX_CODE))
                .ForMember(d => d.BuyerUnitName, o => o.MapFrom(s => s.BUYER_UNIT_NAME))
                .ForMember(d => d.BuyerAddress, o => o.MapFrom(s => s.BUYER_ADDRESS))
                .ForMember(d => d.BuyerBankAccount, o => o.MapFrom(s => s.BUYER_BANK_ACCOUNT))
                .ForMember(d => d.PayMethodID, o => o.MapFrom(s => s.PAY_METHOD_ID))
                .ForMember(d => d.ReceiveTypeID, o => o.MapFrom(s => s.RECEIVE_TYPE_ID))
                .ForMember(d => d.ReceiverEmail, o => o.MapFrom(s => s.RECEIVER_EMAIL))
                .ForMember(d => d.ReceiverMobile, o => o.MapFrom(s => s.RECEIVER_MOBILE))
                .ForMember(d => d.ReceiverAddress, o => o.MapFrom(s => s.RECEIVER_ADDRESS))
                .ForMember(d => d.ReceiverName, o => o.MapFrom(s => s.RECEIVER_NAME))
                .ForMember(d => d.SubTotal, o => o.MapFrom(s => s.SUB_TOTAL))
                .ForMember(d => d.TaxAmount, o => o.MapFrom(s => s.TAX_AMOUNT))
                .ForMember(d => d.DiscountAmount, o => o.MapFrom(s => s.DISCOUNT_AMOUNT))
                .ForMember(d => d.TotalAmount, o => o.MapFrom(s => s.TOTAL_AMOUNT))
                .ForMember(d => d.Status, o => o.MapFrom(s => (InvoiceStatus)s.STATUS))
                .ForMember(d => d.ErrorMessage, o => o.MapFrom(s => s.ERROR_MESSAGE))
                .ForMember(d => d.CancelReason, o => o.MapFrom(s => s.CANCEL_REASON))
                .ForMember(d => d.CancelledAt, o => o.MapFrom(s => s.CANCELLED_AT))
                .ForMember(d => d.PartnerInvoiceStringID, o => o.MapFrom(s => s.PARTNER_INVOICE_STRING_ID))
                .ForMember(d => d.BkavInvoiceGUID, o => o.MapFrom(s => s.BKAV_INVOICE_GUID))
                .ForMember(d => d.BkavInvoiceForm, o => o.MapFrom(s => s.BKAV_INVOICE_FORM))
                .ForMember(d => d.BkavInvoiceSerial, o => o.MapFrom(s => s.BKAV_INVOICE_SERIAL))
                .ForMember(d => d.BkavInvoiceNo, o => o.MapFrom(s => s.BKAV_INVOICE_NO))
                .ForMember(d => d.BkavMTC, o => o.MapFrom(s => s.BKAV_MTC))
                .ForMember(d => d.BkavStatus, o => o.MapFrom(s => s.BKAV_STATUS))
                .ForMember(d => d.TaxStatus, o => o.MapFrom(s => s.TAX_STATUS))  
                .ForMember(d => d.TaxAuthorityCode, o => o.MapFrom(s => s.TAX_AUTHORITY_CODE))
                .ForMember(d => d.BkavSignedDate, o => o.MapFrom(s => s.BKAV_SIGNED_DATE))
                .ForMember(d => d.PatientId, o => o.MapFrom(s => s.PATIENT_ID))
                .ForMember(d => d.AppointmentId, o => o.MapFrom(s => s.APPOINTMENT_ID))
                .ForMember(d => d.Items, o => o.Ignore());   // Map riêng

            // BKAV_INVOICE_ITEM_ENTITY → BkavInvoiceItemDto
            configuration.CreateMap<BKAV_INVOICE_ITEM_ENTITY, BkavInvoiceItemDto>()
                .ForMember(d => d.Id, o => o.MapFrom(s => s.ID))
                .ForMember(d => d.ItemName, o => o.MapFrom(s => s.ITEM_NAME))
                .ForMember(d => d.UnitName, o => o.MapFrom(s => s.UNIT_NAME))
                .ForMember(d => d.Qty, o => o.MapFrom(s => s.QTY))
                .ForMember(d => d.Price, o => o.MapFrom(s => s.PRICE))
                .ForMember(d => d.Amount, o => o.MapFrom(s => s.AMOUNT))
                .ForMember(d => d.TaxRateID, o => o.MapFrom(s => s.TAX_RATE_ID))
                .ForMember(d => d.TaxRate, o => o.MapFrom(s => s.TAX_RATE))
                .ForMember(d => d.TaxAmount, o => o.MapFrom(s => s.TAX_AMOUNT))
                .ForMember(d => d.IsDiscount, o => o.MapFrom(s => s.IS_DISCOUNT))
                .ForMember(d => d.IsIncrease, o => o.MapFrom(s => s.IS_INCREASE))
                .ForMember(d => d.ItemTypeID, o => o.MapFrom(s => s.ITEM_TYPE_ID))
                .ForMember(d => d.DentalServiceId, o => o.MapFrom(s => s.DENTAL_SERVICE_ID))
                .ForMember(d => d.DentalServiceName, o => o.MapFrom(s => s.DENTAL_SERVICE_NAME));

            // BkavHistoryItem → BkavInvoiceHistoryDto
            configuration.CreateMap<BkavHistoryItem, BkavInvoiceHistoryDto>();
        }
    }
}
