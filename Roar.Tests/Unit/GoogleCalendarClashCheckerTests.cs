using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Roar.Web;

namespace Roar.Tests.Unit;

public sealed class GoogleCalendarClashCheckerTests
{
	[Test]
	public async Task CheckAsync_WithoutSignedInUser_DoesNotCreateAClient()
	{
		var context = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
		var clients = new RecordingClientFactory(HttpStatusCode.OK, "{}");
		var checker = new GoogleCalendarClashChecker(context, clients);

		var warning = await checker.CheckAsync(BookingRules.Window("2027-01-15", "19:00"), CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(warning, Is.Null);
			Assert.That(clients.Count, Is.Zero);
		});
	}

	[Test]
	public async Task CheckAsync_WithoutCalendarGrant_DoesNotCreateAClient()
	{
		var context = SignedInContext(calendarAllowed: false, DateTimeOffset.UtcNow.AddMinutes(30));
		var clients = new RecordingClientFactory(HttpStatusCode.OK, "{}");
		var checker = new GoogleCalendarClashChecker(context, clients);

		var warning = await checker.CheckAsync(BookingRules.Window("2027-01-15", "19:00"), CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(warning, Is.Null);
			Assert.That(clients.Count, Is.Zero);
		});
	}

	[Test]
	public async Task CheckAsync_WithExpiredGrant_ReturnsReconnectWarningWithoutRequest()
	{
		var context = SignedInContext(calendarAllowed: true, DateTimeOffset.UtcNow.AddMinutes(-1));
		var clients = new RecordingClientFactory(HttpStatusCode.OK, "{}");
		var checker = new GoogleCalendarClashChecker(context, clients);

		var warning = await checker.CheckAsync(BookingRules.Window("2027-01-15", "19:00"), CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(warning, Does.Contain("expired"));
			Assert.That(clients.Count, Is.Zero);
		});
	}

	[TestCase("{\"calendars\":{\"primary\":{\"busy\":[]}}}", null)]
	[TestCase("{\"calendars\":{\"primary\":{\"busy\":[{\"start\":\"2027-01-15T19:00:00Z\",\"end\":\"2027-01-15T20:00:00Z\"}]}}}", "busy")]
	public async Task CheckAsync_QueriesOnlyRequestedWindowAndInterpretsBusy(string responseJson, string? expectedWarning)
	{
		var context = SignedInContext(calendarAllowed: true, DateTimeOffset.UtcNow.AddMinutes(30));
		var clients = new RecordingClientFactory(HttpStatusCode.OK, responseJson);
		var checker = new GoogleCalendarClashChecker(context, clients);

		var warning = await checker.CheckAsync(BookingRules.Window("2027-01-15", "19:00"), CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(warning, expectedWarning is null ? Is.Null : Does.Contain(expectedWarning));
			Assert.That(clients.Count, Is.EqualTo(1));
			Assert.That(clients.Body, Does.Contain("\"items\":[{\"id\":\"primary\"}]"));
			Assert.That(clients.Body, Does.Contain("\"timeMin\""));
			Assert.That(clients.Body, Does.Contain("\"timeMax\""));
		});
	}

	[Test]
	public async Task CheckAsync_WhenProviderFails_ReturnsManualCheckWarning()
	{
		var context = SignedInContext(calendarAllowed: true, DateTimeOffset.UtcNow.AddMinutes(30));
		var clients = new RecordingClientFactory(HttpStatusCode.ServiceUnavailable, "{}");
		var checker = new GoogleCalendarClashChecker(context, clients);

		var warning = await checker.CheckAsync(BookingRules.Window("2027-01-15", "19:00"), CancellationToken.None);

		Assert.That(warning, Does.Contain("couldn’t check"));
	}

	private static HttpContextAccessor SignedInContext(bool calendarAllowed, DateTimeOffset expires)
	{
		var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "google-subject") };
		if (calendarAllowed)
			claims.Add(new Claim(GoogleAuthentication.CalendarGrant, "true"));
		var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
		var properties = new AuthenticationProperties();
		properties.StoreTokens([
			new AuthenticationToken { Name = "access_token", Value = "test-token" },
			new AuthenticationToken { Name = "expires_at", Value = expires.ToString("O") }
		]);
		var authentication = new StubAuthenticationService(AuthenticateResult.Success(
			new AuthenticationTicket(principal, properties, GoogleAuthentication.AccountScheme)));
		var services = new ServiceCollection().AddSingleton<IAuthenticationService>(authentication).BuildServiceProvider();
		return new HttpContextAccessor
		{
			HttpContext = new DefaultHttpContext { User = principal, RequestServices = services }
		};
	}

	private sealed class RecordingClientFactory(HttpStatusCode status, string responseJson) : IHttpClientFactory
	{
		public int Count { get; private set; }
		public string? Body { get; private set; }

		public HttpClient CreateClient(string name)
		{
			Count++;
			return new HttpClient(new Handler(async request =>
			{
				Body = request.Content is null ? null : await request.Content.ReadAsStringAsync();
				return new HttpResponseMessage(status) { Content = new StringContent(responseJson, Encoding.UTF8, "application/json") };
			}));
		}
	}

	private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(request);
	}

	private sealed class StubAuthenticationService(AuthenticateResult result) : IAuthenticationService
	{
		public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) => Task.FromResult(result);
		public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
		public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
		public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties) => Task.CompletedTask;
		public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
	}
}
