using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.ChildDevices;
using STNG.Children;
using STNG.Families;
using STNG.Parents;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

public class ChildPairingRequestConfiguration : IEntityTypeConfiguration<ChildPairingRequest>
{
    public void Configure(EntityTypeBuilder<ChildPairingRequest> builder)
    {
        builder.ToTable(STNGConsts.DbTablePrefix + "ChildPairingRequests", STNGConsts.DbSchema);
        builder.ConfigureByConvention();
        builder.Property(x => x.PublicKey).HasMaxLength(256).IsRequired();
        builder.Property(x => x.Challenge).HasMaxLength(44).IsRequired();
        builder.HasOne<ChildProfile>().WithMany().HasForeignKey(x => x.ChildId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Family>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Parent>().WithMany().HasForeignKey(x => x.ApprovedByParentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ChildDeviceConfiguration : IEntityTypeConfiguration<ChildDevice>
{
    public void Configure(EntityTypeBuilder<ChildDevice> builder)
    {
        builder.ToTable(STNGConsts.DbTablePrefix + "ChildDevices", STNGConsts.DbSchema,
            table => table.HasCheckConstraint("CK_ChildDevices_Slot", "[Slot] BETWEEN 1 AND 3"));
        builder.ConfigureByConvention();
        builder.HasOne<ChildProfile>().WithMany().HasForeignKey(x => x.ChildId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ChildPairingRequest>().WithOne().HasForeignKey<ChildDevice>(x => x.PairingRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Parent>().WithMany().HasForeignKey(x => x.RevokedByParentId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.KeyFingerprint).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.HasIndex(x => x.KeyFingerprint).IsUnique().HasFilter("[State] <> 2");
        builder.HasIndex(x => new { x.ChildId, x.Slot }).IsUnique().HasFilter("[State] <> 2");
    }
}
