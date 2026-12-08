using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.Assessments;
using STNG.Families;
using STNG.Lessons;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

public class LessonAttemptConfiguration : IEntityTypeConfiguration<LessonAttempt>
{
    public void Configure(EntityTypeBuilder<LessonAttempt> b)
    {
        b.ToTable(STNGConsts.DbTablePrefix + "LessonAttempts", STNGConsts.DbSchema);
        b.ConfigureByConvention();
        b.HasOne<LessonRevision>().WithMany().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Family>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.FamilyId, x.ChildId, x.RevisionId });
        b.Property(x => x.Version).IsConcurrencyToken();
        b.HasMany(x => x.Answers).WithOne().HasForeignKey(x => x.AttemptId).IsRequired();
        b.Navigation(x => x.Answers).AutoInclude();
        b.HasMany(x => x.Results).WithOne().HasForeignKey(x => x.AttemptId).IsRequired();
        b.Navigation(x => x.Results).AutoInclude();
    }
}
public class AttemptAnswerConfiguration : IEntityTypeConfiguration<AttemptAnswer>
{
    public void Configure(EntityTypeBuilder<AttemptAnswer> answer)
    {
        answer.ToTable(STNGConsts.DbTablePrefix + "AttemptAnswers", STNGConsts.DbSchema);
        answer.HasKey(x => new { x.AttemptId, x.QuestionId });
        answer.Property(x => x.EarnedPoints).HasConversion<string>();
        answer.Property(x => x.AiPercentage).HasConversion<string>();
    }
}

public class AttemptResultConfiguration : IEntityTypeConfiguration<AttemptResult>
{
    public void Configure(EntityTypeBuilder<AttemptResult> result)
    {
        result.ToTable(STNGConsts.DbTablePrefix + "AttemptResults", STNGConsts.DbSchema);
        result.HasKey(x => new { x.AttemptId, x.Version });
        result.Property(x => x.TotalPoints).HasConversion<string>();
    }
}
