using Microsoft.AspNetCore.Mvc;
using Roar;

namespace Roar.Web.Controllers;

internal static class ApiResult
{
	public static IActionResult From(ServiceResult result)
	{
		if (result.Succeeded)
			return new NoContentResult();
		if (result.Error == ServiceError.NotFound)
			return new NotFoundResult();
		var body = result.Warnings is { Count: > 0 }
			? new { message = result.Message, warnings = result.Warnings }
			: (object)new { message = result.Message };
		return result.Error == ServiceError.Invalid
			? new BadRequestObjectResult(body)
			: new ConflictObjectResult(body);
	}

	public static IActionResult From<T>(ServiceResult<T> result)
	{
		if (result.Succeeded)
			return new OkObjectResult(result.Value);
		if (result.Error == ServiceError.NotFound)
			return new NotFoundResult();
		var body = new { message = result.Message };
		return result.Error == ServiceError.Invalid
			? new BadRequestObjectResult(body)
			: new ConflictObjectResult(body);
	}
}
