using Roar;

namespace Roar.Web;

public sealed class EmailOutboxWorker(IServiceScopeFactory scopes, ILogger<EmailOutboxWorker> logger) : BackgroundService
{
	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
		while (await timer.WaitForNextTickAsync(stoppingToken))
		{
			try
			{
				using var scope = scopes.CreateScope();
				await scope.ServiceProvider.GetRequiredService<IEmailOutboxService>().RetryDueAsync(stoppingToken);
			}
			catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
			{
				return;
			}
			catch (Exception error)
			{
				logger.LogError(error, "Email outbox retry failed.");
			}
		}
	}
}
