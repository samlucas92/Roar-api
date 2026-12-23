using HotChocolate;
using Roar;

namespace Roar.Web;

public sealed class DiscoveryQuery
{
	public async Task<DiscoveryResult> DiscoveryAsync(
		string day,
		int skip,
		int first,
		IAvailabilityService availability,
		CancellationToken cancellationToken)
	{
		if (skip < 0 || first is < 1 or > 20)
			throw new GraphQLException("Use a non-negative skip and request between 1 and 20 restaurants.");
		var result = await availability.ExploreAsync(day, cancellationToken);
		if (!result.Succeeded)
			throw new GraphQLException(result.Message ?? "Discovery could not be loaded.");
		var all = result.Value ?? [];
		var items = all.Skip(skip).Take(first).Select(item => new DiscoveryVenue(
			item.Venue.Id,
			item.Venue.Name,
			item.Venue.Area,
			item.Venue.Cuisine,
			item.Venue.Price,
			item.Venue.Image,
			item.Venue.Description,
			item.Rating,
			item.ReviewCount,
			item.Demand,
			item.Times.Select(time => new DiscoveryTime(time.Time, time.Remaining, time.Offer)).ToArray())).ToArray();
		return new DiscoveryResult(all.Count, items);
	}
}

public sealed record DiscoveryResult(int TotalCount, IReadOnlyList<DiscoveryVenue> Items);
public sealed record DiscoveryVenue(
	string Id,
	string Name,
	string Area,
	string Cuisine,
	string Price,
	string Image,
	string Description,
	double Rating,
	int ReviewCount,
	string Demand,
	IReadOnlyList<DiscoveryTime> Times);
public sealed record DiscoveryTime(string Time, int Remaining, string? Offer);
