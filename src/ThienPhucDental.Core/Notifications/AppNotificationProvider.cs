using Abp.Authorization;
using Abp.Localization;
using Abp.Notifications;
using ThienPhucDental.Authorization;

namespace ThienPhucDental.Notifications
{
    public class AppNotificationProvider : NotificationProvider
    {
        public override void SetNotifications(INotificationDefinitionContext context)
        {
            context.Manager.Add(
                new NotificationDefinition(
                    AppNotificationNames.NewUserRegistered,
                    displayName: L("NewUserRegisteredNotificationDefinition"),
                    permissionDependency: new SimplePermissionDependency(AppPermissions.Pages_Administration_Users)
                    )
                );

            context.Manager.Add(
                new NotificationDefinition(
                    AppNotificationNames.NewTenantRegistered,
                    displayName: L("NewTenantRegisteredNotificationDefinition"),
                    permissionDependency: new SimplePermissionDependency(AppPermissions.Pages_Tenants)
                    )
                );
            context.Manager.Add(
                new NotificationDefinition(
                    "App.Appointment.OverdueAlert",
                    displayName: L("AppointmentOverdueAlertNotificationDefinition"),
                    // Không gán permissionDependency để người tạo lịch luôn nhận được tin
                    permissionDependency: null
                )
            );
            context.Manager.Add(
               new NotificationDefinition(
                   "App.Batch.Progress",
                   displayName: L("BatchProgressNotificationDefinition"),
                   permissionDependency: null
               )
            );
            context.Manager.Add(
                new NotificationDefinition(
                    "App.Batch.Completed",
                    displayName: L("BatchCompletedNotificationDefinition"),
                    permissionDependency: null
                )
            );
        }

        private static ILocalizableString L(string name)
        {
            return new LocalizableString(name, ThienPhucDentalConsts.LocalizationSourceName);
        }
    }
}
