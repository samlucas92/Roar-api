using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Roar;

namespace Roar.Web;

public sealed class ResendEmailSender(HttpClient httpClient, ResendSettings settings) : IEmailSender
{
	public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(settings.ApiKey))
			return new EmailSendResult(false, null, "Resend API key is not configured.");
		if (string.IsNullOrWhiteSpace(message.FromEmail))
			return new EmailSendResult(false, null, "Email from address is not configured.");

		try
		{
			using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
			request.Headers.TryAddWithoutValidation("Idempotency-Key", message.IdempotencyKey);
			request.Content = JsonContent.Create(new ResendEmailRequest(
				string.IsNullOrWhiteSpace(message.FromName) ? message.FromEmail : $"{message.FromName} <{message.FromEmail}>",
				[message.ToEmail],
				message.Subject,
				message.HtmlBody,
				message.TextBody));
			using var response = await httpClient.SendAsync(request, cancellationToken);
			var body = await response.Content.ReadAsStringAsync(cancellationToken);
			if (!response.IsSuccessStatusCode)
				return new EmailSendResult(false, null, $"Resend returned {(int)response.StatusCode}: {body}");
			var result = await response.Content.ReadFromJsonAsync<ResendEmailResponse>(cancellationToken);
			return new EmailSendResult(true, result?.Id, null);
		}
		catch (Exception error) when (error is HttpRequestException or TaskCanceledException or InvalidOperationException)
		{
			return new EmailSendResult(false, null, error.Message);
		}
	}

	private sealed record ResendEmailRequest(
		[property: JsonPropertyName("from")] string From,
		[property: JsonPropertyName("to")] IReadOnlyCollection<string> To,
		[property: JsonPropertyName("subject")] string Subject,
		[property: JsonPropertyName("html")] string Html,
		[property: JsonPropertyName("text")] string Text);

	private sealed record ResendEmailResponse([property: JsonPropertyName("id")] string? Id);
}
