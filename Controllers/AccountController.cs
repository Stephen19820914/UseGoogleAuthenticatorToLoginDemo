using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TotpLoginMvc.Models;
using TotpLoginMvc.Services;

namespace TotpLoginMvc.Controllers;

public class AccountController : Controller
{
    private const string SetupUserKey = "SetupUser";     // 註冊後、待綁定的帳號
    private const string PendingUserKey = "PendingUser"; // 密碼已過、待輸入驗證碼的帳號
    private const string AttemptsKey = "Attempts";
    private const string ReturnUrlKey = "ReturnUrl";
    private const int MaxAttempts = 5;

    private readonly UserStore _users;
    private readonly TotpService _totp;

    public AccountController(UserStore users, TotpService totp)
    {
        _users = users;
        _totp = totp;
    }

    // ===================== 註冊 =====================

    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    public IActionResult Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = new AppUser
        {
            Username = model.Username.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password, workFactor: 12),
            TotpSecret = _totp.GenerateSecret(),
        };

        if (!_users.TryAdd(user))
        {
            ModelState.AddModelError(nameof(model.Username), "此帳號已被註冊");
            return View(model);
        }

        HttpContext.Session.SetString(SetupUserKey, user.Username);
        return RedirectToAction(nameof(SetupTwoFactor));
    }

    // ============ 綁定 Google Authenticator ============

    [HttpGet]
    public IActionResult SetupTwoFactor()
    {
        var user = _users.Find(HttpContext.Session.GetString(SetupUserKey));
        if (user is null) return RedirectToAction(nameof(Login));

        return View(BuildSetupModel(user));
    }

    [HttpPost]
    public IActionResult SetupTwoFactor(VerifyCodeViewModel model)
    {
        var user = _users.Find(HttpContext.Session.GetString(SetupUserKey));
        if (user is null) return RedirectToAction(nameof(Login));

        if (ModelState.IsValid && _totp.Verify(user, model.Code))
        {
            user.TotpEnabled = true;
            HttpContext.Session.Remove(SetupUserKey);
            TempData["Message"] = "已成功啟用兩步驟驗證，請重新登入。";
            return RedirectToAction(nameof(Login));
        }

        if (ModelState.IsValid)
            ModelState.AddModelError(nameof(model.Code), "驗證碼錯誤，請確認手機時間正確後再試");
        return View(BuildSetupModel(user));
    }

    private SetupTwoFactorViewModel BuildSetupModel(AppUser user) => new()
    {
        QrCodeBase64 = _totp.BuildQrCodeBase64(user.Username, user.TotpSecret),
        ManualKey = _totp.ToBase32(user.TotpSecret),
    };

    // ============== 登入第一步：帳號密碼 ==============

    [HttpGet]
    public IActionResult Login(string? returnUrl = null) =>
        View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    public IActionResult Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = _users.Find(model.Username.Trim());
        if (user is null || !BCrypt.Net.BCrypt.Verify(model.Password, user.PasswordHash))
        {
            ModelState.AddModelError(string.Empty, "帳號或密碼錯誤");
            return View(model);
        }

        HttpContext.Session.Clear();

        if (!user.TotpEnabled) // 還沒綁定的會員先導去綁定
        {
            HttpContext.Session.SetString(SetupUserKey, user.Username);
            return RedirectToAction(nameof(SetupTwoFactor));
        }

        // 密碼正確，但還沒登入：只記錄「待驗證」狀態
        HttpContext.Session.SetString(PendingUserKey, user.Username);
        HttpContext.Session.SetInt32(AttemptsKey, 0);
        if (!string.IsNullOrEmpty(model.ReturnUrl))
            HttpContext.Session.SetString(ReturnUrlKey, model.ReturnUrl);

        return RedirectToAction(nameof(LoginTwoFactor));
    }

    // ============== 登入第二步：驗證碼 ==============

    [HttpGet]
    public IActionResult LoginTwoFactor()
    {
        if (HttpContext.Session.GetString(PendingUserKey) is null)
            return RedirectToAction(nameof(Login));
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> LoginTwoFactor(VerifyCodeViewModel model)
    {
        var user = _users.Find(HttpContext.Session.GetString(PendingUserKey));
        if (user is null) return RedirectToAction(nameof(Login));

        // 暴力破解防護：錯太多次就要重新輸入密碼
        int attempts = (HttpContext.Session.GetInt32(AttemptsKey) ?? 0) + 1;
        HttpContext.Session.SetInt32(AttemptsKey, attempts);
        if (attempts > MaxAttempts)
        {
            HttpContext.Session.Clear();
            TempData["Error"] = "驗證碼錯誤次數過多，請重新登入。";
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid) return View(model);

        if (!_totp.Verify(user, model.Code))
        {
            ModelState.AddModelError(nameof(model.Code), "驗證碼錯誤或已使用過");
            return View(model);
        }

        string? returnUrl = HttpContext.Session.GetString(ReturnUrlKey);
        HttpContext.Session.Clear();

        // 兩步驟都通過 → 發登入 Cookie
        var claims = new List<Claim> { new(ClaimTypes.Name, user.Username) };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        // 只允許站內網址，避免開放式重新導向攻擊
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction(nameof(HomeController.Member), "Home");
    }

    // ===================== 登出 =====================

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(HomeController.Index), "Home");
    }
}
