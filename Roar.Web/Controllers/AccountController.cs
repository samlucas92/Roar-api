using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Mvc;

namespace Roar.Web.Controllers;

[ApiController]
[Route("api/account")]
public sealed class AccountController(IConfiguration configuration) : ControllerBase
{
	[HttpGet]
	public IActionResult Get() => Ok(new
	{
		configured = GoogleAuthentication.Enabled(configuration),
		signedIn = GoogleAuthentication.Subject(HttpContext) is not null,
		calendarAllowed = User.HasClaim(GoogleAuthentication.CalendarGrant, "true")
	});

	[HttpGet("google/sign-in")]
	public IActionResult SignIn() => GoogleAuthentication.Enabled(configuration)
		? Challenge(new OAuthChallengeProperties { RedirectUri = "/#bookings" }, GoogleAuthentication.GoogleScheme)
		: NotFound();

	[HttpGet("google/calendar")]
	public IActionResult Calendar()
	{
		var subject = GoogleAuthentication.Subject(HttpContext);
		if (!GoogleAuthentication.Enabled(configuration) || subject is null)
			return Unauthorized();
		var properties = new OAuthChallengeProperties
		{
			RedirectUri = "/#bookings",
			Scope = ["openid", "email", GoogleAuthentication.CalendarScope]
		};
		properties.Items["calendar_subject"] = subject;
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
}
