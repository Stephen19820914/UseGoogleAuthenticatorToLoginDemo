namespace TotpLoginMvc.Models;

public class AppUser
{
    public required string Username { get; init; }
    public required string PasswordHash { get; init; }

    /// <summary>TOTP 金鑰（正式環境存進資料庫時請加密，例如用 Data Protection API）</summary>
    public required byte[] TotpSecret { get; init; }

    public bool TotpEnabled { get; set; }

    /// <summary>最後一次成功使用的時間區間，用來防止同一組驗證碼被重複使用</summary>
    public long LastUsedTimeStep { get; set; } = -1;
}
