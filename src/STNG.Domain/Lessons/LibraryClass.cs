using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace STNG.Lessons;

public class LibraryClass : AggregateRoot<Guid>
{
    public Guid FamilyId { get; private set; }
    public string Name { get; private set; } = null!;
    public string NormalizedName { get; private set; } = null!;

    private LibraryClass() { }
    public LibraryClass(Guid id, Guid scopeId, string name) : base(id)
    {
        FamilyId = scopeId;
        Name = Check.NotNullOrWhiteSpace(name, nameof(name)).Trim();
        NormalizedName = Name.ToUpperInvariant();
    }
}
