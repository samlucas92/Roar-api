using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Roar.Web;

namespace Roar.Tests.Unit;

public sealed class EmailDisabledTests
{
	[Test]
	public async Task BookingNotifier_DoesNotQueueWhenEmailIsDisabled()
	{
		var outbox = new CapturingOutbox();
		var notifier = new BookingEmailNotifier(
			outbox,
			new EmailDeliverySettings(false, string.Empty),
			NullLogger<BookingEmailNotifier>.Instance);

		await notifier.ConfirmationAsync(
			new Booking("booking-1", "owner-1", "Sam", 2, "Confirmed", null, Email: "sam@example.com"),
			DemoCatalog.Venues[0],
			"2027-01-15",
			"19:00",
			CancellationToken.None);

		Assert.That(outbox.Messages, Is.Empty);
	}

	[Test]
	public async Task AccountNotifier_DoesNotQueueWhenEmailIsDisabled()
	{
		var outbox = new CapturingOutbox();
		var notifier = new AccountEmailNotifier(
			outbox,
			new FrontendSettings("https://example.test"),
			new EmailDeliverySettings(false, string.Empty),
			NullLogger<AccountEmailNotifier>.Instance);
		var account = new DinerAccount("account-1", "Sam", "sam@example.com", "hash", false, DateTimeOffset.UtcNow);

		await notifier.VerificationAsync(new AccountRegistration(account, "verification-token"), CancellationToken.None);

		Assert.That(outbox.Messages, Is.Empty);
	}

	private sealed class CapturingOutbox : IEmailOutboxService
	{
		public List<OutboundEmail> Messages { get; } = [];

		public Task<EmailMessage> QueueAndSendAsync(OutboundEmail email, CancellationToken cancellationToken)
		{
			Messages.Add(email);
			throw new AssertionException("Disabled email must not reach the outbox.");
		}

		public Task<int> RetryDueAsync(CancellationToken cancellationToken) => Task.FromResult(0);
	}
}
