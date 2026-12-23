namespace Roar.Web.ViewModels;

public sealed record BookingRequest(string? VenueId, string? Day, string? Time, string? Name, int Guests, bool ContinueWithClash = false);
public sealed record BookingChangeRequest(string? VenueId, string? Day, string? Time, string? Action);
public sealed record ReviewRequest(string? VenueId, string? Day, string? Time, int Rating, string? Comment);
public sealed record OfferRequest(string? VenueId, string? Day, string? Time, string? Title);
