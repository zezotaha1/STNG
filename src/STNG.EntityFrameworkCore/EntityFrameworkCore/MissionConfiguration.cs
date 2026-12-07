using Microsoft.EntityFrameworkCore;
using STNG.Assessments;
using STNG.Children;
using STNG.Lessons;
using STNG.Missions;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

internal static class MissionConfiguration
{
    public static void ConfigureMissions(this ModelBuilder builder)
    {
        builder.Entity<ChildMissionAssignment>(b =>
        {
            b.ToTable(STNGConsts.DbTablePrefix + "MissionAssignments", STNGConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasOne<ChildProfile>().WithMany().HasForeignKey(a => a.ChildId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<LessonRevision>().WithMany().HasForeignKey(a => a.LessonRevisionId).OnDelete(DeleteBehavior.Restrict);
            // Preserve the original request-key column and its existing unique index.
            b.Property(a => a.CreationRequestId).HasColumnName("MissionRevisionId");
            b.Property(a => a.Title).HasMaxLength(ChildMissionAssignment.MaxTitleLength);
            b.Property(a => a.Instructions).HasMaxLength(ChildMissionAssignment.MaxInstructionsLength);
            b.HasIndex(a => new { a.FamilyId, a.ChildId, a.CreationRequestId }).IsUnique();
            b.Property(a => a.PassingPercentage).HasConversion<string>();
        });
        builder.Entity<LessonAttempt>().HasOne<ChildMissionAssignment>().WithMany()
            .HasForeignKey(a => a.AssignmentId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<MissionRewardRequest>(b =>
        {
            b.ToTable(STNGConsts.DbTablePrefix + "MissionRewardRequests", STNGConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasOne<ChildMissionAssignment>().WithMany().HasForeignKey(r => r.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(r => new { r.AssignmentId, r.CompletionVersion }).IsUnique();
            b.HasIndex(r => new { r.AssignmentId, r.RequestId }).IsUnique();
        });
    }
}
