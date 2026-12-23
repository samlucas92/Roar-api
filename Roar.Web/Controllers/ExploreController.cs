using Microsoft.AspNetCore.Mvc;
using Roar;

namespace Roar.Web.Controllers;

[ApiController]
[Route("api")]
public sealed class ExploreController(IAvailabilityService availability, IReviewService reviews) : ControllerBase
{
	[HttpGet("explore")]
	public async Task<IActionResult> Explore([FromQuery] string day, CancellationToken cancellationToken) =>
		ApiResult.From(await availability.ExploreAsync(day, cancellationToken));

	[HttpGet("venues/{venueId}/reviews")]
	public async Task<IActionResult> Reviews(string venueId, CancellationToken cancellationToken) =>
		ApiResult.From(await reviews.GetForVenueAsync(venueId, cancellationToken));
}
