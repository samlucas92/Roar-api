namespace Roar.Mongo;

public sealed class MongoBookingService(MongoSlotStore store, IBookingClashService clashes) : IBookingService
{
	public async Task<IReadOnlyList<BookingView>> GetAsync(DinerIdentity diner, CancellationToken cancellationToken) =>
		(await store.ForOwnersAsync(diner.Owners, cancellationToken))
			.SelectMany(slot => slot.Bookings.Where(booking => diner.Owners.Contains(booking.Owner)).Select(booking => ServiceHelpers.BookingView(slot, booking)))
			.OrderBy(booking => booking.Day)
			.ThenBy(booking => booking.Time)
			.ToArray();

	public async Task<ServiceResult> CreateAsync(CreateBookingCommand command, DinerIdentity diner, CancellationToken cancellationToken)
	{
		var venue = DemoCatalog.FindVenue(command.VenueId);
		var name = command.Name?.Trim();
		if (venue is null || !DemoCatalog.ValidSlot(command.Day, command.Time) || name is not { Length: >= 1 and <= 80 } || command.Guests is < 1 or > 8)
			return ServiceResult.Fail(ServiceError.Invalid, "Choose a restaurant, date, time, name and a party of 1 to 8 guests.");

		if (!command.ContinueWithClash)
		{
			var warnings = await clashes.FindAsync(command, diner, cancellationToken);
			if (warnings.Count > 0)
				return ServiceResult.Fail(ServiceError.Conflict, "Review the possible booking clash.", warnings);
		}

		var id = Guid.NewGuid().ToString("N");
		return await store.ChangeAsync(venue.Id, command.Day!, command.Time!, slot =>
		{
			if (!DemoCatalog.IsFuture(slot.Day, slot.Time) || DemoCatalog.Used(venue, slot.Day, slot.Time, slot) + command.Guests > venue.Capacity)
				return ServiceResult.Fail(ServiceError.Conflict, "That time is no longer available. Please choose another.");
			slot.Bookings.Add(new Booking(id, diner.Owners[diner.Owners.Count - 1], name, command.Guests, "Confirmed", slot.Offer));
			return ServiceResult.Ok();
		}, cancellationToken);
	}

	public Task<ServiceResult> ChangeStatusAsync(string id, ChangeBookingCommand command, DinerIdentity? diner, CancellationToken cancellationToken)
	{
		var venue = DemoCatalog.FindVenue(command.VenueId);
		var next = command.Action switch
		{
			"cancel" => "Cancelled",
			"seat" when diner is null => "Seated",
			_ => null
		};
		if (venue is null || !DemoCatalog.ValidSlot(command.Day, command.Time) || next is null)
			return Task.FromResult(ServiceResult.Fail(ServiceError.Invalid, "Choose a valid booking action."));

		return store.ChangeAsync(venue.Id, command.Day!, command.Time!, slot =>
		{
			var index = slot.Bookings.FindIndex(booking => booking.Id == id && (diner is null || diner.Owners.Contains(booking.Owner)));
			if (index < 0)
				return ServiceResult.Fail(ServiceError.NotFound);
			var booking = slot.Bookings[index];
			if (booking.Status == next)
				return ServiceResult.Ok();
			if (booking.Status != "Confirmed" || (diner is not null && !DemoCatalog.IsFuture(slot.Day, slot.Time)))
				return ServiceResult.Fail(ServiceError.Conflict, "This booking can no longer be changed.");
			slot.Bookings[index] = booking with { Status = next };
			return ServiceResult.Ok();
		}, cancellationToken);
	}
}
