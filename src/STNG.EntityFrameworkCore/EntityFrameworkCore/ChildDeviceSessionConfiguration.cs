using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.ChildDevices;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

public class ChildDeviceSessionConfiguration : IEntityTypeConfiguration<ChildDeviceSession>
{
    public void Configure(EntityTypeBuilder<ChildDeviceSession> builder)
    {
        builder.ToTable(STNGConsts.DbTablePrefix + "ChildDeviceSessions", STNGConsts.DbSchema);
        builder.ConfigureByConvention();
        builder.Property(x => x.AuthorizationId).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ProofChallenge).HasMaxLength(44).IsRequired();
        builder.HasIndex(x => x.AuthorizationId).IsUnique();
        builder.HasIndex(x => x.DeviceId).IsUnique().HasFilter("[RevokedAt] IS NULL");
        builder.HasOne<ChildDevice>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}
