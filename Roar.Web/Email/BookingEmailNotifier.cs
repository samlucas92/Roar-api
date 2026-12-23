using System.Net;
using Roar;

namespace Roar.Web;

public sealed class BookingEmailNotifier(
	IEmailOutboxService outbox,
	EmailDeliverySettings settings,
	ILogger<BookingEmailNotifier> logger) : IBookingEmailNotifier
{
	public Task ConfirmationAsync(Booking booking, Venue venue, string day, string time, CancellationToken cancellationToken) =>
		SendSafelyAsync(new OutboundEmail(
			booking.Email,
			booking.Name,
			$"Booking confirmed at {venue.Name}",
			$"<p>Hi {WebUtility.HtmlEncode(booking.Name)},</p><p>Your table at <strong>{WebUtility.HtmlEncode(venue.Name)}</strong> is confirmed for {WebUtility.HtmlEncode(day)} at {WebUtility.HtmlEncode(time)} for {booking.Guests}.</p>",
			$"Hi {booking.Name},\n\nYour table at {venue.Name} is confirmed for {day} at {time} for {booking.Guests}.",
			$"booking-confirmation/{booking.Id}"), cancellationToken);

	public Task CancellationAsync(Booking booking, Venue venue, string day, string time, CancellationToken cancellationToken) =>
		SendSafelyAsync(new OutboundEmail(
			booking.Email,
			booking.Name,
			$"Booking cancelled at {venue.Name}",
			$"<p>Hi {WebUtility.HtmlEncode(booking.Name)},</p><p>Your booking at <strong>{WebUtility.HtmlEncode(venue.Name)}</strong> for {WebUtility.HtmlEncode(day)} at {WebUtility.HtmlEncode(time)} has been cancelled.</p>",
			$"Hi {booking.Name},\n\nYour booking at {venue.Name} for {day} at {time} has been cancelled.",
			$"booking-cancellation/{booking.Id}"), cancellationToken);

	private async Task SendSafelyAsync(OutboundEmail email, CancellationToken cancellationToken)
	{
		if (!settings.Enabled || string.IsNullOrWhiteSpace(email.ToEmail))
			return;
		try
		{
			await outbox.QueueAndSendAsync(email, cancellationToken);
		}
		catch (Exception error)
		{
			logger.LogError(error, "Could not queue booking email {IdempotencyKey}.", email.IdempotencyKey);
		}
	}
}
