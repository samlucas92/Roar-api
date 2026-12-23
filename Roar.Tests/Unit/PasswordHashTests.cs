using NUnit.Framework;
using Roar.Web;

namespace Roar.Tests.Unit;

public sealed class PasswordHashTests
{
	[Test]
	public void Hash_RoundTripsOnlyOriginalPassword()
	{
		var service = new AspNetPasswordHashService();
		var hash = service.Hash("correct-horse-battery");

		Assert.Multiple(() =>
		{
			Assert.That(hash, Is.Not.EqualTo("correct-horse-battery"));
			Assert.That(service.Verify(hash, "correct-horse-battery"), Is.True);
			Assert.That(service.Verify(hash, "wrong-password"), Is.False);
		});
	}
}
