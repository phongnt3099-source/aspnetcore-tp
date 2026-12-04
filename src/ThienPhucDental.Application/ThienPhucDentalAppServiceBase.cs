using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services;
using Abp.Auditing;
using Abp.Dependency;
using Abp.IdentityFramework;
using Abp.MultiTenancy;
using Abp.Runtime.Session;
using Abp.Threading;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using ThienPhucDental.Authorization.Users;
using ThienPhucDental.MultiTenancy;
using ThienPhucDental.ProcedureHelpers;

namespace ThienPhucDental
{
    /// <summary>
    /// Derive your application services from this class.
    /// </summary>
    public abstract class ThienPhucDentalAppServiceBase : ApplicationService
    {
        protected readonly string SecureStoragePath;
        protected readonly string TempStoragePath;

        public TenantManager TenantManager { get; set; }

        public UserManager UserManager { get; set; }

        public IClientInfoProvider ClientInfoProvider { get; set; }

        protected IStoreProcedureProvider storeProcedureProvider;

        private readonly IHttpContextAccessor httpContextAccessor;


        protected ThienPhucDentalAppServiceBase()
        {
            LocalizationSourceName = ThienPhucDentalConsts.LocalizationSourceName;
            storeProcedureProvider = IocManager.Instance.Resolve<IStoreProcedureProvider>();
            httpContextAccessor = IocManager.Instance.Resolve<IHttpContextAccessor>();

            SecureStoragePath = Path.Combine(Directory.GetCurrentDirectory(), "SecureStorage", "MedicalFiles");
            if (!Directory.Exists(SecureStoragePath)) Directory.CreateDirectory(SecureStoragePath);

            TempStoragePath = Path.Combine(Directory.GetCurrentDirectory(), "TempStorage", "MedicalFilesTemp");
            if (!Directory.Exists(TempStoragePath)) Directory.CreateDirectory(TempStoragePath);
        }

        protected bool IsValidFileSignature(Stream stream, string extension)
        {
            try
            {
                if (stream == null || !stream.CanRead) return false;

                if (stream.CanSeek) stream.Seek(0, SeekOrigin.Begin);

                using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
                var header = reader.ReadBytes(4);

                bool isValid = false;
                if (extension == ".pdf")
                    isValid = header.Length >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46;
                else if (extension == ".png")
                    isValid = header.Length >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;
                else if (extension == ".jpg" || extension == ".jpeg")
                    isValid = header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

                return isValid;
            }
            catch
            {
                return false;
            }
            finally
            {
                // BẮT BUỘC: Reset con trỏ stream về 0 trong mọi trường hợp (kể cả thành công hay ngoại lệ)
                if (stream != null && stream.CanSeek)
                {
                    stream.Seek(0, SeekOrigin.Begin);
                }
            }
        }

        protected void SafeMoveFile(string sourcePath, string destPath)
        {
            if (File.Exists(destPath)) File.Delete(destPath);
            try
            {
                File.Move(sourcePath, destPath);
            }
            catch (IOException)
            {
                // Nếu khác phân vùng ổ đĩa (cross-volume), tiến hành Copy thủ công rồi xóa nguồn
                File.Copy(sourcePath, destPath, true);
                File.Delete(sourcePath);
            }
        }

        protected virtual async Task<User> GetCurrentUserAsync()
        {
            var user = await UserManager.FindByIdAsync(AbpSession.GetUserId().ToString());
            if (user == null)
            {
                throw new Exception("There is no current user!");
            }

            return user;
        }

        protected virtual User GetCurrentUser()
        {
            return AsyncHelper.RunSync(GetCurrentUserAsync);
        }

        protected virtual Task<Tenant> GetCurrentTenantAsync()
        {
            using (CurrentUnitOfWork.SetTenantId(null))
            {
                return TenantManager.GetByIdAsync(AbpSession.GetTenantId());
            }
        }

        protected virtual Tenant GetCurrentTenant()
        {
            using (CurrentUnitOfWork.SetTenantId(null))
            {
                return TenantManager.GetById(AbpSession.GetTenantId());
            }
        }

        protected virtual void CheckErrors(IdentityResult identityResult)
        {
            identityResult.CheckErrors(LocalizationManager);
        }

        protected DateTime GetCurrentDateTime()
        {
            return DateTime.Now;
        }

        protected string GetCurrentUserName()
        {
            return httpContextAccessor.HttpContext?.User?.Identity?.Name;
        }

        protected string GetClientIpAddress()
        {
            var ip = ClientInfoProvider?.ClientIpAddress;

            if (string.IsNullOrWhiteSpace(ip))
            {
                var context = httpContextAccessor?.HttpContext;
                if (context != null)
                {
                    var forwardedFor = context.Request?.Headers["X-Forwarded-For"].FirstOrDefault();
                    ip = !string.IsNullOrWhiteSpace(forwardedFor)
                        ? forwardedFor.Split(',')[0].Trim()
                        : context.Connection?.RemoteIpAddress?.ToString();
                }
            }

            if (string.IsNullOrWhiteSpace(ip))
            {
                return null;
            }

            if (ip == "::1")
            {
                return "127.0.0.1";
            }

            return ip.Length > 50 ? ip.Substring(0, 50) : ip;
        }
    }
}