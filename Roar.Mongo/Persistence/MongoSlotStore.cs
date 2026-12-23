using MongoDB.Driver;

namespace Roar.Mongo;

public sealed class MongoSlotStore(IMongoDatabase database) : IDatabaseHealth
{
	private readonly IMongoCollection<MongoServiceSlot> slots = database.GetCollection<MongoServiceSlot>("serviceSlots");

	internal async Task<List<ServiceSlot>> BetweenAsync(string start, string end, CancellationToken cancellationToken) =>
		(await slots.Find(Builders<MongoServiceSlot>.Filter.Gte(slot => slot.Day, start) & Builders<MongoServiceSlot>.Filter.Lte(slot => slot.Day, end)).ToListAsync(cancellationToken))
			.Select(slot => slot.ToDomain()).ToList();

	internal async Task<List<ServiceSlot>> ForOwnersAsync(IReadOnlyList<string> owners, CancellationToken cancellationToken) =>
		(await slots.Find(slot => slot.Bookings.Any(booking => owners.Contains(booking.Owner))).ToListAsync(cancellationToken))
			.Select(slot => slot.ToDomain()).ToList();

	internal async Task<List<ServiceSlot>> WithFeedbackAsync(string venueId, CancellationToken cancellationToken) =>
		(await slots.Find(slot => slot.VenueId == venueId && slot.Bookings.Any(booking => booking.Review != null)).ToListAsync(cancellationToken))
			.Select(slot => slot.ToDomain()).ToList();

	internal async Task<List<ServiceSlot>> WithOffersAsync(string venueId, CancellationToken cancellationToken) =>
		(await slots.Find(Builders<MongoServiceSlot>.Filter.Eq(slot => slot.VenueId, venueId) &
			Builders<MongoServiceSlot>.Filter.Gte(slot => slot.Day, DemoCatalog.DateKey(DemoCatalog.Today)) &
			Builders<MongoServiceSlot>.Filter.Ne(slot => slot.Offer, null)).ToListAsync(cancellationToken))
			.Select(slot => slot.ToDomain()).ToList();

	internal async Task<ServiceResult> ChangeAsync(
		string venueId,
		string day,
		string time,
		Func<ServiceSlot, ServiceResult> update,
		CancellationToken cancellationToken)
	{
		var id = ServiceSlot.Key(venueId, day, time);
		for (var attempt = 0; attempt < 12; attempt++)
		{
			var existing = await slots.Find(slot => slot.Id == id).FirstOrDefaultAsync(cancellationToken);
			var slot = existing?.ToDomain() ?? new ServiceSlot { Id = id, VenueId = venueId, Day = day, Time = time };
			var result = update(slot);
			if (!result.Succeeded)
				return result;

			var previousVersion = slot.Version++;
			var replacement = slot.ToMongo();
			if (existing is not null)
			{
				var replaced = await slots.ReplaceOneAsync(
					stored => stored.Id == id && stored.Version == previousVersion,
					replacement,
					cancellationToken: cancellationToken);
				if (replaced.MatchedCount == 1)
					return ServiceResult.Ok();
				continue;
			}

			try
			{
				await slots.InsertOneAsync(replacement, cancellationToken: cancellationToken);
				return ServiceResult.Ok();
			}
			catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
			{
				// Another request created the slot; retry against its version.
			}
		}

		return ServiceResult.Fail(ServiceError.Conflict, "This time is being updated. Please try again.");
	}

	public async Task PingAsync(CancellationToken cancellationToken) =>
		await database.RunCommandAsync<MongoDB.Bson.BsonDocument>("{ ping: 1 }", cancellationToken: cancellationToken);
}
