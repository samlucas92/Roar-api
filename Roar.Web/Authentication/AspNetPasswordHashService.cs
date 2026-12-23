using Microsoft.AspNetCore.Identity;
using Roar;

namespace Roar.Web;

public sealed class AspNetPasswordHashService : IPasswordHashService
{
	private readonly PasswordHasher<string> hasher = new();

	public string Hash(string password) => hasher.HashPassword(string.Empty, password);

	public bool Verify(string passwordHash, string password) =>
		hasher.VerifyHashedPassword(string.Empty, passwordHash, password) != PasswordVerificationResult.Failed;
}
