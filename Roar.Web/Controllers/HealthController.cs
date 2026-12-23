using Microsoft.AspNetCore.Mvc;
using Roar;

namespace Roar.Web.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController(IDatabaseHealth health) : ControllerBase
{
	[HttpGet]
	public async Task<IActionResult> Get(CancellationToken cancellationToken)
	{
		await health.PingAsync(cancellationToken);
		return Ok(new { status = "ready" });
	}
}
