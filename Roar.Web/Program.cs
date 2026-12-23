using Microsoft.AspNetCore.Diagnostics;
using MongoDB.Driver;
using Roar;
using Roar.Mongo;
using Roar.Web;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IMongoDatabase>(_ =>
{
	var settings = MongoClientSettings.FromConnectionString(builder.Configuration["Mongo:ConnectionString"] ?? "mongodb://localhost:27017");
	settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
	return new MongoClient(settings).GetDatabase(builder.Configuration["Mongo:Database"] ?? "roar");
});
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
builder.Services.AddScoped<DinerIdentityAccessor>();
GoogleAuthentication.Configure(builder.Services, builder.Configuration);
var graphQlEnabled = builder.Configuration.GetValue("GraphQL:Enabled", true);
if (graphQlEnabled)
	builder.Services.AddGraphQLServer().AddQueryType<DiscoveryQuery>();

var app = builder.Build();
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
