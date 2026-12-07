using System.Collections.Generic;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.Lessons;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

public class QuestionGenerationConfiguration : IEntityTypeConfiguration<QuestionGeneration>
{
    public void Configure(EntityTypeBuilder<QuestionGeneration> builder)
    {
        builder.ToTable(STNGConsts.DbTablePrefix + "QuestionGenerations", STNGConsts.DbSchema);
        builder.ConfigureByConvention();
        builder.HasOne<Lesson>().WithMany().HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => new { x.LessonId, x.ParentId, x.RequestId }).IsUnique();
        builder.Property(x => x.Suggestions).HasConversion(
            value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
            json => JsonSerializer.Deserialize<IReadOnlyList<QuizQuestion>>(json, (JsonSerializerOptions?)null));
    }
}
