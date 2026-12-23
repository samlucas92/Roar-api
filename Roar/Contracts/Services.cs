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

public interface IAccountService
{
	Task<ServiceResult<AccountRegistration>> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken);
	Task<ServiceResult<AccountVerification>> VerifyEmailAsync(string token, CancellationToken cancellationToken);
	Task<ServiceResult<AccountRegistration>> CreateVerificationAsync(string email, CancellationToken cancellationToken);
	Task<ServiceResult<DinerAccount>> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken);
	Task<DinerAccount?> GetAsync(string accountId, CancellationToken cancellationToken);
}

public interface IPasswordHashService
{
	string Hash(string password);
	bool Verify(string passwordHash, string password);
}

public interface IEmailSender
{
	Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public interface IEmailOutboxService
{
	Task<EmailMessage> QueueAndSendAsync(OutboundEmail email, CancellationToken cancellationToken);
	Task<int> RetryDueAsync(CancellationToken cancellationToken);
}

public interface IBookingEmailNotifier
{
	Task ConfirmationAsync(Booking booking, Venue venue, string day, string time, CancellationToken cancellationToken);
	Task CancellationAsync(Booking booking, Venue venue, string day, string time, CancellationToken cancellationToken);
}
