using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.DAL;

namespace SOPMistakeProofing.Common.Services
{
    /// <summary>
    /// 提供本地账号验证、密码修改、失败锁定和非敏感登录偏好保存。
    /// </summary>
    public sealed class AuthenticationService
    {
        private const int MaximumFailedAttempts = 5;
        private const int LockSeconds = 30;
        private const int DefaultPasswordIterations = 120000;
        private static readonly object FileSync = new object();
        private readonly Dictionary<string, LoginAttemptState> _loginAttempts =
            new Dictionary<string, LoginAttemptState>(StringComparer.OrdinalIgnoreCase);
        private readonly string _configurationDirectory;

        /// <summary>
        /// 使用应用目录下的Config文件夹保存账号和登录偏好。
        /// </summary>
        public AuthenticationService()
            : this(Path.Combine(AppContext.BaseDirectory, "Config"))
        {
        }

        /// <summary>
        /// 使用指定配置目录初始化服务，便于隔离部署目录和离线测试数据。
        /// </summary>
        public AuthenticationService(string configurationDirectory)
        {
            if (string.IsNullOrWhiteSpace(configurationDirectory))
            {
                throw new ArgumentException("配置目录不能为空。", nameof(configurationDirectory));
            }
            _configurationDirectory = Path.GetFullPath(configurationDirectory);
        }

        /// <summary>
        /// 验证账号密码，并在连续失败达到上限时执行短时锁定。
        /// </summary>
        public AuthenticationResult Authenticate(string userName, string password)
        {
            var normalizedUserName = NormalizeUserName(userName);
            if (string.IsNullOrWhiteSpace(normalizedUserName) || string.IsNullOrEmpty(password))
            {
                return new AuthenticationResult { Message = "请输入账号和密码。" };
            }

            lock (FileSync)
            {
                var remaining = GetLockRemainingInternal(normalizedUserName, DateTime.UtcNow);
                if (remaining > TimeSpan.Zero)
                {
                    LogHelper.Info(string.Format("登录被锁定：账号={0}，剩余={1}秒", normalizedUserName, Math.Ceiling(remaining.TotalSeconds)));
                    return new AuthenticationResult
                    {
                        Message = "登录失败次数过多，请稍后重试。",
                        LockRemaining = remaining
                    };
                }

                var store = LoadOrCreateStore();
                var account = store.Users.FirstOrDefault(item => item != null
                    && string.Equals(item.UserName, normalizedUserName, StringComparison.OrdinalIgnoreCase));
                var verified = account != null
                               && account.Enabled
                               && VerifyPassword(password, account.PasswordSalt, account.PasswordHash, account.PasswordIterations);
                if (!verified)
                {
                    var lockRemaining = RecordFailedAttempt(normalizedUserName, DateTime.UtcNow);
                    LogHelper.Info(string.Format("登录失败：账号={0}", normalizedUserName));
                    return new AuthenticationResult
                    {
                        Message = lockRemaining > TimeSpan.Zero
                            ? "登录失败次数过多，账号已临时锁定。"
                            : "账号或密码错误。",
                        LockRemaining = lockRemaining
                    };
                }

                _loginAttempts.Remove(normalizedUserName);
                LogHelper.Info(string.Format("登录成功：账号={0}，角色={1}", account.UserName, account.Role));
                return new AuthenticationResult
                {
                    Success = true,
                    Message = "身份验证通过。",
                    UserName = account.UserName,
                    DisplayName = string.IsNullOrWhiteSpace(account.DisplayName) ? account.UserName : account.DisplayName,
                    Role = account.Role,
                    MustChangePassword = account.MustChangePassword
                };
            }
        }

        /// <summary>
        /// 校验原密码和新密码策略后更新当前账号的加盐散列。
        /// </summary>
        public AuthenticationResult ChangePassword(string userName, string oldPassword, string newPassword)
        {
            var normalizedUserName = NormalizeUserName(userName);
            var policyMessage = ValidateNewPassword(newPassword);
            if (!string.IsNullOrEmpty(policyMessage))
            {
                return new AuthenticationResult { Message = policyMessage };
            }

            lock (FileSync)
            {
                var store = LoadOrCreateStore();
                var account = store.Users.FirstOrDefault(item => item != null
                    && string.Equals(item.UserName, normalizedUserName, StringComparison.OrdinalIgnoreCase));
                if (account == null
                    || !account.Enabled
                    || !VerifyPassword(oldPassword, account.PasswordSalt, account.PasswordHash, account.PasswordIterations))
                {
                    LogHelper.Info(string.Format("修改密码失败：账号={0}", normalizedUserName));
                    return new AuthenticationResult { Message = "账号或原密码错误。" };
                }

                SetPassword(account, newPassword);
                account.MustChangePassword = false;
                account.LastPasswordChangeUtc = DateTime.UtcNow;
                SaveStore(store);
                _loginAttempts.Remove(normalizedUserName);
                LogHelper.Info(string.Format("修改密码成功：账号={0}", normalizedUserName));
                return new AuthenticationResult
                {
                    Success = true,
                    Message = "密码修改成功。",
                    UserName = account.UserName,
                    DisplayName = account.DisplayName,
                    Role = account.Role
                };
            }
        }

        /// <summary>
        /// 返回指定账号当前锁定剩余时间，未锁定时返回零。
        /// </summary>
        public TimeSpan GetLockRemaining(string userName)
        {
            lock (FileSync)
            {
                return GetLockRemainingInternal(NormalizeUserName(userName), DateTime.UtcNow);
            }
        }

        /// <summary>
        /// 读取记住账号设置；文件损坏时安全返回默认值。
        /// </summary>
        public LoginPreferences LoadPreferences()
        {
            lock (FileSync)
            {
                try
                {
                    var path = GetPreferencesPath();
                    return File.Exists(path)
                        ? JsonConvert.DeserializeObject<LoginPreferences>(File.ReadAllText(path)) ?? new LoginPreferences()
                        : new LoginPreferences();
                }
                catch (Exception exception)
                {
                    LogHelper.Error("读取登录偏好失败", exception);
                    return new LoginPreferences();
                }
            }
        }

        /// <summary>
        /// 保存是否记住账号；密码始终不写入偏好文件。
        /// </summary>
        public void SavePreferences(bool rememberUserName, string userName)
        {
            lock (FileSync)
            {
                var path = GetPreferencesPath();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var preferences = new LoginPreferences
                {
                    RememberUserName = rememberUserName,
                    UserName = rememberUserName ? NormalizeUserName(userName) : string.Empty
                };
                File.WriteAllText(path, JsonConvert.SerializeObject(preferences, Formatting.Indented));
            }
        }

        /// <summary>
        /// 读取账号库；首次运行时创建兼容账号user/1234并标记建议修改密码。
        /// </summary>
        private LocalUserStore LoadOrCreateStore()
        {
            var path = GetUserStorePath();
            if (File.Exists(path))
            {
                var existing = JsonConvert.DeserializeObject<LocalUserStore>(File.ReadAllText(path));
                if (existing != null && existing.Users != null && existing.Users.Count > 0)
                {
                    return existing;
                }
            }

            var account = new LocalUserAccount
            {
                UserName = "user",
                DisplayName = "操作员",
                Role = UserRole.Operator,
                Enabled = true,
                MustChangePassword = true,
                LastPasswordChangeUtc = DateTime.UtcNow
            };
            SetPassword(account, "1234");
            var store = new LocalUserStore { Users = new List<LocalUserAccount> { account } };
            SaveStore(store);
            return store;
        }

        /// <summary>
        /// 将完整账号库写入应用Config目录。
        /// </summary>
        private void SaveStore(LocalUserStore store)
        {
            var path = GetUserStorePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonConvert.SerializeObject(store, Formatting.Indented));
        }

        /// <summary>
        /// 为账号生成新盐并计算PBKDF2-SHA256密码散列。
        /// </summary>
        private static void SetPassword(LocalUserAccount account, string password)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            account.PasswordIterations = DefaultPasswordIterations;
            account.PasswordSalt = Convert.ToBase64String(salt);
            account.PasswordHash = Convert.ToBase64String(HashPassword(password, salt, account.PasswordIterations));
        }

        /// <summary>
        /// 使用固定时间比较校验输入密码，降低密码散列比较的时序泄漏。
        /// </summary>
        private static bool VerifyPassword(string password, string saltText, string hashText, int iterations)
        {
            try
            {
                var salt = Convert.FromBase64String(saltText ?? string.Empty);
                var expected = Convert.FromBase64String(hashText ?? string.Empty);
                var actual = HashPassword(password ?? string.Empty, salt, Math.Max(10000, iterations));
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// 计算指定密码的PBKDF2-SHA256派生值。
        /// </summary>
        private static byte[] HashPassword(string password, byte[] salt, int iterations)
        {
            return Rfc2898DeriveBytes.Pbkdf2(password ?? string.Empty, salt, iterations, HashAlgorithmName.SHA256, 32);
        }

        /// <summary>
        /// 记录一次失败并在达到上限后返回锁定剩余时间。
        /// </summary>
        private TimeSpan RecordFailedAttempt(string userName, DateTime utcNow)
        {
            LoginAttemptState state;
            if (!_loginAttempts.TryGetValue(userName, out state))
            {
                state = new LoginAttemptState();
                _loginAttempts[userName] = state;
            }

            state.FailedAttempts++;
            if (state.FailedAttempts < MaximumFailedAttempts)
            {
                return TimeSpan.Zero;
            }

            state.FailedAttempts = 0;
            state.LockedUntilUtc = utcNow.AddSeconds(LockSeconds);
            return TimeSpan.FromSeconds(LockSeconds);
        }

        /// <summary>
        /// 计算锁定剩余时间，并在锁定到期后清除状态。
        /// </summary>
        private TimeSpan GetLockRemainingInternal(string userName, DateTime utcNow)
        {
            LoginAttemptState state;
            if (string.IsNullOrWhiteSpace(userName) || !_loginAttempts.TryGetValue(userName, out state))
            {
                return TimeSpan.Zero;
            }

            var remaining = state.LockedUntilUtc - utcNow;
            if (remaining > TimeSpan.Zero)
            {
                return remaining;
            }

            if (state.LockedUntilUtc != DateTime.MinValue)
            {
                _loginAttempts.Remove(userName);
            }
            return TimeSpan.Zero;
        }

        /// <summary>
        /// 校验新密码至少8位且同时包含字母和数字。
        /// </summary>
        private static string ValidateNewPassword(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 8)
            {
                return "新密码至少需要8位。";
            }
            if (!Regex.IsMatch(password, "[A-Za-z]") || !Regex.IsMatch(password, "[0-9]"))
            {
                return "新密码必须同时包含字母和数字。";
            }
            return string.Empty;
        }

        /// <summary>
        /// 规范账号输入，避免首尾空格造成重复身份。
        /// </summary>
        private static string NormalizeUserName(string userName)
        {
            return string.IsNullOrWhiteSpace(userName) ? string.Empty : userName.Trim();
        }

        /// <summary>
        /// 返回本地账号库文件路径。
        /// </summary>
        private string GetUserStorePath()
        {
            return Path.Combine(_configurationDirectory, "Users.json");
        }

        /// <summary>
        /// 返回非敏感登录偏好文件路径。
        /// </summary>
        private string GetPreferencesPath()
        {
            return Path.Combine(_configurationDirectory, "LoginPreferences.json");
        }

        /// <summary>
        /// 保存进程生命周期内的失败次数和锁定截止时间。
        /// </summary>
        private sealed class LoginAttemptState
        {
            public int FailedAttempts { get; set; }

            public DateTime LockedUntilUtc { get; set; }
        }
    }

    /// <summary>
    /// 保存本次运行中已经通过验证的用户身份，不保存密码。
    /// </summary>
    public static class AuthenticationSession
    {
        public static AuthenticationResult Current { get; private set; }

        /// <summary>
        /// 使用成功的验证结果建立当前登录会话。
        /// </summary>
        public static void SignIn(AuthenticationResult result)
        {
            Current = result != null && result.Success ? result : null;
        }

        /// <summary>
        /// 清除当前登录会话。
        /// </summary>
        public static void SignOut()
        {
            Current = null;
        }
    }
}
