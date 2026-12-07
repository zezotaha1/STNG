using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.Children;
using STNG.Lessons;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

public class LessonTutorConfiguration : IEntityTypeConfiguration<LessonTutorSession>, IEntityTypeConfiguration<LessonTutorMessage>
{
    public void Configure(EntityTypeBuilder<LessonTutorSession> b)
    {
        b.ToTable(STNGConsts.DbTablePrefix + "LessonTutorSessions", STNGConsts.DbSchema);
        b.ConfigureByConvention();
        b.HasOne<ChildProfile>().WithMany().HasForeignKey(x => x.ChildId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LessonRevision>().WithMany().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.MessageCount).IsConcurrencyToken();
    }
    public void Configure(EntityTypeBuilder<LessonTutorMessage> b)
    {
        b.ToTable(STNGConsts.DbTablePrefix + "LessonTutorMessages", STNGConsts.DbSchema);
        b.ConfigureByConvention();
        b.HasOne<LessonTutorSession>().WithMany().HasForeignKey(x => x.SessionId);
        b.HasIndex(x => new { x.SessionId,x.RequestId }).IsUnique();
        b.HasIndex(x => new { x.SessionId,x.Number }).IsUnique();
    }
}
