namespace Roar;

public enum ServiceError
{
	None,
	Invalid,
	NotFound,
	Conflict,
	Unauthorized
}

public sealed record ServiceResult(ServiceError Error = ServiceError.None, string? Message = null, IReadOnlyList<string>? Warnings = null)
{
	public bool Succeeded => Error == ServiceError.None;
	public static ServiceResult Ok() => new();
	public static ServiceResult Fail(ServiceError error, string? message = null, IReadOnlyList<string>? warnings = null) => new(error, message, warnings);
}

public sealed record ServiceResult<T>(T? Value, ServiceError Error = ServiceError.None, string? Message = null)
{
	public bool Succeeded => Error == ServiceError.None;
	public static ServiceResult<T> Ok(T value) => new(value);
	public static ServiceResult<T> Fail(ServiceError error, string message) => new(default, error, message);
}

public sealed record CreateBookingCommand(string? VenueId, string? Day, string? Time, string? Name, int Guests, bool ContinueWithClash = false, string? Email = null);
public sealed record ChangeBookingCommand(string? VenueId, string? Day, string? Time, string? Action);
public sealed record SaveReviewCommand(string? VenueId, string? Day, string? Time, int Rating, string? Comment);
public sealed record ChangeOfferCommand(string? VenueId, string? Day, string? Time, string? Title);
public sealed record RegisterAccountCommand(string? Name, string? Email, string? Password);
public sealed record AccountRegistration(DinerAccount Account, string VerificationToken);
public sealed record AccountVerification(DinerAccount Account, bool AlreadyVerified);

public sealed record AvailabilitySlot(string Time, int Remaining, string? Offer);
public sealed record ExploreVenue(Venue Venue, IReadOnlyList<AvailabilitySlot> Times, double Rating, int ReviewCount, string Demand);
public sealed record BookingView(string Id, string VenueId, string VenueName, string Day, string Time, string Name, int Guests, string Status, string? Offer, Review? Review, bool Upcoming, string Email = "");
public sealed record DemandVenue(string VenueId, string Status);
public sealed record DemandDay(string Day, IReadOnlyList<DemandVenue> Venues);
public sealed record PublishedOffer(string Day, string Time, string? Title);
public sealed record RestaurantDashboard(IReadOnlyList<BookingView> Reservations, IReadOnlyList<DemandDay> Demand, IReadOnlyList<PublishedOffer> Offers, IReadOnlyList<Review> Reviews);
