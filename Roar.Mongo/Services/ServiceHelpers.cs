namespace Roar.Mongo;

internal static class ServiceHelpers
{
	public static string Demand(Venue venue, string day, Dictionary<string, ServiceSlot> slots)
	{
		var peak = DemoCatalog.Times[3..7].Max(time => DemoCatalog.SimulatedDemand(venue, day, time, slots.GetValueOrDefault(ServiceSlot.Key(venue.Id, day, time))));
		return peak >= venue.Capacity ? "Peak full" : peak * 4 >= venue.Capacity * 3 ? "Busy at peak" : "Tables available";
	}

	public static BookingView BookingView(ServiceSlot slot, Booking booking, bool includeReview = true) =>
		new(booking.Id, slot.VenueId, DemoCatalog.FindVenue(slot.VenueId)!.Name, slot.Day, slot.Time, booking.Name, booking.Guests, booking.Status, booking.Offer, includeReview ? booking.Review : null, DemoCatalog.IsFuture(slot.Day, slot.Time), booking.Email);
}
