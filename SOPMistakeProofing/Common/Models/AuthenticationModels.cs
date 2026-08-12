using System;
using System.Collections.Generic;

namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 工业软件用户角色；当前仅保存身份，后续菜单权限可按角色接入。
    /// </summary>
    public enum UserRole
    {
        Operator = 0,
        Engineer = 1,
        Administrator = 2
    }

    /// <summary>
    /// 本地用户账号的持久化信息，密码仅保存加盐散列。
    /// </summary>
    public sealed class LocalUserAccount
    {
        public string UserName { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public UserRole Role { get; set; } = UserRole.Operator;

        public bool Enabled { get; set; } = true;

        public string PasswordSalt { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public int PasswordIterations { get; set; } = 120000;

        public bool MustChangePassword { get; set; }

        public DateTime LastPasswordChangeUtc { get; set; }
    }

    /// <summary>
    /// 本地账号文件根对象，保留版本号便于未来安全升级。
    /// </summary>
    public sealed class LocalUserStore
    {
        public int Version { get; set; } = 1;

        public List<LocalUserAccount> Users { get; set; } = new List<LocalUserAccount>();
    }

    /// <summary>
    /// 登录验证结果及成功后的用户会话信息。
    /// </summary>
    public sealed class AuthenticationResult
    {
        public bool Success { get; set; }

        public string Message { get; set; } = string.Empty;

        public string UserName { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public UserRole Role { get; set; }

        public bool MustChangePassword { get; set; }

        public TimeSpan LockRemaining { get; set; }
    }

    /// <summary>
    /// 仅保存非敏感登录偏好，不保存密码或密码散列。
    /// </summary>
    public sealed class LoginPreferences
    {
        public bool RememberUserName { get; set; }

        public string UserName { get; set; } = string.Empty;
    }
}
