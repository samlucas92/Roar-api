using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NUnit.Framework;

namespace Roar.Tests.Integration;

public sealed class ApiContractTests
{
	private WebApplicationFactory<Program> application = null!;
	private HttpClient client = null!;

	[SetUp]
	public void SetUp()
	{
		application = new RoarApplication();
		client = application.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
	}

	[TearDown]
	public void TearDown()
	{
		client.Dispose();
		application.Dispose();
	}

	[Test]
	public async Task Health_ReturnsReady()
	{
		var response = await client.GetAsync("/api/health");
		var payload = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(payload?["status"], Is.EqualTo("ready"));
		});
	}

	[Test]
	public async Task Checkout_Clash_ReturnsConflictAndWarnings()
	{
		await SignInAsync();
		var response = await client.PostAsJsonAsync("/api/bookings", new
		{
			venueId = "fig",
			day = "2027-01-15",
			time = "19:00",
			name = "Sam",
			guests = 2
		});
		var payload = await response.Content.ReadFromJsonAsync<ClashResponse>();

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
			Assert.That(payload?.Message, Is.EqualTo("Review the possible booking clash."));
			Assert.That(payload?.Warnings, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task Checkout_ExplicitOverride_ReturnsNoContent()
	{
		await SignInAsync();
		var response = await client.PostAsJsonAsync("/api/bookings", new
		{
			venueId = "fig",
			day = "2027-01-15",
			time = "19:00",
			name = "Sam",
			guests = 2,
			continueWithClash = true
		});

		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
	}

	[Test]
	public async Task Checkout_WithoutAccount_ReturnsUnauthorized()
	{
		var response = await client.PostAsJsonAsync("/api/bookings", new
		{
			venueId = "fig",
			day = "2027-01-15",
			time = "19:00",
			name = "Sam",
			email = "sam@example.com",
			guests = 2
		});

		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
	}

	[Test]
	public async Task GraphQlDiscovery_ReturnsBoundedReadShape()
	{
		var response = await client.PostAsJsonAsync("/graphql", new
		{
			query = "query($day: String!) { discovery(day: $day, skip: 0, first: 3) { totalCount items { id name times { time remaining } } } }",
			variables = new { day = "2027-01-15" }
		});
		using var payload = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());
		var discovery = payload.RootElement.GetProperty("data").GetProperty("discovery");

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(discovery.GetProperty("totalCount").GetInt32(), Is.EqualTo(1));
			Assert.That(discovery.GetProperty("items")[0].GetProperty("name").GetString(), Is.EqualTo("Fig & Field"));
		});
	}

	[Test]
	public async Task GraphQlDiscovery_RejectsPageAboveLimit()
	{
		var response = await client.PostAsJsonAsync("/graphql", new
		{
			query = "query($day: String!) { discovery(day: $day, skip: 0, first: 21) { totalCount } }",
			variables = new { day = "2027-01-15" }
		});
		using var payload = JsonDocument.Parse(await response.Content.ReadAsStreamAsync());

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(payload.RootElement.GetProperty("errors")[0].GetProperty("message").GetString(), Does.Contain("between 1 and 20"));
		});
	}

	[Test]
	public async Task Register_QueuesVerification_AndVerifyCreatesAccountCookie()
	{
		var registration = await client.PostAsJsonAsync("/api/account/register", new
		{
			name = "Sam",
			email = "sam@example.com",
			password = "correct-horse-battery"
		});
		var outbox = application.Services.GetRequiredService<CapturingEmailOutbox>();

		var verification = await client.PostAsJsonAsync("/api/account/verify-email", new { token = "verification-token" });

		Assert.Multiple(() =>
		{
			Assert.That(registration.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
			Assert.That(outbox.Messages, Has.Count.EqualTo(2));
			Assert.That(outbox.Messages[0].Subject, Is.EqualTo("Verify your Roar email"));
			Assert.That(outbox.Messages[1].Subject, Is.EqualTo("Your Roar account is ready"));
			Assert.That(verification.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
			Assert.That(verification.Headers.GetValues("Set-Cookie").Single(), Does.Contain("roar_account="));
		});
	}

	[Test]
	public async Task Login_WithWrongCredentials_ReturnsUnauthorized()
	{
		var response = await client.PostAsJsonAsync("/api/account/login", new
		{
			email = "sam@example.com",
			password = "wrong-password"
		});

		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
	}

	[Test]
	public async Task GoogleSignIn_UsesFrontendProxyCallback()
	{
		var response = await client.GetAsync("/api/account/google/sign-in");
		var location = response.Headers.Location;
		var query = QueryHelpers.ParseQuery(location?.Query ?? string.Empty);

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
			Assert.That(location?.Host, Is.EqualTo("accounts.google.com"));
			Assert.That(query["redirect_uri"].ToString(), Is.EqualTo("https://roar-app-ashen.vercel.app/api/account/google/callback"));
		});
	}

	[Test]
	public async Task Register_WhenEmailDisabled_ReturnsUnavailableWithoutQueueingEmail()
	{
		using var disabledApplication = new RoarApplication(false);
		using var disabledClient = disabledApplication.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

		var response = await disabledClient.PostAsJsonAsync("/api/account/register", new
		{
			name = "Sam",
			email = "sam@example.com",
			password = "correct-horse-battery"
		});
		var outbox = disabledApplication.Services.GetRequiredService<CapturingEmailOutbox>();

		Assert.Multiple(() =>
		{
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
			Assert.That(outbox.Messages, Is.Empty);
		});
	}

	private sealed record ClashResponse(string Message, IReadOnlyList<string> Warnings);

	private async Task SignInAsync()
	{
		var response = await client.PostAsJsonAsync("/api/account/login", new
		{
			email = "sam@example.com",
			password = "correct-horse-battery"
		});
		response.EnsureSuccessStatusCode();
	}

	private sealed class RoarApplication(bool emailEnabled = true) : WebApplicationFactory<Program>
	{
		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			builder.UseSetting("Frontend:BaseUrl", "https://roar-app-ashen.vercel.app");
			builder.UseSetting("Google:ClientId", "test-client");
			builder.UseSetting("Google:ClientSecret", "test-secret");
			builder.ConfigureServices(services =>
			{
				services.RemoveAll<IDatabaseHealth>();
				services.RemoveAll<IAvailabilityService>();
				services.RemoveAll<IBookingService>();
				services.RemoveAll<IReviewService>();
				services.RemoveAll<IRestaurantService>();
				services.RemoveAll<IAccountService>();
				services.RemoveAll<IEmailOutboxService>();
				services.RemoveAll<EmailDeliverySettings>();
				services.AddSingleton<IDatabaseHealth, ReadyHealth>();
				services.AddSingleton<IAvailabilityService, StubAvailability>();
				services.AddSingleton<IBookingService, StubBookings>();
				services.AddSingleton<IReviewService, StubReviews>();
				services.AddSingleton<IRestaurantService, StubRestaurant>();
				services.AddSingleton<IAccountService, StubAccounts>();
				services.AddSingleton(new EmailDeliverySettings(emailEnabled, "bookings@example.com", "Roar"));
				services.AddSingleton<CapturingEmailOutbox>();
				services.AddSingleton<IEmailOutboxService>(services => services.GetRequiredService<CapturingEmailOutbox>());
			});
		}
	}

	private sealed class ReadyHealth : IDatabaseHealth
	{
		public Task PingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
	}

	private sealed class StubAvailability : IAvailabilityService
	{
		public Task<ServiceResult<IReadOnlyList<ExploreVenue>>> ExploreAsync(string day, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult<IReadOnlyList<ExploreVenue>>.Ok([
				new ExploreVenue(
					DemoCatalog.Venues[0],
					[new AvailabilitySlot("19:00", 4, null)],
					4.5,
					2,
					"Tables available")
			]));
	}

	private sealed class StubBookings : IBookingService
	{
		public Task<IReadOnlyList<BookingView>> GetAsync(DinerIdentity diner, CancellationToken cancellationToken) =>
			Task.FromResult<IReadOnlyList<BookingView>>([]);

		public Task<ServiceResult> CreateAsync(CreateBookingCommand command, DinerIdentity diner, CancellationToken cancellationToken) =>
			Task.FromResult(command.ContinueWithClash
				? ServiceResult.Ok()
				: ServiceResult.Fail(ServiceError.Conflict, "Review the possible booking clash.", ["Existing Roar booking."]));

		public Task<ServiceResult> ChangeStatusAsync(string id, ChangeBookingCommand command, DinerIdentity? diner, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult.Ok());
	}

	private sealed class StubReviews : IReviewService
	{
		public Task<ServiceResult<IReadOnlyList<Review>>> GetForVenueAsync(string venueId, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult<IReadOnlyList<Review>>.Ok([]));

		public Task<ServiceResult> SaveAsync(string bookingId, SaveReviewCommand command, DinerIdentity diner, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult.Ok());
	}

	private sealed class StubRestaurant : IRestaurantService
	{
		public Task<ServiceResult<RestaurantDashboard>> GetAsync(string venueId, string day, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult<RestaurantDashboard>.Ok(new RestaurantDashboard([], [], [], [])));

		public Task<ServiceResult> ChangeOfferAsync(ChangeOfferCommand command, bool remove, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult.Ok());
	}

	private sealed class StubAccounts : IAccountService
	{
		private static readonly DinerAccount Account = new("account-1", "Sam", "sam@example.com", "hash", true, DateTimeOffset.UtcNow);

		public Task<ServiceResult<AccountRegistration>> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult<AccountRegistration>.Ok(new AccountRegistration(Account with { EmailVerified = false }, "verification-token")));

		public Task<ServiceResult<AccountVerification>> VerifyEmailAsync(string token, CancellationToken cancellationToken) =>
			Task.FromResult(token == "verification-token"
				? ServiceResult<AccountVerification>.Ok(new AccountVerification(Account, false))
				: ServiceResult<AccountVerification>.Fail(ServiceError.Invalid, "Invalid token."));

		public Task<ServiceResult<AccountRegistration>> CreateVerificationAsync(string email, CancellationToken cancellationToken) =>
			Task.FromResult(ServiceResult<AccountRegistration>.Ok(new AccountRegistration(Account with { EmailVerified = false }, "verification-token")));

		public Task<ServiceResult<DinerAccount>> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken) =>
			Task.FromResult(password == "correct-horse-battery"
				? ServiceResult<DinerAccount>.Ok(Account)
				: ServiceResult<DinerAccount>.Fail(ServiceError.Unauthorized, "Email or password is incorrect."));

		public Task<DinerAccount?> GetAsync(string accountId, CancellationToken cancellationToken) => Task.FromResult<DinerAccount?>(Account);
	}

	private sealed class CapturingEmailOutbox : IEmailOutboxService
	{
		public List<OutboundEmail> Messages { get; } = [];

		public Task<EmailMessage> QueueAndSendAsync(OutboundEmail email, CancellationToken cancellationToken)
		{
			Messages.Add(email);
			return Task.FromResult(new EmailMessage
			{
				IdempotencyKey = email.IdempotencyKey,
				ToEmail = email.ToEmail,
				ToName = email.ToName,
				FromEmail = "bookings@example.com",
				FromName = "Roar",
				Subject = email.Subject,
				HtmlBody = email.HtmlBody,
				TextBody = email.TextBody,
				Status = EmailDeliveryStatus.Sent
			});
		}

		public Task<int> RetryDueAsync(CancellationToken cancellationToken) => Task.FromResult(0);
	}
}
