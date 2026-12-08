using System;
using STNG.Lessons;
using Volo.Abp;
using Xunit;

namespace STNG.Lessons.Tests;

public class LessonPublicationTests
{
    [Fact]
    public void Editing_and_archiving_preserve_published_revisions()
    {
        var parentId = Guid.NewGuid();
        var lesson = new Lesson(Guid.NewGuid(), Guid.NewGuid(), parentId, Guid.NewGuid(), "Fractions");
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Throws<BusinessException>(() => lesson.Publish(Guid.NewGuid(), parentId, Guid.NewGuid(), now));
        lesson.SaveDraft("Fractions", "One half");
        var first = lesson.Publish(Guid.NewGuid(), parentId, Guid.NewGuid(), now);
        lesson.SaveDraft("Fractions", "Two thirds");
        var second = lesson.Publish(Guid.NewGuid(), parentId, Guid.NewGuid(), now);
        lesson.Archive(now);
        Assert.Equal("One half", first.Content);
        Assert.Equal(1, first.Number);
        Assert.Equal("Two thirds", second.Content);
        Assert.Equal(2, second.Number);
        Assert.Equal(second.Id, lesson.CurrentRevisionId);
        Assert.Throws<BusinessException>(() => lesson.SaveDraft("Fractions", "Three quarters"));
    }
}
