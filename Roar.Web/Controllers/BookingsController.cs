using Microsoft.AspNetCore.Mvc;
using Roar;
using Roar.Web.ViewModels;

namespace Roar.Web.Controllers;

[ApiController]
[Route("api/bookings")]
public sealed class BookingsController(IBookingService bookings, IReviewService reviews, DinerIdentityAccessor identity) : ControllerBase
{
	[HttpGet]
	public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
		Ok(await bookings.GetAsync(identity.Get(HttpContext), cancellationToken));

	[HttpPost]
	public async Task<IActionResult> Create(BookingRequest request, CancellationToken cancellationToken)
	{
		if (GoogleAuthentication.Subject(HttpContext) is null)
			return Unauthorized(new { message = "Sign in or create an account to make a reservation." });
		return ApiResult.From(await bookings.CreateAsync(
			new CreateBookingCommand(request.VenueId, request.Day, request.Time, request.Name, request.Guests, request.ContinueWithClash, request.Email),
			identity.Get(HttpContext),
			cancellationToken));
	}

	[HttpPost("{id}/status")]
	public async Task<IActionResult> ChangeStatus(string id, BookingChangeRequest request, CancellationToken cancellationToken) =>
		ApiResult.From(await bookings.ChangeStatusAsync(id,
			new ChangeBookingCommand(request.VenueId, request.Day, request.Time, request.Action),
			identity.Get(HttpContext),
			cancellationToken));

	[HttpPost("{id}/review")]
	public async Task<IActionResult> SaveReview(string id, ReviewRequest request, CancellationToken cancellationToken) =>
		ApiResult.From(await reviews.SaveAsync(id,
			new SaveReviewCommand(request.VenueId, request.Day, request.Time, request.Rating, request.Comment),
			identity.Get(HttpContext),
			cancellationToken));
}
