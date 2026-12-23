using MongoDB.Bson.Serialization.Attributes;

namespace Roar.Mongo;

[BsonIgnoreExtraElements]
internal sealed class MongoDinerAccount
{
	[BsonId]
	public required string Id { get; init; }
	public required string Name { get; init; }
	public required string Email { get; init; }
	public required string NormalizedEmail { get; init; }
	public required string PasswordHash { get; init; }
	public bool EmailVerified { get; set; }
	public DateTimeOffset CreatedAt { get; init; }
	public DateTimeOffset? EmailVerifiedAt { get; set; }

	public DinerAccount ToDomain() => new(Id, Name, Email, PasswordHash, EmailVerified, CreatedAt, EmailVerifiedAt);
}

[BsonIgnoreExtraElements]
internal sealed class MongoEmailVerification
{
	[BsonId]
	public required string Id { get; init; }
	public required string AccountId { get; init; }
	public required string TokenHash { get; init; }
	public DateTimeOffset ExpiresAt { get; init; }
	public DateTimeOffset? UsedAt { get; set; }
}

[BsonIgnoreExtraElements]
internal sealed class MongoEmailMessage
{
	[BsonId]
	public required string Id { get; init; }
	public required string IdempotencyKey { get; init; }
	public string Provider { get; init; } = "Resend";
	public EmailDeliveryStatus Status { get; set; }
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
	public DateTimeOffset CreatedAt { get; init; }
	public DateTimeOffset UpdatedAt { get; set; }
	public DateTimeOffset? SentAt { get; set; }
	public DateTimeOffset? NextAttemptAt { get; set; }

	public EmailMessage ToDomain() => new()
	{
		Id = Id,
		IdempotencyKey = IdempotencyKey,
		Provider = Provider,
		Status = Status,
		ToEmail = ToEmail,
		ToName = ToName,
		FromEmail = FromEmail,
		FromName = FromName,
		Subject = Subject,
		HtmlBody = HtmlBody,
		TextBody = TextBody,
		Attempts = Attempts,
		ProviderMessageId = ProviderMessageId,
		FailureReason = FailureReason,
		CreatedAt = CreatedAt,
		UpdatedAt = UpdatedAt,
		SentAt = SentAt,
		NextAttemptAt = NextAttemptAt
	};
}
