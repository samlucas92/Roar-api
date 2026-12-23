using System.Net;
using Roar;

namespace Roar.Web;

public sealed class AccountEmailNotifier(
	IEmailOutboxService outbox,
	FrontendSettings frontend,
	EmailDeliverySettings settings,
	ILogger<AccountEmailNotifier> logger)
{
	public Task VerificationAsync(AccountRegistration registration, CancellationToken cancellationToken)
	{
		var account = registration.Account;
		var link = $"{frontend.BaseUrl.TrimEnd('/')}/?verify={Uri.EscapeDataString(registration.VerificationToken)}#bookings";
		var name = WebUtility.HtmlEncode(account.Name);
		var encodedLink = WebUtility.HtmlEncode(link);
		return SendSafelyAsync(new OutboundEmail(
			account.Email,
			account.Name,
			"Verify your Roar email",
			$"<p>Hi {name},</p><p>Confirm your email to finish setting up your Roar account.</p><p><a href=\"{encodedLink}\">Verify email</a></p><p>This link expires in 24 hours.</p>",
			$"Hi {account.Name},\n\nConfirm your email to finish setting up your Roar account:\n{link}\n\nThis link expires in 24 hours.",
			$"account-verification/{account.Id}/{registration.VerificationToken[..12]}"), cancellationToken);
	}

	public Task WelcomeAsync(DinerAccount account, CancellationToken cancellationToken) => SendSafelyAsync(new OutboundEmail(
		account.Email,
		account.Name,
		"Your Roar account is ready",
		$"<p>Hi {WebUtility.HtmlEncode(account.Name)},</p><p>Your email is verified and your Roar account is ready. You can now keep your bookings together across devices.</p>",
		$"Hi {account.Name},\n\nYour email is verified and your Roar account is ready. You can now keep your bookings together across devices.",
		$"account-welcome/{account.Id}"), cancellationToken);

	private async Task SendSafelyAsync(OutboundEmail email, CancellationToken cancellationToken)
	{
		if (!settings.Enabled)
			return;
		try
		{
			await outbox.QueueAndSendAsync(email, cancellationToken);
		}
		catch (Exception error)
		{
			logger.LogError(error, "Could not queue account email {IdempotencyKey}.", email.IdempotencyKey);
		}
	}
}
