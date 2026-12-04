using OtpNet;
using QRCoder;
using TotpLoginMvc.Models;

namespace TotpLoginMvc.Services;

/// <summary>Google Authenticator 相容的 TOTP（SHA1、6 位數、每 30 秒更新）</summary>
public class TotpService
{
    private const string Issuer = "MyWebsite"; // 會顯示在 Google Authenticator 上的網站名稱

    public byte[] GenerateSecret() => KeyGeneration.GenerateRandomKey(20); // 160-bit

    public string ToBase32(byte[] secret) => Base32Encoding.ToString(secret);

    /// <summary>產生給手機掃描的 QR Code（PNG，Base64 字串）</summary>
    public string BuildQrCodeBase64(string username, byte[] secret)
    {
        string uri =
            $"otpauth://totp/{Uri.EscapeDataString(Issuer)}:{Uri.EscapeDataString(username)}" +
            $"?secret={ToBase32(secret)}&issuer={Uri.EscapeDataString(Issuer)}&digits=6&period=30";

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        return Convert.ToBase64String(new PngByteQRCode(data).GetGraphic(6));
    }

    /// <summary>
    /// 驗證 6 位數驗證碼：容許前後各 30 秒的時間誤差，
    /// 並拒絕已經用過的驗證碼（防重放攻擊）。
    /// </summary>
    public bool Verify(AppUser user, string? code)
    {
        if (code is null || code.Length != 6 || !code.All(char.IsDigit)) return false;

        var totp = new Totp(user.TotpSecret);
        if (!totp.VerifyTotp(code, out long timeStep, new VerificationWindow(previous: 1, future: 1)))
            return false;

        lock (user)
        {
            if (timeStep <= user.LastUsedTimeStep) return false;
            user.LastUsedTimeStep = timeStep;
        }
        return true;
    }
}
