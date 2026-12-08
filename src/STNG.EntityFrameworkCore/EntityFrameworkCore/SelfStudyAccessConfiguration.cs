using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.Children;
using STNG.Lessons;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

public class SelfStudyAccessConfiguration : IEntityTypeConfiguration<SelfStudyAccess>
{
    public void Configure(EntityTypeBuilder<SelfStudyAccess> b)
    {
        b.ToTable(STNGConsts.DbTablePrefix + "SelfStudyAccess", STNGConsts.DbSchema);
        b.ConfigureByConvention();
        b.HasIndex(x => new { x.ChildId, x.RevisionId }).IsUnique();
        b.HasOne<ChildProfile>().WithMany().HasForeignKey(x => x.ChildId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<LessonRevision>().WithMany().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.Restrict);
    }
}
