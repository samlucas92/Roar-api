using Microsoft.AspNetCore.Mvc;
using Roar;
using Roar.Web.ViewModels;

namespace Roar.Web.Controllers;

[ApiController]
[Route("api/restaurant")]
public sealed class RestaurantController(IBookingService bookings, IRestaurantService restaurant) : ControllerBase
{
	[HttpGet]
	public async Task<IActionResult> Get([FromQuery] string venueId, [FromQuery] string day, CancellationToken cancellationToken) =>
		ApiResult.From(await restaurant.GetAsync(venueId, day, cancellationToken));

	[HttpPost("bookings/{id}/status")]
	public async Task<IActionResult> ChangeStatus(string id, BookingChangeRequest request, CancellationToken cancellationToken) =>
		ApiResult.From(await bookings.ChangeStatusAsync(id,
			new ChangeBookingCommand(request.VenueId, request.Day, request.Time, request.Action),
			null,
			cancellationToken));

	[HttpPost("offers")]
	public async Task<IActionResult> ChangeOffer(OfferRequest request, CancellationToken cancellationToken) =>
		ApiResult.From(await restaurant.ChangeOfferAsync(
			new ChangeOfferCommand(request.VenueId, request.Day, request.Time, request.Title),
			false,
			cancellationToken));

	[HttpDelete("offers")]
	public async Task<IActionResult> RemoveOffer([FromQuery] string venueId, [FromQuery] string day, [FromQuery] string time, CancellationToken cancellationToken) =>
		ApiResult.From(await restaurant.ChangeOfferAsync(new ChangeOfferCommand(venueId, day, time, null), true, cancellationToken));
}
