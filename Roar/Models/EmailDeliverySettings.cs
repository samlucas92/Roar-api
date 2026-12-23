namespace Roar;

public sealed record EmailDeliverySettings(bool Enabled, string FromEmail, string FromName = "Roar");
