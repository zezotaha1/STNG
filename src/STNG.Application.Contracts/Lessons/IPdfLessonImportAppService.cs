using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Auditing;

namespace STNG.Lessons;

public record StartPdfImportDto(Guid RequestId, Guid FileId, int? RequestedCount);
public record PdfSectionDto(string Title,string Content,int FirstPage,int LastPage);
[DisableAuditing]
public record AdjustPdfImportDto(int Version,[Required] List<PdfSectionDto> Sections);
public record AcceptPdfImportDto(int Version,[Required] List<int> Selected);
[DisableAuditing]
public record PdfImportDto(Guid Id,int Version,IReadOnlyList<PdfSectionDto>? Sections,IReadOnlyList<Guid>? DraftIds, string? ExtractionFailure = null);
public interface IPdfLessonImportAppService : IApplicationService
{
    Task<PdfImportDto> StartAsync(Guid familyId,StartPdfImportDto input,CancellationToken token);
    Task<PdfImportDto> GetAsync(Guid familyId,Guid id,CancellationToken token);
    Task<PdfImportDto> AdjustAsync(Guid familyId,Guid id,AdjustPdfImportDto input,CancellationToken token);
    Task<PdfImportDto> AcceptAsync(Guid familyId,Guid id,AcceptPdfImportDto input,CancellationToken token);
}
