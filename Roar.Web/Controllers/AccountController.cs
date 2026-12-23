using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Roar.Web.ViewModels;

namespace Roar.Web.Controllers;

[ApiController]
[Route("api/account")]
public sealed class AccountController(
	IConfiguration configuration,
	IAccountService accounts,
	AccountEmailNotifier email,
	EmailDeliverySettings emailSettings,
	FrontendSettings frontend) : ControllerBase
{
	[HttpGet]
	public async Task<IActionResult> Get(CancellationToken cancellationToken)
	{
		var subject = GoogleAuthentication.Subject(HttpContext);
		DinerAccount? account = null;
		if (subject?.StartsWith("account:", StringComparison.Ordinal) == true)
			account = await accounts.GetAsync(subject["account:".Length..], cancellationToken);
		return Ok(new
		{
			configured = GoogleAuthentication.Enabled(configuration),
			emailEnabled = emailSettings.Enabled,
			signedIn = subject is not null,
			calendarAllowed = User.HasClaim(GoogleAuthentication.CalendarGrant, "true"),
			name = account?.Name ?? User.FindFirstValue(ClaimTypes.Name),
			email = account?.Email ?? GoogleAuthentication.Email(HttpContext),
			emailVerified = account?.EmailVerified ?? GoogleAuthentication.Email(HttpContext) is not null,
			authenticationProvider = subject?.StartsWith("account:", StringComparison.Ordinal) == true ? "email" : subject is null ? null : "google"
		});
	}

	[HttpPost("register")]
	[EnableRateLimiting("account")]
	public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
	{
		if (!emailSettings.Enabled)
			return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Email account registration is temporarily unavailable." });
		var result = await accounts.RegisterAsync(new RegisterAccountCommand(request.Name, request.Email, request.Password), cancellationToken);
		if (!result.Succeeded)
			return ApiResult.From(result);
		await email.VerificationAsync(result.Value!, CancellationToken.None);
		return Accepted(new { message = "Check your email to verify your Roar account." });
	}

	[HttpPost("verify-email")]
	[EnableRateLimiting("account")]
	public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request, CancellationToken cancellationToken)
	{
		var result = await accounts.VerifyEmailAsync(request.Token ?? string.Empty, cancellationToken);
		if (!result.Succeeded)
			return ApiResult.From(result);
		await SignInAccountAsync(result.Value!.Account);
		if (!result.Value.AlreadyVerified)
			await email.WelcomeAsync(result.Value.Account, CancellationToken.None);
		return NoContent();
	}

	[HttpPost("verification")]
	[EnableRateLimiting("account")]
	public async Task<IActionResult> ResendVerification(ResendVerificationRequest request, CancellationToken cancellationToken)
	{
		if (!emailSettings.Enabled)
			return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = "Verification email is temporarily unavailable." });
		var result = await accounts.CreateVerificationAsync(request.Email ?? string.Empty, cancellationToken);
		if (result.Succeeded)
			await email.VerificationAsync(result.Value!, CancellationToken.None);
		return Accepted(new { message = "If that account exists and is unverified, a new email is on its way." });
	}

	[HttpPost("login")]
	[EnableRateLimiting("account")]
	public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
	{
		var result = await accounts.ValidateCredentialsAsync(request.Email ?? string.Empty, request.Password ?? string.Empty, cancellationToken);
		if (result.Error == ServiceError.Unauthorized)
			return Unauthorized(new { message = result.Message });
		if (!result.Succeeded)
			return ApiResult.From(result);
		await SignInAccountAsync(result.Value!);
		return NoContent();
	}

	[HttpGet("google/sign-in")]
	public IActionResult SignIn() => GoogleAuthentication.Enabled(configuration)
		? Challenge(new OAuthChallengeProperties { RedirectUri = Frontend("#bookings") }, GoogleAuthentication.GoogleScheme)
		: NotFound();

	[HttpGet("google/calendar")]
	public IActionResult Calendar()
	{
		var subject = GoogleAuthentication.Subject(HttpContext);
		if (!GoogleAuthentication.Enabled(configuration) || subject is null)
			return Unauthorized();
		var properties = new OAuthChallengeProperties
		{
			RedirectUri = Frontend("#bookings"),
			Scope = ["openid", "email", "profile", GoogleAuthentication.CalendarScope]
		};
		properties.Items["calendar_owner"] = subject;
		properties.Items["calendar_email"] = GoogleAuthentication.Email(HttpContext);
		return Challenge(properties, GoogleAuthentication.GoogleScheme);
	}

	[HttpPost("calendar/disconnect")]
	public async Task<IActionResult> Disconnect()
	{
		var authentication = await HttpContext.AuthenticateAsync(GoogleAuthentication.AccountScheme);
		if (authentication.Principal?.Identity is not ClaimsIdentity identity || authentication.Properties is null)
			return Unauthorized();
		var claim = identity.FindFirst(GoogleAuthentication.CalendarGrant);
		if (claim is not null)
			identity.RemoveClaim(claim);
		authentication.Properties.StoreTokens([]);
		await HttpContext.SignInAsync(GoogleAuthentication.AccountScheme, authentication.Principal, authentication.Properties);
		return NoContent();
	}

	[HttpPost("sign-out")]
	public async Task<IActionResult> SignOutAccount()
	{
		await HttpContext.SignOutAsync(GoogleAuthentication.AccountScheme);
		return NoContent();
	}

	private Task SignInAccountAsync(DinerAccount account)
	{
		var identity = new ClaimsIdentity([
			new Claim(ClaimTypes.NameIdentifier, "account:" + account.Id),
			new Claim(ClaimTypes.Name, account.Name),
			new Claim(ClaimTypes.Email, account.Email)
		], GoogleAuthentication.AccountScheme);
		return HttpContext.SignInAsync(GoogleAuthentication.AccountScheme, new ClaimsPrincipal(identity), new AuthenticationProperties
		{
			IsPersistent = true,
			ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
		});
	}

	private string Frontend(string suffix) => frontend.BaseUrl.TrimEnd('/') + "/" + suffix.TrimStart('/');
}
