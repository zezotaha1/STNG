using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using STNG.FileManagement;
using Volo.Abp;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace STNG.Lessons;

[Authorize,RemoteService(false),UnitOfWork(true)]
public class PdfLessonImportAppService(PdfImportAccess access,IRepository<PdfLessonImport,Guid> imports,
    IRepository<FileAsset,Guid> files,IRepository<Lesson,Guid> lessons,IBackgroundJobManager jobs)
    : STNGAppService, IPdfLessonImportAppService
{
    public virtual async Task<PdfImportDto> StartAsync(Guid familyId,StartPdfImportDto input,CancellationToken token)
    {
        var (_,file) = await access.RequireAsync(familyId,input.FileId,token);
        var userId = CurrentUser.GetId();
        var existing = await imports.FindAsync(i => i.FamilyId == familyId && i.RequestedByUserId == userId && i.RequestId == input.RequestId,cancellationToken:token);
        if (existing != null)
        {
            if (existing.FileId != input.FileId || existing.RequestedCount != input.RequestedCount) throw new BusinessException("STNG:StalePdfImport");
            return Map(existing);
        }
        if (!file.PdfSourceFamilyId.HasValue)
        {
            file.PinPdfSource(familyId);
            await files.UpdateAsync(file,cancellationToken:token);
        }
        var import = new PdfLessonImport(GuidGenerator.Create(),familyId,file,userId,input.RequestId,input.RequestedCount);
        await imports.InsertAsync(import,autoSave:true,cancellationToken:token);
        await jobs.EnqueueAsync(new ProcessPdfImportArgs(import.Id));
        return Map(import);
    }
    private async Task<(PdfLessonImport Import, Guid Actor)> LoadAsync(Guid familyId,Guid id,CancellationToken token)
    {
        var import = await imports.FindAsync(i => i.Id == id && i.FamilyId == familyId,cancellationToken:token)
            ?? throw new EntityNotFoundException(typeof(PdfLessonImport),id);
        var (parent,file) = await access.RequireAsync(familyId,import.FileId,token);
        if (file.PdfSourceFamilyId != familyId || file.ContentHash != import.ContentHash) throw new BusinessException("STNG:StalePdfImport");
        return (import,parent);
    }
    public virtual async Task<PdfImportDto> GetAsync(Guid familyId,Guid id,CancellationToken token)
        => Map((await LoadAsync(familyId,id,token)).Import);
    public virtual async Task<PdfImportDto> AdjustAsync(Guid familyId,Guid id,AdjustPdfImportDto input,CancellationToken token)
    {
        var (import,_) = await LoadAsync(familyId,id,token);
        import.Adjust(input.Version,input.Sections.Select(s => new PdfLessonSection(s.Title,s.Content,s.FirstPage,s.LastPage)).ToArray());
        await imports.UpdateAsync(import,autoSave:true,cancellationToken:token);
        return Map(import);
    }
    public virtual async Task<PdfImportDto> AcceptAsync(Guid familyId,Guid id,AcceptPdfImportDto input,CancellationToken token)
    {
        var (import,actor) = await LoadAsync(familyId,id,token);
        var drafts = import.Accept(input.Version,input.Selected,actor,GuidGenerator.Create);
        await lessons.InsertManyAsync(drafts,cancellationToken:token);
        await imports.UpdateAsync(import,autoSave:true,cancellationToken:token);
        return Map(import);
    }
    private static PdfImportDto Map(PdfLessonImport i) => new(i.Id,i.Version,
        i.Sections?.Select(s => new PdfSectionDto(s.Title,s.Content,s.FirstPage,s.LastPage)).ToList(),i.DraftIds,i.GetExtractionFailure());
}
