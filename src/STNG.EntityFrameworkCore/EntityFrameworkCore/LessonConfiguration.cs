using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.Families;
using STNG.Lessons;
using STNG.Parents;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

internal sealed class QuizSnapshotConverter() : ValueConverter<QuizDefinition, string>(
    quiz => JsonSerializer.Serialize(quiz, (JsonSerializerOptions?)null),
    json => JsonSerializer.Deserialize<QuizDefinition>(json, (JsonSerializerOptions?)null)!)
{
}

public class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> b)
    {
        b.ToTable(STNGConsts.DbTablePrefix + "Lessons", STNGConsts.DbSchema);
        b.ConfigureByConvention();
        b.HasOne<Family>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Parent>().WithMany().HasForeignKey(x => x.AuthorParentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.FamilyId, x.AuthorParentId, x.CreationRequestId }).IsUnique();
        b.OwnsOne(x => x.Draft, draft =>
        {
            draft.ToTable(STNGConsts.DbTablePrefix + "LessonDrafts", STNGConsts.DbSchema);
            draft.Property(x => x.Quiz).HasConversion<QuizSnapshotConverter>();
            draft.Property(x => x.Title).IsRequired();
            draft.Property(x => x.Content).IsRequired();
        });
        b.Navigation(x => x.Draft).IsRequired();
    }
}

public class LessonRevisionConfiguration : IEntityTypeConfiguration<LessonRevision>
{
    public void Configure(EntityTypeBuilder<LessonRevision> b)
    {
        b.ToTable(STNGConsts.DbTablePrefix + "LessonRevisions", STNGConsts.DbSchema);
        b.ConfigureByConvention();
        b.Property(x => x.Quiz).HasConversion<QuizSnapshotConverter>();
        b.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Parent>().WithMany().HasForeignKey(x => x.PublishedByParentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.LessonId, x.Number }).IsUnique();
        b.HasIndex(x => new { x.LessonId, x.PublishedByParentId, x.PublishRequestId }).IsUnique();
    }
}
