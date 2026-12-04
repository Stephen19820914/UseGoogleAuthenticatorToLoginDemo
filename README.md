TotpLoginMvc

A sample ASP.NET Core 8 MVC web application that shows how to add two-factor authentication (2FA) to a member login using Google Authenticator (or any TOTP-compatible app, such as Microsoft Authenticator or Authy).

Members sign in with a username and password, then confirm with a 6-digit code from the authenticator app on their phone. One-time recovery codes let them sign in and re-bind a new phone if they lose or replace their device.

⚠️ This is a learning sample. It stores users in memory, so all data is lost when the app restarts. See Before going to production.

Features
Registration with a BCrypt-hashed password
Authenticator setup with a QR code, plus a manual key for when scanning isn't possible
Two-step login: password first, then a 6-digit TOTP code
Recovery codes: 10 one-time codes, shown once, which members can copy or download as a .txt file
Sign in with a recovery code when the phone isn't available
Regenerate recovery codes, which requires a current TOTP code
Change phone / re-bind the authenticator, which requires the password; the old phone stays valid until the new one is verified
Protected member page using [Authorize]
Security measures
Measure	How
Password storage	BCrypt with work factor 12
Clock drift tolerance	Accepts codes from ±1 time step (±30 seconds)
Replay protection	A TOTP code can't be reused within its time window
Brute-force limit	5 failed code or recovery-code attempts force a new password login
Recovery code storage	Only SHA-256 hashes are stored; each code is removed after use
Session fixation	Login state lives only in a fresh authentication cookie issued after both steps pass
CSRF	AutoValidateAntiforgeryToken on all POST requests
Open redirect	returnUrl must be a local URL
Cookies	HttpOnly and SameSite=Lax
Tech stack
.NET 8 / ASP.NET Core MVC
Otp.NET for TOTP generation and verification
QRCoder for QR code images
BCrypt.Net-Next for password hashing
Getting started
Prerequisites
.NET 8 SDK
A phone with Google Authenticator (or another TOTP app) installed
Run
bash
cd TotpLoginMvc
dotnet run

Open the URL shown in the console (for example http://localhost:5000). NuGet packages are restored automatically on the first run.

Try it out
Click Register and create an account.
Open Google Authenticator, tap + → Scan a QR code, and scan the code on screen.
Enter the 6-digit code from the app to finish setup.
Save the 10 recovery codes shown on the next page.
Log in: enter your password, then the current code from the app.
To test recovery, choose Use a recovery code instead on the code page.
Project structure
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
How it works
Login flow
 Username + password ──► correct? ──► Session: "PendingUser" (not signed in yet)
                                              │
                    ┌─────────────────────────┴─────────────────────────┐
                    ▼                                                   ▼
        6-digit code from app                                   Recovery code
                    │                                                   │
                    └──────────────► valid? ──► Issue auth cookie ◄─────┘
                                                (signed in)

The session only holds intermediate state, such as "registered but not yet bound" or "password OK, waiting for code". The authentication cookie is issued only after both factors pass.

TOTP

TotpService generates a random 160-bit secret per user and builds an otpauth:// URI:

otpauth://totp/MyWebsite:alice?secret=BASE32SECRET&issuer=MyWebsite&digits=6&period=30

The URI is rendered as a QR code. Google Authenticator and the server both compute HMAC-SHA1(secret, floor(unixTime / 30)) and truncate it to 6 digits, so the codes match without any network communication between phone and server.

Recovery codes
10 codes in the format xxxx-xxxx, using an alphabet that avoids look-alike characters (0/o, 1/l/i)
Generated with RandomNumberGenerator (cryptographically secure)
Input is normalized (case, spaces, and dashes are ignored) before hashing
Regenerating codes invalidates all previous ones
Re-binding a new phone also issues a fresh set
Changing phones
The member signs in (with the old phone or a recovery code).
On the member page they re-enter their password and start re-binding.
A new secret is stored as pending; the old phone keeps working.
Once a code from the new phone is verified, the pending secret replaces the old one and the old phone stops working.
Configuration
Setting	Location	Default
Issuer name shown in the app	TotpService.Issuer	MyWebsite
Number of recovery codes	RecoveryCodeService.CodeCount	10
Max failed attempts	AccountController.MaxAttempts	5
Pending-login session timeout	AddSession → IdleTimeout	5 minutes
Auth cookie lifetime	AddCookie → ExpireTimeSpan	8 hours
Before going to production
[ ] Use a real database. Replace UserStore with EF Core or similar.
[ ] Encrypt TOTP secrets at rest, for example with ASP.NET Core Data Protection. Unlike passwords, they can't be hashed because the server needs the original value.
[ ] Enforce HTTPS and secure cookies:
csharp
builder.Services.Configure<CookiePolicyOptions>(o =>
{
    o.Secure = CookieSecurePolicy.Always;
    o.HttpOnly = HttpOnlyPolicy.Always;
    o.MinimumSameSitePolicy = SameSiteMode.Lax;
});
// ...
app.UseCookiePolicy(); // before UseSession / UseAuthentication

If the app runs behind a reverse proxy (Nginx, IIS, a load balancer), also configure ForwardedHeaders so the app knows the original request was HTTPS.

[ ] Use a distributed session store (Redis or SQL Server) and shared Data Protection keys if you run multiple instances.
[ ] Add account-level rate limiting across sessions, for example with ASP.NET Core's RateLimiter middleware, plus temporary account lockout.
[ ] Log security events such as 2FA enabled, recovery code used, phone changed, and repeated failures, and consider emailing the member when they happen.
[ ] Plan a support process for members who lose both their phone and their recovery codes.
[ ] Consider ASP.NET Core Identity, which has built-in authenticator and recovery code support, if you're starting a new project.
License

This sample is provided as-is for educational purposes. Feel free to adapt it to your own projects.
