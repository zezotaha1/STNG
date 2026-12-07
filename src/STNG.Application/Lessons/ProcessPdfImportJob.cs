using System;
using System.IO;
using Microsoft.AspNetCore.Identity;
using Volo.Abp.Identity;
using System.Security.Cryptography;
using System.Threading.Tasks;
using STNG.FileManagement;
using Volo.Abp;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace STNG.Lessons;

[BackgroundJobName("stng.lessons.import-pdf")]
public sealed record ProcessPdfImportArgs(Guid ImportId);

public class ProcessPdfImportJob(IRepository<PdfLessonImport,Guid> imports, PdfImportAccess access, IFileStorage storage,
    Microsoft.Extensions.Options.IOptions<PdfExtractionOptions> limits, IPdfLessonDraftProvider provider, ICurrentPrincipalAccessor principal, IdentityUserManager users,
    IUserClaimsPrincipalFactory<Volo.Abp.Identity.IdentityUser> claims, ICancellationTokenProvider cancellation)
    : AsyncBackgroundJob<ProcessPdfImportArgs>, ITransientDependency
{
    [UnitOfWork(true)]
    public override async Task ExecuteAsync(ProcessPdfImportArgs args)
    {
        var token = cancellation.Token;
        var import = await imports.GetAsync(args.ImportId,cancellationToken:token);
        if (import.Sections != null || import.GetExtractionFailure() != null) return;
        var user = await users.FindByIdAsync(import.RequestedByUserId.ToString());
        if (user == null || !user.IsActive) throw new Volo.Abp.Authorization.AbpAuthorizationException();
        using var scope = principal.Change(await claims.CreateAsync(user));
        var (_,file) = await access.RequireAsync(import.FamilyId,import.FileId,token);
        if (file.PdfSourceFamilyId != import.FamilyId || file.ContentHash != import.ContentHash) throw new BusinessException("STNG:StalePdfImport");
        await using var source = await storage.OpenReadAsync(file.StorageKey,token);
        using var copy = new MemoryStream();
        await source.CopyToAsync(copy,token);
        copy.Position = 0;
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(copy,token));
        if (!hash.Equals(import.ContentHash,StringComparison.OrdinalIgnoreCase) || copy.Length < 5 ||
            !copy.GetBuffer().AsSpan(0,5).SequenceEqual("%PDF-"u8)) throw new BusinessException("STNG:InvalidPdfImport");
        copy.Position = 0;
        var extraction = PdfLessonTextExtractor.Read(copy,limits.Value,token);
        if (extraction.Failure != null) import.RejectExtraction(extraction.Failure);
        else
        {
            var sections = await provider.ProposeAsync(extraction.Pages,import.RequestedCount,token);
            if (System.Linq.Enumerable.Any(sections,s => s.LastPage > extraction.Pages.Count))
                throw new BusinessException("STNG:InvalidPdfImport");
            import.Receive(sections);
        }
        await imports.UpdateAsync(import,autoSave:true,cancellationToken:token);
    }
}
