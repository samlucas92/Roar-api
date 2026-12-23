namespace Roar.Mongo;

public sealed class MongoAvailabilityService(MongoSlotStore store) : IAvailabilityService
{
	private readonly ReviewReader reviews = new(store);

	public async Task<ServiceResult<IReadOnlyList<ExploreVenue>>> ExploreAsync(string day, CancellationToken cancellationToken)
	{
		if (!DemoCatalog.ValidDate(day))
			return ServiceResult<IReadOnlyList<ExploreVenue>>.Fail(ServiceError.Invalid, "Choose a valid date.");

		var slots = (await store.BetweenAsync(day, day, cancellationToken)).ToDictionary(slot => slot.Id);
		var venues = new List<ExploreVenue>();
		foreach (var venue in DemoCatalog.Venues)
		{
			var feedback = await reviews.ForVenueAsync(venue.Id, cancellationToken);
			var times = DemoCatalog.Times.Select(time =>
			{
				var slot = slots.GetValueOrDefault(ServiceSlot.Key(venue.Id, day, time));
				var future = DemoCatalog.IsFuture(day, time);
				return new AvailabilitySlot(time, future ? venue.Capacity - DemoCatalog.Used(venue, day, time, slot) : 0, future ? slot?.Offer : null);
			}).ToArray();
			venues.Add(new ExploreVenue(venue, times, feedback.Average(review => review.Rating), feedback.Length, ServiceHelpers.Demand(venue, day, slots)));
		}
		return ServiceResult<IReadOnlyList<ExploreVenue>>.Ok(venues);
	}
}
