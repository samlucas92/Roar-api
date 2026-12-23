namespace Roar;

public interface IDatabaseHealth
{
	Task PingAsync(CancellationToken cancellationToken);
}

public interface IAvailabilityService
{
	Task<ServiceResult<IReadOnlyList<ExploreVenue>>> ExploreAsync(string day, CancellationToken cancellationToken);
}

public interface IBookingService
{
	Task<IReadOnlyList<BookingView>> GetAsync(DinerIdentity diner, CancellationToken cancellationToken);
	Task<ServiceResult> CreateAsync(CreateBookingCommand command, DinerIdentity diner, CancellationToken cancellationToken);
	Task<ServiceResult> ChangeStatusAsync(string id, ChangeBookingCommand command, DinerIdentity? diner, CancellationToken cancellationToken);
}

public interface IReviewService
{
	Task<ServiceResult<IReadOnlyList<Review>>> GetForVenueAsync(string venueId, CancellationToken cancellationToken);
	Task<ServiceResult> SaveAsync(string bookingId, SaveReviewCommand command, DinerIdentity diner, CancellationToken cancellationToken);
}

public interface IRestaurantService
{
	Task<ServiceResult<RestaurantDashboard>> GetAsync(string venueId, string day, CancellationToken cancellationToken);
	Task<ServiceResult> ChangeOfferAsync(ChangeOfferCommand command, bool remove, CancellationToken cancellationToken);
}

public interface IBookingClashService
{
	Task<IReadOnlyList<string>> FindAsync(CreateBookingCommand command, DinerIdentity diner, CancellationToken cancellationToken);
}

public interface ICalendarClashChecker
{
	Task<string?> CheckAsync(BookingWindow window, CancellationToken cancellationToken);
}
