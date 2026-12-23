using MongoDB.Bson;
using MongoDB.Driver;
using NUnit.Framework;
using Roar.Mongo;

namespace Roar.Tests.Integration;

public sealed class MongoPersistenceTests
{
	private static IMongoDatabase CreateDatabase()
	{
		var connection = Environment.GetEnvironmentVariable("ROAR_TEST_MONGO_CONNECTION");
		if (string.IsNullOrWhiteSpace(connection))
			Assert.Ignore("Set ROAR_TEST_MONGO_CONNECTION to an isolated MongoDB server to run persistence integration tests.");
		return new MongoClient(connection).GetDatabase("roar_tests_" + Guid.NewGuid().ToString("N"));
	}

	[Test]
	public async Task ExistingPrototypeDocument_LoadsThroughNewMapping()
	{
		var database = CreateDatabase();
		try
		{
			await database.GetCollection<BsonDocument>("serviceSlots").InsertOneAsync(new BsonDocument
			{
				["_id"] = "fig/2027-01-15/18:00",
				["VenueId"] = "fig",
				["Day"] = "2027-01-15",
				["Time"] = "18:00",
				["Version"] = 1,
				["Bookings"] = new BsonArray
				{
					new BsonDocument
					{
						["Id"] = "legacy-booking",
						["Owner"] = "legacy-owner",
						["Name"] = "Legacy Guest",
						["Guests"] = 2,
						["Status"] = "Confirmed",
						["Offer"] = BsonNull.Value,
						["Review"] = BsonNull.Value
					}
				},
				["Offer"] = BsonNull.Value
			});
			var service = new MongoBookingService(new MongoSlotStore(database), new NoClashes(), new NoEmails());

			var bookings = await service.GetAsync(new DinerIdentity(["legacy-owner"], null), CancellationToken.None);

			Assert.That(bookings.Single().Id, Is.EqualTo("legacy-booking"));
		}
		finally
		{
			await database.Client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
		}
	}

	[Test]
	public async Task SimultaneousCheckout_DoesNotOverbookSlot()
	{
		var database = CreateDatabase();
		try
		{
			var service = new MongoBookingService(new MongoSlotStore(database), new NoClashes(), new NoEmails());
			var day = DemoCatalog.DateKey(DemoCatalog.Today.AddDays(10));
			var attempts = Enumerable.Range(0, 20).Select(index => service.CreateAsync(
				new CreateBookingCommand("fig", day, "17:00", $"Guest {index}", 1, true),
				new DinerIdentity([$"owner-{index}"], null),
				CancellationToken.None));

			var results = await Task.WhenAll(attempts);
			var confirmed = results.Count(result => result.Succeeded);

			Assert.Multiple(() =>
			{
				Assert.That(confirmed, Is.GreaterThan(0));
				Assert.That(confirmed, Is.LessThan(DemoCatalog.Venues.Single(venue => venue.Id == "fig").Capacity));
				Assert.That(results.Count(result => result.Error == ServiceError.Conflict), Is.GreaterThan(0));
			});
		}
		finally
		{
			await database.Client.DropDatabaseAsync(database.DatabaseNamespace.DatabaseName);
		}
	}

	private sealed class NoClashes : IBookingClashService
	{
		public Task<IReadOnlyList<string>> FindAsync(CreateBookingCommand command, DinerIdentity diner, CancellationToken cancellationToken) =>
			Task.FromResult<IReadOnlyList<string>>([]);
	}

	private sealed class NoEmails : IBookingEmailNotifier
	{
		public Task ConfirmationAsync(Booking booking, Venue venue, string day, string time, CancellationToken cancellationToken) => Task.CompletedTask;

		public Task CancellationAsync(Booking booking, Venue venue, string day, string time, CancellationToken cancellationToken) => Task.CompletedTask;
	}
}
