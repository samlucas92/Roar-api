using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using MongoDB.Driver;
using Roar;
using Roar.Mongo;
using Roar.Web;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
	builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var frontendBaseUrl = builder.Configuration["Frontend:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:5173";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
	?.Select(origin => origin.Trim().TrimEnd('/')).Where(origin => !string.IsNullOrWhiteSpace(origin)).ToArray();
if (allowedOrigins is null || allowedOrigins.Length == 0)
	allowedOrigins = [frontendBaseUrl, "http://localhost:5173", "http://127.0.0.1:5173"];

builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();
builder.Services.AddCors(options => options.AddPolicy("frontend", policy => policy
	.WithOrigins(allowedOrigins)
	.AllowAnyHeader()
	.AllowAnyMethod()
	.AllowCredentials()));
builder.Services.AddRateLimiter(options => options.AddPolicy("account", context => RateLimitPartition.GetFixedWindowLimiter(
	context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
	_ => new FixedWindowRateLimiterOptions
	{
		PermitLimit = 10,
		Window = TimeSpan.FromMinutes(1),
		QueueLimit = 0,
		AutoReplenishment = true
	})));
builder.Services.AddSingleton<IMongoDatabase>(_ =>
{
	var settings = MongoClientSettings.FromConnectionString(builder.Configuration["Mongo:ConnectionString"] ?? "mongodb://localhost:27017");
	settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
	return new MongoClient(settings).GetDatabase(builder.Configuration["Mongo:DatabaseName"] ?? builder.Configuration["Mongo:Database"] ?? "roar");
});
builder.Services.AddSingleton(new FrontendSettings(frontendBaseUrl));
builder.Services.AddSingleton(new ResendSettings(builder.Configuration["Resend:ApiKey"] ?? string.Empty));
builder.Services.AddSingleton(new EmailDeliverySettings(
	builder.Configuration.GetValue("Email:Enabled", false),
	builder.Configuration["Email:FromEmail"] ?? string.Empty,
	builder.Configuration["Email:FromName"] ?? "Roar"));
builder.Services.AddSingleton<MongoSlotStore>();
builder.Services.AddSingleton<IDatabaseHealth>(services => services.GetRequiredService<MongoSlotStore>());
builder.Services.AddSingleton(new ExternalReservationSettings(
	builder.Configuration.GetSection("ExternalReservations").Get<ExternalReservation[]>() ?? []));
builder.Services.AddScoped<ICalendarClashChecker, GoogleCalendarClashChecker>();
builder.Services.AddScoped<IBookingClashService, MongoBookingClashService>();
builder.Services.AddScoped<IAvailabilityService, MongoAvailabilityService>();
builder.Services.AddScoped<IBookingService, MongoBookingService>();
builder.Services.AddScoped<IReviewService, MongoReviewService>();
builder.Services.AddScoped<IRestaurantService, MongoRestaurantService>();
builder.Services.AddScoped<IPasswordHashService, AspNetPasswordHashService>();
builder.Services.AddScoped<IAccountService, MongoAccountService>();
builder.Services.AddScoped<IEmailOutboxService, MongoEmailOutboxService>();
builder.Services.AddScoped<IBookingEmailNotifier, BookingEmailNotifier>();
builder.Services.AddScoped<AccountEmailNotifier>();
builder.Services.AddHttpClient<IEmailSender, ResendEmailSender>(client => client.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddScoped<DinerIdentityAccessor>();
if (builder.Configuration.GetValue("Email:Enabled", false) && builder.Configuration.GetValue("Email:RetryWorkerEnabled", false))
	builder.Services.AddHostedService<EmailOutboxWorker>();
GoogleAuthentication.Configure(builder.Services, builder.Configuration, builder.Environment);
var graphQlEnabled = builder.Configuration.GetValue("GraphQL:Enabled", true);
if (graphQlEnabled)
	builder.Services.AddGraphQLServer().AddQueryType<DiscoveryQuery>();

var app = builder.Build();
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
	ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost
});
var frontendUri = new Uri(frontendBaseUrl, UriKind.Absolute);
app.Use(async (context, next) =>
{
	if (context.Request.Path.StartsWithSegments("/api/account/google"))
	{
		context.Request.Scheme = frontendUri.Scheme;
		context.Request.Host = frontendUri.IsDefaultPort
			? new HostString(frontendUri.Host)
			: new HostString(frontendUri.Host, frontendUri.Port);
	}
	await next(context);
});
app.UseExceptionHandler(error => error.Run(async context =>
{
	var databaseError = context.Features.Get<IExceptionHandlerFeature>()?.Error is MongoException or TimeoutException;
	context.Response.StatusCode = databaseError ? StatusCodes.Status503ServiceUnavailable : StatusCodes.Status500InternalServerError;
	await context.Response.WriteAsJsonAsync(new
	{
		message = databaseError
			? "Roar couldn’t connect to the booking database. Try again shortly."
			: "Something went wrong. Please try again."
	});
}));
app.UseCors("frontend");
app.UseRateLimiter();
app.Use(async (context, next) =>
{
	if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method) &&
		context.Request.Headers.Origin is { Count: > 0 } origin &&
		!allowedOrigins.Contains(origin.ToString().TrimEnd('/'), StringComparer.OrdinalIgnoreCase))
	{
		context.Response.StatusCode = StatusCodes.Status403Forbidden;
		await context.Response.WriteAsJsonAsync(new { message = "This origin is not allowed." });
		return;
	}
	await next(context);
});
app.UseAuthentication();
app.Use(async (context, next) =>
{
	context.Response.Headers.CacheControl = "no-store";
	await next(context);
});
app.MapControllers();
if (graphQlEnabled)
	app.MapGraphQL("/graphql");
app.Run();

public partial class Program;
