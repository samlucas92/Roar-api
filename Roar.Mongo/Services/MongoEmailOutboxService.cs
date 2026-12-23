using MongoDB.Driver;

namespace Roar.Mongo;

public sealed class MongoEmailOutboxService(IMongoDatabase database, IEmailSender sender, EmailDeliverySettings settings) : IEmailOutboxService
{
	private readonly IMongoCollection<MongoEmailMessage> messages = database.GetCollection<MongoEmailMessage>("emailOutbox");

	public async Task<EmailMessage> QueueAndSendAsync(OutboundEmail email, CancellationToken cancellationToken)
	{
		await EnsureIndexAsync(cancellationToken);
		var existing = await messages.Find(item => item.IdempotencyKey == email.IdempotencyKey).FirstOrDefaultAsync(cancellationToken);
		if (existing is null)
		{
			existing = new MongoEmailMessage
			{
				Id = Guid.NewGuid().ToString("N"),
				IdempotencyKey = email.IdempotencyKey,
				Status = EmailDeliveryStatus.Pending,
				ToEmail = email.ToEmail,
				ToName = email.ToName,
				FromEmail = settings.FromEmail,
				FromName = settings.FromName,
				Subject = email.Subject,
				HtmlBody = email.HtmlBody,
				TextBody = email.TextBody,
				CreatedAt = DateTimeOffset.UtcNow,
				UpdatedAt = DateTimeOffset.UtcNow
			};
			try
			{
				await messages.InsertOneAsync(existing, cancellationToken: cancellationToken);
			}
			catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
			{
				existing = await messages.Find(item => item.IdempotencyKey == email.IdempotencyKey).FirstAsync(cancellationToken);
			}
		}
		return await SendAsync(existing.Id, cancellationToken);
	}

	public async Task<int> RetryDueAsync(CancellationToken cancellationToken)
	{
		var now = DateTimeOffset.UtcNow;
		await messages.UpdateManyAsync(
			item => item.Status == EmailDeliveryStatus.Sending && item.UpdatedAt < now.AddMinutes(-10),
			Builders<MongoEmailMessage>.Update
				.Set(item => item.Status, EmailDeliveryStatus.Failed)
				.Set(item => item.FailureReason, "Delivery attempt was interrupted and will be retried.")
				.Set(item => item.NextAttemptAt, now)
				.Set(item => item.UpdatedAt, now),
			cancellationToken: cancellationToken);
		var due = await messages.Find(item => item.Status == EmailDeliveryStatus.Failed && (item.NextAttemptAt == null || item.NextAttemptAt <= now))
			.SortBy(item => item.NextAttemptAt).Limit(20).ToListAsync(cancellationToken);
		foreach (var message in due)
			await SendAsync(message.Id, cancellationToken);
		return due.Count;
	}

	private async Task<EmailMessage> SendAsync(string id, CancellationToken cancellationToken)
	{
		var claimed = await messages.FindOneAndUpdateAsync(
			item => item.Id == id && item.Status != EmailDeliveryStatus.Sent && item.Status != EmailDeliveryStatus.Sending,
			Builders<MongoEmailMessage>.Update
				.Set(item => item.Status, EmailDeliveryStatus.Sending)
				.Set(item => item.UpdatedAt, DateTimeOffset.UtcNow)
				.Set(item => item.FailureReason, null)
				.Inc(item => item.Attempts, 1),
			new FindOneAndUpdateOptions<MongoEmailMessage> { ReturnDocument = ReturnDocument.After },
			cancellationToken);
		if (claimed is null)
			return (await messages.Find(item => item.Id == id).FirstAsync(cancellationToken)).ToDomain();

		var result = await sender.SendAsync(claimed.ToDomain(), cancellationToken);
		var now = DateTimeOffset.UtcNow;
		claimed.Status = result.Succeeded ? EmailDeliveryStatus.Sent : EmailDeliveryStatus.Failed;
		claimed.ProviderMessageId = result.ProviderMessageId;
		claimed.FailureReason = result.FailureReason;
		claimed.UpdatedAt = now;
		claimed.SentAt = result.Succeeded ? now : null;
		claimed.NextAttemptAt = result.Succeeded ? null : now.AddMinutes(Math.Min(60, Math.Pow(2, Math.Max(0, claimed.Attempts - 1))));
		await messages.ReplaceOneAsync(item => item.Id == id, claimed, cancellationToken: cancellationToken);
		return claimed.ToDomain();
	}

	private Task EnsureIndexAsync(CancellationToken cancellationToken) => messages.Indexes.CreateManyAsync([
		new CreateIndexModel<MongoEmailMessage>(
			Builders<MongoEmailMessage>.IndexKeys.Ascending(item => item.IdempotencyKey),
			new CreateIndexOptions { Unique = true, Name = "ux_email_outbox_idempotency" }),
		new CreateIndexModel<MongoEmailMessage>(
			Builders<MongoEmailMessage>.IndexKeys.Ascending(item => item.CreatedAt),
			new CreateIndexOptions { ExpireAfter = TimeSpan.FromDays(30), Name = "ttl_email_outbox_retention" })
	], cancellationToken: cancellationToken);
}
