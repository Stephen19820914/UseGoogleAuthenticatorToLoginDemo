# TotpLoginMvc

這是一個 ASP.NET Core 8 MVC 網頁範例，示範如何用 **Google Authenticator**（或任何支援 TOTP 的 App，例如 Microsoft Authenticator、Authy）為會員登入加上**兩步驟驗證（2FA）**。

會員先輸入帳號密碼，再輸入手機 App 上的 6 位數驗證碼才能登入。如果手機遺失或換新手機，可以用一次性的**備用復原碼**登入，並重新綁定新手機。

> ⚠️ 這是教學用範例。會員資料存在記憶體中，程式重新啟動後資料就會消失。請參考[上線前檢查清單](#上線前檢查清單)。

---

## 功能

- **會員註冊**：密碼用 BCrypt 雜湊儲存
- **綁定驗證 App**：顯示 QR Code，無法掃描時也可以手動輸入金鑰
- **兩步驟登入**：先輸入密碼，再輸入 6 位數驗證碼
- **備用復原碼**：產生 10 組一次性的碼，只顯示一次，可以複製或下載成 `.txt` 檔
- **用備用復原碼登入**：手機不在身邊時使用
- **重新產生備用復原碼**：需要輸入目前的驗證碼
- **換手機／重新綁定**：需要再輸入一次密碼；新手機驗證成功前，舊手機仍然有效
- **會員專屬頁面**：用 `[Authorize]` 保護

### 安全措施

| 項目 | 做法 |
|---|---|
| 密碼儲存 | BCrypt，work factor 12 |
| 時間誤差容許 | 接受前後各 1 個時間區間（±30 秒）的驗證碼 |
| 防重放攻擊 | 同一組驗證碼在有效期間內不能重複使用 |
| 防暴力破解 | 驗證碼或備用碼錯誤 5 次，就要重新輸入密碼 |
| 備用碼儲存 | 只存 SHA-256 雜湊，每組用過就移除 |
| 防 Session 固定攻擊 | 兩步驟都通過後才發新的登入 Cookie |
| 防 CSRF | 所有 POST 都套用 `AutoValidateAntiforgeryToken` |
| 防開放式重新導向 | `returnUrl` 只接受站內網址 |
| Cookie | 設定 `HttpOnly` 和 `SameSite=Lax` |

---

## 使用技術

- .NET 8 / ASP.NET Core MVC
- [Otp.NET](https://github.com/kspearrin/Otp.NET)：產生與驗證 TOTP 驗證碼
- [QRCoder](https://github.com/codebude/QRCoder)：產生 QR Code 圖片
- [BCrypt.Net-Next](https://github.com/BcryptNet/bcrypt.net)：密碼雜湊

---

## 快速開始

### 需要準備

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- 一支裝有 Google Authenticator（或其他 TOTP App）的手機

### 執行

```bash
cd TotpLoginMvc
dotnet run
```

開啟終端機上顯示的網址（例如 `http://localhost:5000`）。第一次執行時會自動下載 NuGet 套件。

### 操作步驟

1. 點選**註冊**，建立帳號。
2. 開啟 Google Authenticator，點 **+** →**掃描 QR 圖碼**，掃描畫面上的 QR Code。
3. 輸入 App 上的 6 位數驗證碼，完成綁定。
4. 保存下一頁顯示的 10 組備用復原碼。
5. 登入：先輸入密碼，再輸入 App 上目前的驗證碼。
6. 想測試備用碼登入，可以在驗證碼頁面點**改用備用復原碼**。

---

## 專案結構

```
TotpLoginMvc/
├── Program.cs                     # 服務註冊、Session、Cookie 驗證、中介軟體
├── TotpLoginMvc.csproj
├── Controllers/
│   ├── AccountController.cs       # 註冊、綁定、登入、備用碼、換手機、登出
│   └── HomeController.cs          # 首頁與會員專屬頁面
├── Models/
│   ├── AppUser.cs                 # 會員資料（密碼雜湊、TOTP 金鑰、備用碼雜湊）
│   └── AccountViewModels.cs       # 表單模型與欄位驗證
├── Services/
│   ├── TotpService.cs             # 產生金鑰、QR Code、驗證驗證碼
│   ├── RecoveryCodeService.cs     # 產生、雜湊、使用備用復原碼
│   └── UserStore.cs               # 記憶體會員資料庫（僅供示範）
└── Views/
    ├── Shared/_Layout.cshtml
    ├── Home/                      # Index、Member
    └── Account/                   # Register、Login、SetupTwoFactor、LoginTwoFactor、
                                   # LoginWithRecoveryCode、RecoveryCodes
```

---

## 運作原理

### 登入流程

```
   帳號 + 密碼 ──► 正確？ ──► Session 記錄「PendingUser」（尚未登入）
                                          │
                  ┌───────────────────────┴───────────────────────┐
                  ▼                                               ▼
          App 上的 6 位數驗證碼                              備用復原碼
                  │                                               │
                  └──────────────► 正確？ ──► 發登入 Cookie ◄──────┘
                                              （登入完成）
```

Session 只用來暫存中間狀態，例如「已註冊、待綁定」或「密碼已通過、等待驗證碼」。兩個步驟**都通過**後，才會發出登入 Cookie。

### TOTP 驗證碼

`TotpService` 會為每位會員產生一組 160-bit 的隨機金鑰，並組成 `otpauth://` 網址：

```
otpauth://totp/MyWebsite:alice?secret=BASE32SECRET&issuer=MyWebsite&digits=6&period=30
```

這個網址會轉成 QR Code 給手機掃描。之後手機 App 和伺服器各自用 `HMAC-SHA1(金鑰, floor(目前時間 / 30))` 計算，再取 6 位數。兩邊算出的驗證碼會一樣，所以手機不需要連網。

### 備用復原碼

- 共 10 組，格式為 `xxxx-xxxx`，不使用容易看錯的字元（`0/o`、`1/l/i`）
- 用 `RandomNumberGenerator` 產生（密碼學安全的亂數）
- 驗證前會先統一格式，忽略大小寫、空白和連字號
- 重新產生時，舊的備用碼全部作廢
- 綁定新手機時，也會一併產生新的一組

### 換手機

1. 會員先登入（用舊手機的驗證碼或備用復原碼）。
2. 在會員中心再輸入一次密碼，開始重新綁定。
3. 系統產生新金鑰並暫存為「待生效」，這時舊手機仍然可以用。
4. 新手機的驗證碼驗證成功後，新金鑰才正式取代舊的，舊手機從此失效。

---

## 可調整的設定

| 設定 | 位置 | 預設值 |
|---|---|---|
| App 上顯示的網站名稱 | `TotpService.Issuer` | `MyWebsite` |
| 備用復原碼數量 | `RecoveryCodeService.CodeCount` | `10` |
| 最多錯誤次數 | `AccountController.MaxAttempts` | `5` |
| 登入中途的 Session 逾時 | `AddSession` → `IdleTimeout` | 5 分鐘 |
| 登入 Cookie 有效期間 | `AddCookie` → `ExpireTimeSpan` | 8 小時 |

---

## 上線前檢查清單

- [ ] **改用真正的資料庫**：把 `UserStore` 換成 EF Core 或其他資料庫。
- [ ] **加密儲存 TOTP 金鑰**：例如使用 ASP.NET Core Data Protection。金鑰不能像密碼一樣只存雜湊，因為伺服器驗證時需要原始值。
- [ ] **強制使用 HTTPS 和 Secure Cookie**：
  ```csharp
  builder.Services.Configure<CookiePolicyOptions>(o =>
  {
      o.Secure = CookieSecurePolicy.Always;
      o.HttpOnly = HttpOnlyPolicy.Always;
      o.MinimumSameSitePolicy = SameSiteMode.Lax;
  });
  // ...
  app.UseCookiePolicy(); // 要放在 UseSession / UseAuthentication 之前
  ```
  如果網站放在 Nginx、IIS 或負載平衡器後面，還要設定 `ForwardedHeaders`，程式才知道原本的連線是 HTTPS。
- [ ] **使用分散式 Session**：如果有多台伺服器，Session 要改存 Redis 或 SQL Server，Data Protection 金鑰也要共用。
- [ ] **加上帳號層級的流量限制**：例如使用 ASP.NET Core 的 `RateLimiter` 中介軟體，並在錯誤太多次時暫時鎖定帳號。
- [ ] **記錄安全事件**：例如啟用 2FA、使用備用碼、更換手機、多次驗證失敗。也可以考慮在發生時寄信通知會員。
- [ ] **規劃客服流程**：處理手機和備用碼都遺失的會員。
- [ ] **考慮使用 ASP.NET Core Identity**：如果是新專案，Identity 已經內建驗證 App 和備用復原碼的功能。

---

## 授權

本範例僅供教學參考，可以自由修改並用在你自己的專案中。


##
#

# TotpLoginMvc

A sample ASP.NET Core 8 MVC web application that shows how to add **two-factor authentication (2FA)** to a member login using **Google Authenticator** (or any TOTP-compatible app, such as Microsoft Authenticator or Authy).

Members sign in with a username and password, then confirm with a 6-digit code from the authenticator app on their phone. One-time **recovery codes** let them sign in and re-bind a new phone if they lose or replace their device.

> ⚠️ This is a learning sample. It stores users in memory, so all data is lost when the app restarts. See [Before going to production](#before-going-to-production).

---

## Features

- **Registration** with a BCrypt-hashed password
- **Authenticator setup** with a QR code, plus a manual key for when scanning isn't possible
- **Two-step login**: password first, then a 6-digit TOTP code
- **Recovery codes**: 10 one-time codes, shown once, which members can copy or download as a `.txt` file
- **Sign in with a recovery code** when the phone isn't available
- **Regenerate recovery codes**, which requires a current TOTP code
- **Change phone / re-bind the authenticator**, which requires the password; the old phone stays valid until the new one is verified
- Protected member page using `[Authorize]`

### Security measures

| Measure | How |
|---|---|
| Password storage | BCrypt with work factor 12 |
| Clock drift tolerance | Accepts codes from ±1 time step (±30 seconds) |
| Replay protection | A TOTP code can't be reused within its time window |
| Brute-force limit | 5 failed code or recovery-code attempts force a new password login |
| Recovery code storage | Only SHA-256 hashes are stored; each code is removed after use |
| Session fixation | Login state lives only in a fresh authentication cookie issued after both steps pass |
| CSRF | `AutoValidateAntiforgeryToken` on all POST requests |
| Open redirect | `returnUrl` must be a local URL |
| Cookies | `HttpOnly` and `SameSite=Lax` |

---

## Tech stack

- .NET 8 / ASP.NET Core MVC
- [Otp.NET](https://github.com/kspearrin/Otp.NET) for TOTP generation and verification
- [QRCoder](https://github.com/codebude/QRCoder) for QR code images
- [BCrypt.Net-Next](https://github.com/BcryptNet/bcrypt.net) for password hashing

---

## Getting started

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- A phone with Google Authenticator (or another TOTP app) installed

### Run

```bash
cd TotpLoginMvc
dotnet run
```

Open the URL shown in the console (for example `http://localhost:5000`). NuGet packages are restored automatically on the first run.

### Try it out

1. Click **Register** and create an account.
2. Open Google Authenticator, tap **+** → **Scan a QR code**, and scan the code on screen.
3. Enter the 6-digit code from the app to finish setup.
4. Save the 10 recovery codes shown on the next page.
5. Log in: enter your password, then the current code from the app.
6. To test recovery, choose **Use a recovery code instead** on the code page.

---

## Project structure

```
TotpLoginMvc/
├── Program.cs                     # Services, session, cookie auth, middleware pipeline
├── TotpLoginMvc.csproj
├── Controllers/
│   ├── AccountController.cs       # Register, 2FA setup, login, recovery codes, re-bind, logout
│   └── HomeController.cs          # Home page and protected member page
├── Models/
│   ├── AppUser.cs                 # User entity (password hash, TOTP secret, recovery code hashes)
│   └── AccountViewModels.cs       # Form models with validation
├── Services/
│   ├── TotpService.cs             # Secret generation, QR codes, code verification
│   ├── RecoveryCodeService.cs     # Generate, hash, redeem recovery codes
│   └── UserStore.cs               # In-memory user store (demo only)
└── Views/
    ├── Shared/_Layout.cshtml
    ├── Home/                      # Index, Member
    └── Account/                   # Register, Login, SetupTwoFactor, LoginTwoFactor,
                                   # LoginWithRecoveryCode, RecoveryCodes
```

---

## How it works

### Login flow

```
 Username + password ──► correct? ──► Session: "PendingUser" (not signed in yet)
                                              │
                    ┌─────────────────────────┴─────────────────────────┐
                    ▼                                                   ▼
        6-digit code from app                                   Recovery code
                    │                                                   │
                    └──────────────► valid? ──► Issue auth cookie ◄─────┘
                                                (signed in)
```

The session only holds intermediate state, such as "registered but not yet bound" or "password OK, waiting for code". The authentication cookie is issued only after **both** factors pass.

### TOTP

`TotpService` generates a random 160-bit secret per user and builds an `otpauth://` URI:

```
otpauth://totp/MyWebsite:alice?secret=BASE32SECRET&issuer=MyWebsite&digits=6&period=30
```

The URI is rendered as a QR code. Google Authenticator and the server both compute `HMAC-SHA1(secret, floor(unixTime / 30))` and truncate it to 6 digits, so the codes match without any network communication between phone and server.

### Recovery codes

- 10 codes in the format `xxxx-xxxx`, using an alphabet that avoids look-alike characters (`0/o`, `1/l/i`)
- Generated with `RandomNumberGenerator` (cryptographically secure)
- Input is normalized (case, spaces, and dashes are ignored) before hashing
- Regenerating codes invalidates all previous ones
- Re-binding a new phone also issues a fresh set

### Changing phones

1. The member signs in (with the old phone or a recovery code).
2. On the member page they re-enter their password and start re-binding.
3. A new secret is stored as *pending*; the old phone keeps working.
4. Once a code from the new phone is verified, the pending secret replaces the old one and the old phone stops working.

---

## Configuration

| Setting | Location | Default |
|---|---|---|
| Issuer name shown in the app | `TotpService.Issuer` | `MyWebsite` |
| Number of recovery codes | `RecoveryCodeService.CodeCount` | `10` |
| Max failed attempts | `AccountController.MaxAttempts` | `5` |
| Pending-login session timeout | `AddSession` → `IdleTimeout` | 5 minutes |
| Auth cookie lifetime | `AddCookie` → `ExpireTimeSpan` | 8 hours |

---

## Before going to production

- [ ] **Use a real database.** Replace `UserStore` with EF Core or similar.
- [ ] **Encrypt TOTP secrets at rest**, for example with ASP.NET Core Data Protection. Unlike passwords, they can't be hashed because the server needs the original value.
- [ ] **Enforce HTTPS and secure cookies:**
  ```csharp
  builder.Services.Configure<CookiePolicyOptions>(o =>
  {
      o.Secure = CookieSecurePolicy.Always;
      o.HttpOnly = HttpOnlyPolicy.Always;
      o.MinimumSameSitePolicy = SameSiteMode.Lax;
  });
  // ...
  app.UseCookiePolicy(); // before UseSession / UseAuthentication
  ```
  If the app runs behind a reverse proxy (Nginx, IIS, a load balancer), also configure `ForwardedHeaders` so the app knows the original request was HTTPS.
- [ ] **Use a distributed session store** (Redis or SQL Server) and shared Data Protection keys if you run multiple instances.
- [ ] **Add account-level rate limiting** across sessions, for example with ASP.NET Core's `RateLimiter` middleware, plus temporary account lockout.
- [ ] **Log security events** such as 2FA enabled, recovery code used, phone changed, and repeated failures, and consider emailing the member when they happen.
- [ ] **Plan a support process** for members who lose both their phone and their recovery codes.
- [ ] **Consider ASP.NET Core Identity**, which has built-in authenticator and recovery code support, if you're starting a new project.

---

## License

This sample is provided as-is for educational purposes. Feel free to adapt it to your own projects.
