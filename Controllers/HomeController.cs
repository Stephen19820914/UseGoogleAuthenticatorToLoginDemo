using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TotpLoginMvc.Controllers;

public class HomeController : Controller
{
    public IActionResult Index() => View();

    // 只有完成兩步驟驗證的會員才能進入
    [Authorize]
    public IActionResult Member() => View();
}
