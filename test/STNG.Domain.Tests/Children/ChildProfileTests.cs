using System;
using STNG.Children;
using Volo.Abp;
using Xunit;

namespace STNG.Children.Tests;

public class ChildProfileTests
{
    [Fact]
    public void Suspension_is_reversible_and_archive_is_terminal()
    {
        var familyId = Guid.NewGuid();
        var child = new ChildProfile(Guid.NewGuid(), familyId, Guid.NewGuid(), Guid.NewGuid(), " Alex ", new DateOnly(2015, 5, 1), new DateOnly(2026, 1, 1), Guid.NewGuid());
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal("Alex", child.DisplayName);
        Assert.Equal(new DateOnly(2015, 5, 1), child.DateOfBirth);
        child.Suspend(now);
        Assert.Equal(now, child.SuspendedAt);
        child.Reactivate();
        Assert.Equal(ChildStatus.Active, child.Status);
        child.Archive(now);
        Assert.Equal(now, child.ArchivedAt);
        Assert.Throws<BusinessException>(child.Reactivate);
        Assert.Equal(familyId, child.FamilyId);
    }

    [Fact]
    public void Active_profile_requires_an_identity()
    {
        Assert.Throws<ArgumentException>(() =>
            new ChildProfile(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), "Alex", new DateOnly(2015, 5, 1), new DateOnly(2026, 1, 1), Guid.NewGuid()));
    }
    [Fact]
    public void Date_of_birth_must_be_present_and_cannot_be_in_the_future()
    {
        var today = new DateOnly(2026, 1, 1);
        var child = new ChildProfile(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Alex", today, today, Guid.NewGuid());

        Assert.Throws<BusinessException>(() => child.ChangeDateOfBirth(default, today));
        Assert.Throws<BusinessException>(() => child.ChangeDateOfBirth(today.AddDays(1), today));
        var corrected = today.AddYears(-10);
        child.ChangeDateOfBirth(corrected, today);
        Assert.Equal(corrected, child.DateOfBirth);
    }
}
