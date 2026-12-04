using System.ComponentModel.DataAnnotations;

namespace TotpLoginMvc.Models;

public class RegisterViewModel
{
    [Required(ErrorMessage = "請輸入帳號")]
    [StringLength(50, ErrorMessage = "帳號最多 50 個字")]
    [Display(Name = "帳號")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "請輸入密碼")]
    [MinLength(8, ErrorMessage = "密碼至少 8 個字")]
    [DataType(DataType.Password)]
    [Display(Name = "密碼")]
    public string Password { get; set; } = "";

    [Compare(nameof(Password), ErrorMessage = "兩次輸入的密碼不一致")]
    [DataType(DataType.Password)]
    [Display(Name = "確認密碼")]
    public string ConfirmPassword { get; set; } = "";
}

public class LoginViewModel
{
    [Required(ErrorMessage = "請輸入帳號")]
    [Display(Name = "帳號")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "請輸入密碼")]
    [DataType(DataType.Password)]
    [Display(Name = "密碼")]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class VerifyCodeViewModel
{
    [Required(ErrorMessage = "請輸入驗證碼")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "驗證碼為 6 位數字")]
    [Display(Name = "驗證碼")]
    public string Code { get; set; } = "";
}

public class SetupTwoFactorViewModel : VerifyCodeViewModel
{
    public string QrCodeBase64 { get; set; } = "";
    public string ManualKey { get; set; } = "";
}
