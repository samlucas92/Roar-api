using System.Globalization;

namespace Roar;

public sealed record Venue(string Id, string Name, string Area, string Cuisine, string Price, string Image, string Description, int Capacity, int DemandOffset);
public sealed record Review(string Name, int Rating, string Comment, bool Sample = false);
public sealed record Booking(string Id, string Owner, string Name, int Guests, string Status, string? Offer, Review? Review = null, string Email = "");
public sealed record DinerAccount(string Id, string Name, string Email, string PasswordHash, bool EmailVerified, DateTimeOffset CreatedAt, DateTimeOffset? EmailVerifiedAt = null);

public enum EmailDeliveryStatus
{
	Pending,
	Sending,
	Sent,
	Failed
}

public sealed class EmailMessage
{
	public string Id { get; init; } = Guid.NewGuid().ToString("N");
	public required string IdempotencyKey { get; init; }
	public string Provider { get; init; } = "Resend";
	public EmailDeliveryStatus Status { get; set; } = EmailDeliveryStatus.Pending;
	public required string ToEmail { get; init; }
	public string? ToName { get; init; }
	public required string FromEmail { get; init; }
	public string? FromName { get; init; }
	public required string Subject { get; init; }
	public required string HtmlBody { get; init; }
	public required string TextBody { get; init; }
	public int Attempts { get; set; }
	public string? ProviderMessageId { get; set; }
	public string? FailureReason { get; set; }
	public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset? SentAt { get; set; }
	public DateTimeOffset? NextAttemptAt { get; set; }
}

public sealed class ServiceSlot
{
	public required string Id { get; init; }
	public required string VenueId { get; init; }
	public required string Day { get; init; }
	public required string Time { get; init; }
	public int Version { get; set; }
	public List<Booking> Bookings { get; init; } = [];
	public string? Offer { get; set; }

	public static string Key(string venueId, string day, string time) => $"{venueId}/{day}/{time}";
}

public sealed record DinerIdentity(IReadOnlyList<string> Owners, string? VerifiedEmail);
public sealed record OutboundEmail(string ToEmail, string? ToName, string Subject, string HtmlBody, string TextBody, string IdempotencyKey);
public sealed record EmailSendResult(bool Succeeded, string? ProviderMessageId, string? FailureReason);
public sealed record ExternalReservation(string VenueId, string Email, DateTimeOffset Start, DateTimeOffset End);
public sealed record ExternalReservationSettings(IReadOnlyList<ExternalReservation> Reservations);
public sealed record BookingWindow(DateTimeOffset Start, DateTimeOffset End)
{
	public bool Overlaps(BookingWindow other) => Start < other.End && other.Start < End;
}

public static class BookingRules
{
	public static readonly TimeSpan Duration = TimeSpan.FromMinutes(90);
	private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

	public static BookingWindow Window(string day, string time)
	{
		var local = DateTime.ParseExact(day + "T" + time, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
		var start = new DateTimeOffset(local, London.GetUtcOffset(local));
		return new BookingWindow(start, start + Duration);
	}

	public static bool HasActiveRoarClash(ServiceSlot slot, BookingWindow requested, IReadOnlyList<string> owners) =>
		requested.Overlaps(Window(slot.Day, slot.Time)) &&
		slot.Bookings.Any(booking => owners.Contains(booking.Owner) && booking.Status != "Cancelled");

	public static bool HasExternalDiaryClash(
		ExternalReservation reservation,
		string venueId,
		string verifiedEmail,
		BookingWindow requested) =>
		reservation.VenueId == venueId &&
		string.Equals(reservation.Email, verifiedEmail, StringComparison.OrdinalIgnoreCase) &&
		reservation.End > reservation.Start &&
		requested.Overlaps(new BookingWindow(reservation.Start, reservation.End));
}

public static class DemoCatalog
{
	public static readonly Venue[] Venues =
	[
		new("fig", "Fig & Field", "Uplands", "Italian", "££", "italian.jpg", "Handmade pasta and a neighbourhood wine list.", 14, 0),
		new("tide", "The Tide Room", "Marina", "Seafood", "£££", "coast.jpg", "Welsh seafood with a view across the marina.", 16, 3),
		new("ember", "Ember House", "City Centre", "Steakhouse", "£££", "steak.jpg", "Fire-cooked steaks and a menu made for sharing.", 14, 1)
	];

	public static readonly Dictionary<string, Review[]> SampleReviews = new()
	{
		["fig"] =
		[
			new("Ellie", 5, "Loved the fresh pasta. The staff helped us pick a lovely red to go with it.", true),
			new("Rhys", 4, "Cosy room and great tiramisu. We’d book an earlier table next time.", true)
		],
		["tide"] = [new("Megan", 5, "The mussels were excellent and we had a lovely view over the marina.", true)],
		["ember"] = [new("Dan", 4, "Steak cooked exactly as ordered. The peppercorn sauce was a highlight.", true)]
	};

	public static readonly string[] Times = ["17:00", "17:30", "18:00", "18:30", "19:00", "19:30", "20:00", "20:30", "21:00"];
	private static readonly int[] PeriodDemand = [2, 3, 4, 7, 9, 8, 5, 3, 2];
	private static readonly int[] DayDemand = [1, 0, -1, 0, 1, 4, 5];
	private static readonly TimeZoneInfo London = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

	public static DateTimeOffset LocalNow => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, London);
	public static DateOnly Today => DateOnly.FromDateTime(LocalNow.DateTime);
	public static bool ValidDate(string? day) => DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && date <= Today.AddDays(97);
	public static string DateKey(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	public static bool IsFuture(string day, string time) =>
		string.CompareOrdinal(day + "T" + time, LocalNow.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture)) > 0;

	public static Venue? FindVenue(string? id) => Venues.FirstOrDefault(venue => venue.Id == id);
	public static bool ValidSlot(string? day, string? time) => ValidDate(day) && Times.Contains(time);

	public static int Used(ServiceSlot? slot) =>
		slot?.Bookings.Where(booking => booking.Status != "Cancelled").Sum(booking => booking.Guests) ?? 0;

	public static int SimulatedDemand(Venue venue, string day, string time, ServiceSlot? slot)
	{
		var weekday = (int)DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayOfWeek;
		var baseline = Math.Clamp(PeriodDemand[Array.IndexOf(Times, time)] + DayDemand[weekday] + venue.DemandOffset, 0, venue.Capacity);
		return baseline + Used(slot);
	}
}
