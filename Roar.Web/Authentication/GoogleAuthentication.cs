using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.WebUtilities;

namespace Roar.Web;

public static class GoogleAuthentication
{
	public const string CalendarScope = "https://www.googleapis.com/auth/calendar.freebusy";
	public const string CalendarGrant = "roar:calendar-freebusy";
	public const string AccountScheme = "roar-account";
	public const string GoogleScheme = "google";

	public static void Configure(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
	{
		services.AddHttpClient(nameof(GoogleCalendarClashChecker), client => client.Timeout = TimeSpan.FromSeconds(5));
		var authentication = services.AddAuthentication(AccountScheme).AddCookie(AccountScheme, options =>
		{
			options.Cookie.Name = "roar_account";
			options.Cookie.SecurePolicy = environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
			options.Cookie.SameSite = environment.IsProduction() ? SameSiteMode.None : SameSiteMode.Lax;
			options.ExpireTimeSpan = TimeSpan.FromDays(30);
			options.SlidingExpiration = true;
		});
		if (!Enabled(configuration))
			return;

		authentication.AddOAuth(GoogleScheme, options =>
		{
			options.ClientId = configuration["Google:ClientId"]!;
			options.ClientSecret = configuration["Google:ClientSecret"]!;
			options.CallbackPath = "/api/account/google/callback";
			options.AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
			options.TokenEndpoint = "https://oauth2.googleapis.com/token";
			options.UserInformationEndpoint = "https://openidconnect.googleapis.com/v1/userinfo";
			options.UsePkce = true;
			options.SaveTokens = true;
			options.Scope.Add("openid");
			options.Scope.Add("email");
			options.Scope.Add("profile");
			options.Events.OnCreatingTicket = ReadIdentity;
			options.Events.OnRedirectToAuthorizationEndpoint = context =>
			{
			var url = context.Properties.Items.ContainsKey("calendar_owner")
					? QueryHelpers.AddQueryString(context.RedirectUri, "prompt", "consent")
					: context.RedirectUri;
				context.Response.Redirect(url);
				return Task.CompletedTask;
			};
			options.Events.OnRemoteFailure = context =>
			{
				context.HandleResponse();
				var frontend = configuration["Frontend:BaseUrl"]?.TrimEnd('/') ?? "/";
				context.Response.Redirect(frontend + "/?account=cancelled#bookings");
				return Task.CompletedTask;
			};
		});
	}

	public static bool Enabled(IConfiguration configuration) =>
		!string.IsNullOrWhiteSpace(configuration["Google:ClientId"]) &&
		!string.IsNullOrWhiteSpace(configuration["Google:ClientSecret"]);

	public static string? Subject(HttpContext http) => http.User.FindFirstValue(ClaimTypes.NameIdentifier);
	public static string? Email(HttpContext http) => http.User.FindFirstValue(ClaimTypes.Email);

	private static async Task ReadIdentity(OAuthCreatingTicketContext context)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, context.Options.UserInformationEndpoint);
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
		using var response = await context.Backchannel.SendAsync(request, context.HttpContext.RequestAborted);
		response.EnsureSuccessStatusCode();
		using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(context.HttpContext.RequestAborted));
		var user = json.RootElement;
		var googleSubject = user.GetProperty("sub").GetString();
		if (string.IsNullOrEmpty(googleSubject))
			throw new InvalidOperationException("Google returned no subject.");
		string? verifiedEmail = null;
		if (user.TryGetProperty("email_verified", out var verified) && verified.ValueKind == JsonValueKind.True &&
			user.TryGetProperty("email", out var address) && address.GetString() is { Length: > 0 } email)
			verifiedEmail = email;

		if (!context.Properties.Items.TryGetValue("calendar_owner", out var owner))
		{
			context.Identity!.AddClaim(new Claim(ClaimTypes.NameIdentifier, "google:" + googleSubject));
			if (user.TryGetProperty("name", out var displayName) && displayName.GetString() is { Length: > 0 } name)
				context.Identity.AddClaim(new Claim(ClaimTypes.Name, name));
			if (verifiedEmail is not null)
				context.Identity.AddClaim(new Claim(ClaimTypes.Email, verifiedEmail));
			context.Properties.StoreTokens([]);
			return;
		}
		context.Properties.Items.TryGetValue("calendar_email", out var expectedEmail);
		var sameOwner = owner == "google:" + googleSubject ||
			owner?.StartsWith("account:", StringComparison.Ordinal) == true && verifiedEmail is not null && string.Equals(expectedEmail, verifiedEmail, StringComparison.OrdinalIgnoreCase);
		if (!sameOwner)
			throw new InvalidOperationException("Use the same Google account to connect Calendar.");
		context.Identity!.AddClaim(new Claim(ClaimTypes.NameIdentifier, owner!));
		if (verifiedEmail is not null)
			context.Identity.AddClaim(new Claim(ClaimTypes.Email, verifiedEmail));

		var grant = context.TokenResponse.Response?.RootElement;
		if (grant is JsonElement token && token.TryGetProperty("scope", out var scopes) &&
			scopes.GetString()?.Split(' ').Contains(CalendarScope) == true)
			context.Identity.AddClaim(new Claim(CalendarGrant, "true"));
		else
		{
			context.Properties.StoreTokens([]);
			var frontend = context.HttpContext.RequestServices.GetRequiredService<FrontendSettings>().BaseUrl.TrimEnd('/');
			context.Properties.RedirectUri = frontend + "/?account=calendar-denied#bookings";
		}
		context.Properties.Items.Remove("calendar_owner");
		context.Properties.Items.Remove("calendar_email");
	}
}
