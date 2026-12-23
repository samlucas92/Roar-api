using MongoDB.Bson.Serialization.Attributes;

namespace Roar.Mongo;

[BsonIgnoreExtraElements]
internal sealed class MongoServiceSlot
{
	[BsonId]
	public required string Id { get; init; }
	public required string VenueId { get; init; }
	public required string Day { get; init; }
	public required string Time { get; init; }
	public int Version { get; set; }
	public List<MongoBooking> Bookings { get; init; } = [];
	public string? Offer { get; set; }
}

[BsonIgnoreExtraElements]
internal sealed class MongoBooking
{
	public required string Id { get; init; }
	public required string Owner { get; init; }
	public required string Name { get; init; }
	public string Email { get; init; } = string.Empty;
	public int Guests { get; init; }
	public required string Status { get; init; }
	public string? Offer { get; init; }
	public MongoReview? Review { get; init; }
}

[BsonIgnoreExtraElements]
internal sealed class MongoReview
{
	public required string Name { get; init; }
	public int Rating { get; init; }
	public required string Comment { get; init; }
	public bool Sample { get; init; }
}

internal static class MongoMappings
{
	public static ServiceSlot ToDomain(this MongoServiceSlot slot) => new()
	{
		Id = slot.Id,
		VenueId = slot.VenueId,
		Day = slot.Day,
		Time = slot.Time,
		Version = slot.Version,
		Offer = slot.Offer,
		Bookings = slot.Bookings.Select(booking => new Booking(
			booking.Id,
			booking.Owner,
			booking.Name,
			booking.Guests,
			booking.Status,
			booking.Offer,
			booking.Review is null ? null : new Review(booking.Review.Name, booking.Review.Rating, booking.Review.Comment, booking.Review.Sample),
			booking.Email)).ToList()
	};

	public static MongoServiceSlot ToMongo(this ServiceSlot slot) => new()
	{
		Id = slot.Id,
		VenueId = slot.VenueId,
		Day = slot.Day,
		Time = slot.Time,
		Version = slot.Version,
		Offer = slot.Offer,
		Bookings = slot.Bookings.Select(booking => new MongoBooking
		{
			Id = booking.Id,
			Owner = booking.Owner,
			Name = booking.Name,
			Email = booking.Email,
			Guests = booking.Guests,
			Status = booking.Status,
			Offer = booking.Offer,
			Review = booking.Review is null ? null : new MongoReview
			{
				Name = booking.Review.Name,
				Rating = booking.Review.Rating,
				Comment = booking.Review.Comment,
				Sample = booking.Review.Sample
			}
		}).ToList()
	};
}
