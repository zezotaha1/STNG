using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.Children;
using STNG.Families;
using STNG.Parents;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.Identity;

namespace STNG.EntityFrameworkCore;

public class ChildProfileConfiguration : IEntityTypeConfiguration<ChildProfile>
{
    public void Configure(EntityTypeBuilder<ChildProfile> builder)
    {
        builder.ToTable(STNGConsts.DbTablePrefix + "ChildProfiles", STNGConsts.DbSchema);
        builder.ConfigureByConvention();
        builder.Property(x => x.DisplayName).IsRequired();
        builder.Property(x => x.DateOfBirth).HasColumnType("date").IsRequired();
        builder.HasIndex(x => new { x.FamilyId, x.CreatedByParentId, x.CreationRequestId }).IsUnique();
        builder.HasOne<IdentityUser>().WithOne().HasForeignKey<ChildProfile>(x => x.IdentityUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Family>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Parent>().WithMany().HasForeignKey(x => x.CreatedByParentId).OnDelete(DeleteBehavior.Restrict);
    }
}
