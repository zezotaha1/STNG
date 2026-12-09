using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using STNG.FileManagement;
using STNG.Families;
using STNG.Lessons;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace STNG.EntityFrameworkCore;

public class PdfLessonImportConfiguration : IEntityTypeConfiguration<PdfLessonImport>
{
    public void Configure(EntityTypeBuilder<PdfLessonImport> b)
    {
        b.ToTable(STNGConsts.DbTablePrefix + "PdfLessonImports", STNGConsts.DbSchema);
        b.ConfigureByConvention();
        b.HasIndex(x => new { x.FamilyId, x.RequestedByUserId, x.RequestId }).IsUnique();
        b.Property(x => x.Version).IsConcurrencyToken();
        b.HasOne<FileAsset>().WithMany().HasForeignKey(x => x.FileId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Family>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Sections).HasConversion(v => JsonSerializer.Serialize(v,(JsonSerializerOptions?)null),
            s => JsonSerializer.Deserialize<IReadOnlyList<PdfLessonSection>>(s,(JsonSerializerOptions?)null));
        b.Property(x => x.DraftIds).HasConversion(v => JsonSerializer.Serialize(v,(JsonSerializerOptions?)null),
            s => JsonSerializer.Deserialize<IReadOnlyList<Guid>>(s,(JsonSerializerOptions?)null));
    }
}
