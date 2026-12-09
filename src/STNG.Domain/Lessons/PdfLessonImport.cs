using System;
using System.Collections.Generic;
using Volo.Abp.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using STNG.FileManagement;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Lessons;

public record PdfLessonSection(string Title, string Content, int FirstPage, int LastPage);
public record PdfTextPage(int Number, string Text);

public interface IPdfLessonDraftProvider
{
    Task<IReadOnlyList<PdfLessonSection>> ProposeAsync(IReadOnlyList<PdfTextPage> pages, int? requestedCount, CancellationToken token);
}

// The import owns one reviewed split of a pinned PDF. Lessons remain separate aggregate roots.
public class PdfLessonImport : AuditedAggregateRoot<Guid>
{
    public Guid FamilyId { get; private set; }
    public Guid FileId { get; private set; }
    public string ContentHash { get; private set; } = null!;
    public Guid RequestedByUserId { get; private set; }
    public Guid RequestId { get; private set; }
    public int? RequestedCount { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyList<PdfLessonSection>? Sections { get; private set; }
    public IReadOnlyList<Guid>? DraftIds { get; private set; }
    public Guid? ReviewedByParentId { get; private set; }
    private PdfLessonImport() { }
    public PdfLessonImport(Guid id, Guid familyId, FileAsset file, Guid userId, Guid requestId, int? count) : base(id)
    {
        if (file.PdfSourceFamilyId != familyId || requestId == Guid.Empty || count <= 0)
            throw new BusinessException("STNG:InvalidPdfImport");
        FamilyId = familyId;
        FileId = file.Id;
        ContentHash = file.ContentHash!;
        RequestedByUserId = userId;
        RequestId = requestId;
        RequestedCount = count;
    }
    public string? GetExtractionFailure() => this.GetProperty<string>("ExtractionFailure");

    public void RejectExtraction(string reason)
    {
        if (Sections != null || GetExtractionFailure() != null) return;
        this.SetProperty("ExtractionFailure",reason);
        Version++;
    }

    public void Receive(IReadOnlyList<PdfLessonSection> sections)
    {
        if (GetExtractionFailure() != null) throw new BusinessException("STNG:InvalidPdfImport");
        if (Sections != null) return;
        SetSections(sections);
    }
    public void Adjust(int expectedVersion, IReadOnlyList<PdfLessonSection> sections)
    {
        CheckReview(expectedVersion);
        SetSections(sections);
    }
    private void SetSections(IReadOnlyList<PdfLessonSection> sections)
    {
        if (sections == null || sections.Count == 0 || sections.Any(s => s == null || string.IsNullOrWhiteSpace(s.Title) ||
            string.IsNullOrWhiteSpace(s.Content) || s.FirstPage < 1 || s.LastPage < s.FirstPage))
            throw new BusinessException("STNG:InvalidPdfImport");
        Sections = Array.AsReadOnly(sections.ToArray());
        Version++;
    }
    private void CheckReview(int expectedVersion)
    {
        if (Sections == null || DraftIds != null || Version != expectedVersion)
            throw new BusinessException("STNG:StalePdfImport");
    }
    public IReadOnlyList<Lesson> Accept(int expectedVersion, IReadOnlyList<int> selected, Guid parentId, Func<Guid> nextId)
    {
        CheckReview(expectedVersion);
        if (selected == null || selected.Count == 0 || selected.Distinct().Count() != selected.Count ||
            selected.Any(i => i < 0 || i >= Sections!.Count)) throw new BusinessException("STNG:InvalidPdfImport");
        var drafts = new List<Lesson>();
        foreach (var index in selected)
        {
            var section = Sections![index];
            var lesson = new Lesson(nextId(), FamilyId, parentId, nextId(), section.Title);
            lesson.SaveDraft(section.Title, section.Content);
            drafts.Add(lesson);
        }
        DraftIds = drafts.Select(d => d.Id).ToArray();
        ReviewedByParentId = parentId;
        Version++;
        return drafts;
    }
}
