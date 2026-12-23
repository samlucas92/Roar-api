using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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

	private sealed record ClashResponse(string Message, IReadOnlyList<string> Warnings);

	private sealed class RoarApplication : WebApplicationFactory<Program>
	{
		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			builder.ConfigureServices(services =>
			{
				services.RemoveAll<IDatabaseHealth>();
				services.RemoveAll<IAvailabilityService>();
				services.RemoveAll<IBookingService>();
				services.RemoveAll<IReviewService>();
				services.RemoveAll<IRestaurantService>();
				services.AddSingleton<IDatabaseHealth, ReadyHealth>();
				services.AddSingleton<IAvailabilityService, StubAvailability>();
				services.AddSingleton<IBookingService, StubBookings>();
				services.AddSingleton<IReviewService, StubReviews>();
				services.AddSingleton<IRestaurantService, StubRestaurant>();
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
}
