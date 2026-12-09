using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace STNG.Lessons;

public class LibrarySubject : AggregateRoot<Guid>
{
    public Guid ClassId { get; private set; }
    public string Name { get; private set; } = null!;
    public string NormalizedName { get; private set; } = null!;

    private LibrarySubject() { }
    public LibrarySubject(Guid id, Guid scopeId, string name) : base(id)
    {
        ClassId = scopeId;
        Name = Check.NotNullOrWhiteSpace(name, nameof(name)).Trim();
        NormalizedName = Name.ToUpperInvariant();
    }
}
