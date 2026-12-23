using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Roar;

namespace Roar.Web;

public sealed class GoogleCalendarClashChecker(IHttpContextAccessor contextAccessor, IHttpClientFactory clients) : ICalendarClashChecker
{
	public async Task<string?> CheckAsync(BookingWindow window, CancellationToken cancellationToken)
	{
		var http = contextAccessor.HttpContext;
		if (http is null || GoogleAuthentication.Subject(http) is null || !http.User.HasClaim(GoogleAuthentication.CalendarGrant, "true"))
			return null;

		const string unavailable = "Roar couldn’t check your Google Calendar. Check it yourself or continue with the booking.";
		var authentication = await http.AuthenticateAsync(GoogleAuthentication.AccountScheme);
		var token = authentication.Properties?.GetTokenValue("access_token");
		if (string.IsNullOrEmpty(token) ||
			!DateTimeOffset.TryParse(authentication.Properties?.GetTokenValue("expires_at"), out var expires) ||
			expires <= DateTimeOffset.UtcNow)
			return "Your Google Calendar session has expired. Reconnect it in My bookings or continue without the check.";

		using var request = new HttpRequestMessage(HttpMethod.Post, "https://www.googleapis.com/calendar/v3/freeBusy");
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
		request.Content = JsonContent.Create(new
		{
			timeMin = window.Start,
			timeMax = window.End,
			items = new[] { new { id = "primary" } }
		});
		try
		{
			using var response = await clients.CreateClient(nameof(GoogleCalendarClashChecker)).SendAsync(request, cancellationToken);
			if (!response.IsSuccessStatusCode)
				return unavailable;
			using var result = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
			if (!result.RootElement.TryGetProperty("calendars", out var calendars) ||
				!calendars.TryGetProperty("primary", out var calendar) ||
				calendar.TryGetProperty("errors", out _) ||
				!calendar.TryGetProperty("busy", out var busy) || busy.ValueKind != JsonValueKind.Array)
				return unavailable;
			return busy.GetArrayLength() > 0 ? "Your Google Calendar shows you’re busy during this booking." : null;
		}
		catch (Exception error) when (error is HttpRequestException or JsonException || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
		{
			return unavailable;
		}
	}
}
