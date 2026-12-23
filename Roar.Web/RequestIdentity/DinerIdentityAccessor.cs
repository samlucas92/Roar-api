using System.Security.Cryptography;
using Roar;

namespace Roar.Web;

public sealed class DinerIdentityAccessor
{
	private const string OwnerCookie = "roar_session";

	public DinerIdentity Get(HttpContext http)
	{
		var owner = Owner(http);
		var subject = GoogleAuthentication.Subject(http);
		IReadOnlyList<string> owners = subject is null ? [owner] : [owner, subject];
		return new DinerIdentity(owners, GoogleAuthentication.Email(http));
	}

	private static string Owner(HttpContext http)
	{
		if (http.Request.Cookies.TryGetValue(OwnerCookie, out var cookie) && cookie.Length == 64 && cookie.All(Uri.IsHexDigit))
			return cookie;
		var owner = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
		var production = http.RequestServices.GetRequiredService<IHostEnvironment>().IsProduction();
		http.Response.Cookies.Append(OwnerCookie, owner, new CookieOptions
		{
			HttpOnly = true,
			Path = "/",
			SameSite = production ? SameSiteMode.None : SameSiteMode.Strict,
			MaxAge = TimeSpan.FromDays(365),
			Secure = production || http.Request.IsHttps
		});
		return owner;
	}
}
