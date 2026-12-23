using NUnit.Framework;

namespace Roar.Tests.Unit;

public sealed class BookingRulesTests
{
	[Test]
	public void Overlap_WithinNinetyMinutes_IsAClash()
	{
		var first = BookingRules.Window("2027-01-15", "18:00");
		var second = BookingRules.Window("2027-01-15", "19:00");

		Assert.That(first.Overlaps(second), Is.True);
	}

	[Test]
	public void Overlap_AtAdjacentBoundary_IsNotAClash()
	{
		var first = BookingRules.Window("2027-01-15", "18:00");
		var adjacent = BookingRules.Window("2027-01-15", "19:30");

		Assert.That(first.Overlaps(adjacent), Is.False);
	}

	[TestCase("2027-03-27", "20:00", 0)]
	[TestCase("2027-03-28", "20:00", 60)]
	public void Window_UsesEuropeLondonOffset(string day, string time, int expectedOffsetMinutes)
	{
		var window = BookingRules.Window(day, time);

		Assert.That(window.Start.Offset, Is.EqualTo(TimeSpan.FromMinutes(expectedOffsetMinutes)));
		Assert.That(window.End - window.Start, Is.EqualTo(TimeSpan.FromMinutes(90)));
	}

	[TestCase("Confirmed", "owner", true)]
	[TestCase("Cancelled", "owner", false)]
	[TestCase("Confirmed", "someone-else", false)]
	public void ActiveRoarClash_RespectsStatusAndOwnership(string status, string owner, bool expected)
	{
		var slot = new ServiceSlot
		{
			Id = "fig/2027-01-15/18:00",
			VenueId = "fig",
			Day = "2027-01-15",
			Time = "18:00",
			Bookings = [new Booking("one", owner, "Guest", 2, status, null)]
		};

		Assert.That(BookingRules.HasActiveRoarClash(slot, BookingRules.Window("2027-01-15", "19:00"), ["owner"]), Is.EqualTo(expected));
	}

	[Test]
	public void ExternalDiaryClash_RequiresVenueVerifiedEmailAndOverlap()
	{
		var reservation = new ExternalReservation(
			"fig",
			"diner@example.com",
			new DateTimeOffset(2027, 1, 15, 19, 0, 0, TimeSpan.Zero),
			new DateTimeOffset(2027, 1, 15, 20, 30, 0, TimeSpan.Zero));
		var overlapping = BookingRules.Window("2027-01-15", "19:30");
		var adjacent = BookingRules.Window("2027-01-15", "20:30");

		Assert.Multiple(() =>
		{
			Assert.That(BookingRules.HasExternalDiaryClash(reservation, "fig", "DINER@example.com", overlapping), Is.True);
			Assert.That(BookingRules.HasExternalDiaryClash(reservation, "tide", "diner@example.com", overlapping), Is.False);
			Assert.That(BookingRules.HasExternalDiaryClash(reservation, "fig", "other@example.com", overlapping), Is.False);
			Assert.That(BookingRules.HasExternalDiaryClash(reservation, "fig", "diner@example.com", adjacent), Is.False);
		});
	}
}
