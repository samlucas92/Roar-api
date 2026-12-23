using System.Globalization;

namespace Roar.Mongo;

public sealed class MongoRestaurantService(MongoSlotStore store) : IRestaurantService
{
	private readonly ReviewReader reviews = new(store);

	public async Task<ServiceResult<RestaurantDashboard>> GetAsync(string venueId, string day, CancellationToken cancellationToken)
	{
		if (DemoCatalog.FindVenue(venueId) is null || !DemoCatalog.ValidDate(day))
			return ServiceResult<RestaurantDashboard>.Fail(ServiceError.Invalid, "Choose a restaurant and valid service date.");

		var serviceDay = DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
		var end = DemoCatalog.DateKey(serviceDay.AddDays(6));
		var slots = (await store.BetweenAsync(day, end, cancellationToken)).ToDictionary(slot => slot.Id);
		var reservations = slots.Values.Where(slot => slot.VenueId == venueId && slot.Day == day)
			.SelectMany(slot => slot.Bookings.Select(booking => ServiceHelpers.BookingView(slot, booking, false)))
			.OrderBy(booking => booking.Time).ToArray();
		var demand = Enumerable.Range(0, 7).Select(offset =>
		{
			var date = DemoCatalog.DateKey(serviceDay.AddDays(offset));
			return new DemandDay(date, DemoCatalog.Venues.Select(venue => new DemandVenue(venue.Id, ServiceHelpers.Demand(venue, date, slots))).ToArray());
		}).ToArray();
		var offers = (await store.WithOffersAsync(venueId, cancellationToken)).Where(slot => DemoCatalog.IsFuture(slot.Day, slot.Time))
			.OrderBy(slot => slot.Day).ThenBy(slot => slot.Time).Select(slot => new PublishedOffer(slot.Day, slot.Time, slot.Offer)).ToArray();
		return ServiceResult<RestaurantDashboard>.Ok(new RestaurantDashboard(reservations, demand, offers, await reviews.ForVenueAsync(venueId, cancellationToken)));
	}

	public Task<ServiceResult> ChangeOfferAsync(ChangeOfferCommand command, bool remove, CancellationToken cancellationToken)
	{
		var venue = DemoCatalog.FindVenue(command.VenueId);
		var title = command.Title?.Trim();
		if (venue is null || !DemoCatalog.ValidSlot(command.Day, command.Time) || (!remove && title is not { Length: >= 1 and <= 100 }))
			return Task.FromResult(ServiceResult.Fail(ServiceError.Invalid, "Choose a valid restaurant and time, and enter an offer of up to 100 characters."));

		return store.ChangeAsync(venue.Id, command.Day!, command.Time!, slot =>
		{
			if (!remove && !DemoCatalog.IsFuture(slot.Day, slot.Time))
				return ServiceResult.Fail(ServiceError.Invalid, "Choose a time in the future.");
			if (remove && slot.Offer is null)
				return ServiceResult.Ok();
			slot.Offer = remove ? null : title;
			return ServiceResult.Ok();
		}, cancellationToken);
	}
}
