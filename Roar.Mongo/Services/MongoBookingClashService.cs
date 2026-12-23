namespace Roar.Mongo;

public sealed class MongoBookingClashService(
	MongoSlotStore store,
	ExternalReservationSettings externalReservations,
	ICalendarClashChecker calendar) : IBookingClashService
{
	public async Task<IReadOnlyList<string>> FindAsync(CreateBookingCommand command, DinerIdentity diner, CancellationToken cancellationToken)
	{
		var requested = BookingRules.Window(command.Day!, command.Time!);
		var warnings = new List<string>();
		foreach (var slot in await store.ForOwnersAsync(diner.Owners, cancellationToken))
		{
			if (BookingRules.HasActiveRoarClash(slot, requested, diner.Owners))
			{
				var venue = DemoCatalog.Venues.Single(item => item.Id == slot.VenueId);
				warnings.Add($"You already have a Roar booking at {venue.Name} at {slot.Time}.");
			}
		}

		if (diner.VerifiedEmail is not null && externalReservations.Reservations.Any(booking =>
			BookingRules.HasExternalDiaryClash(booking, command.VenueId!, diner.VerifiedEmail, requested)))
		{
			warnings.Add("The restaurant’s imported diary shows an overlapping reservation for your verified email.");
		}

		var calendarWarning = await calendar.CheckAsync(requested, cancellationToken);
		if (calendarWarning is not null)
			warnings.Add(calendarWarning);

		return warnings;
	}
}
