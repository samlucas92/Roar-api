namespace Roar.Mongo;

public sealed class MongoReviewService(MongoSlotStore store) : IReviewService
{
	private readonly ReviewReader reviews = new(store);

	public async Task<ServiceResult<IReadOnlyList<Review>>> GetForVenueAsync(string venueId, CancellationToken cancellationToken) =>
		DemoCatalog.FindVenue(venueId) is null
			? ServiceResult<IReadOnlyList<Review>>.Fail(ServiceError.NotFound, "Restaurant not found.")
			: ServiceResult<IReadOnlyList<Review>>.Ok(await reviews.ForVenueAsync(venueId, cancellationToken));

	public Task<ServiceResult> SaveAsync(string bookingId, SaveReviewCommand command, DinerIdentity diner, CancellationToken cancellationToken)
	{
		var venue = DemoCatalog.FindVenue(command.VenueId);
		var comment = command.Comment?.Trim();
		if (venue is null || !DemoCatalog.ValidSlot(command.Day, command.Time) || command.Rating is < 1 or > 5 || comment is not { Length: >= 1 and <= 600 })
			return Task.FromResult(ServiceResult.Fail(ServiceError.Invalid, "Choose a rating and enter a review of up to 600 characters."));

		return store.ChangeAsync(venue.Id, command.Day!, command.Time!, slot =>
		{
			var index = slot.Bookings.FindIndex(booking => booking.Id == bookingId && diner.Owners.Contains(booking.Owner));
			if (index < 0)
				return ServiceResult.Fail(ServiceError.NotFound);
			var booking = slot.Bookings[index];
			if (booking.Status != "Seated")
				return ServiceResult.Fail(ServiceError.Conflict, "The restaurant needs to mark this booking as seated before you can review it.");
			var firstName = booking.Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)[0];
			slot.Bookings[index] = booking with { Review = new Review(firstName, command.Rating, comment) };
			return ServiceResult.Ok();
		}, cancellationToken);
	}
}
