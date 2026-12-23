using System.Net;
using System.Text;
using NUnit.Framework;
using Roar.Web;

namespace Roar.Tests.Unit;

public sealed class EmailSenderTests
{
	[Test]
	public async Task Send_UsesResendApiKeyAndIdempotencyKey()
	{
		var handler = new CapturingHandler();
		var sender = new ResendEmailSender(new HttpClient(handler), new ResendSettings("resend-secret"));
		var message = new EmailMessage
		{
			IdempotencyKey = "booking-confirmation/123",
			ToEmail = "sam@example.com",
			FromEmail = "bookings@example.com",
			FromName = "Roar",
			Subject = "Booking confirmed",
			HtmlBody = "<p>Confirmed</p>",
			TextBody = "Confirmed"
		};

		var result = await sender.SendAsync(message, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.Succeeded, Is.True);
			Assert.That(result.ProviderMessageId, Is.EqualTo("email_123"));
			Assert.That(handler.Authorization, Is.EqualTo("Bearer resend-secret"));
			Assert.That(handler.IdempotencyKey, Is.EqualTo("booking-confirmation/123"));
			Assert.That(handler.Body, Does.Contain("bookings@example.com"));
			Assert.That(handler.Body, Does.Contain("sam@example.com"));
		});
	}

	private sealed class CapturingHandler : HttpMessageHandler
	{
		public string? Authorization { get; private set; }
		public string? IdempotencyKey { get; private set; }
		public string? Body { get; private set; }

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Authorization = request.Headers.Authorization?.ToString();
			IdempotencyKey = request.Headers.GetValues("Idempotency-Key").Single();
			Body = await request.Content!.ReadAsStringAsync(cancellationToken);
			return new HttpResponseMessage(HttpStatusCode.OK)
			{
				Content = new StringContent("{\"id\":\"email_123\"}", Encoding.UTF8, "application/json")
			};
		}
	}
}
