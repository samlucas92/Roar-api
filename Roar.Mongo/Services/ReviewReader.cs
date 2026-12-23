namespace Roar.Mongo;

internal sealed class ReviewReader(MongoSlotStore store)
{
	public async Task<Review[]> ForVenueAsync(string venueId, CancellationToken cancellationToken) =>
		(await store.WithFeedbackAsync(venueId, cancellationToken))
			.OrderByDescending(slot => slot.Day)
			.ThenByDescending(slot => slot.Time)
			.SelectMany(slot => slot.Bookings.Where(booking => booking.Review is not null).Select(booking => booking.Review!))
			.Concat(DemoCatalog.SampleReviews[venueId])
			.ToArray();
}
