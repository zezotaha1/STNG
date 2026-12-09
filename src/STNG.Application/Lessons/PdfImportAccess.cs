using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using STNG.Families;
using STNG.FileManagement;
using STNG.Permissions;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Users;

namespace STNG.Lessons;

public class PdfImportAccess(ICurrentUser user, FamilyManager parents, IRepository<Family,Guid> families,
    IRepository<FileAsset,Guid> files, IAsyncQueryableExecuter queries, IFileAuthorizationService fileAccess,
    IPermissionChecker permissions) : ITransientDependency
{
    public async Task<(Guid ParentId, FileAsset File)> RequireAsync(Guid familyId, Guid fileId, CancellationToken token)
    {
        var parent = await parents.GetParentByUserIdAsync(user.GetId(),token);
        var family = await queries.SingleOrDefaultAsync((await families.WithDetailsAsync(f => f.Members)).Where(f =>
            f.Id == familyId && f.Members.Any(m => m.ParentId == parent.Id && m.Status == FamilyMemberStatus.Active)),token)
            ?? throw new BusinessException(FamilyErrorCodes.NotFound);
        family.EnsureActive();
        if (family.RequireMember(parent.Id).Role == FamilyMemberRole.Member &&
            !await permissions.IsGrantedAsync(STNGPermissions.Library.ImportPdf)) throw new AbpAuthorizationException();
        var file = await queries.SingleOrDefaultAsync((await files.WithDetailsAsync(f => f.References)).Where(f => f.Id == fileId),token)
            ?? throw new AbpAuthorizationException();
        await fileAccess.EnsureGrantedAsync(file, FileAccessOperation.Read, token);
        if (file.PdfSourceFamilyId.HasValue && file.PdfSourceFamilyId != familyId) throw new AbpAuthorizationException();
        var familyRefs = file.References.Where(r => string.Equals(r.ResourceType,"family",StringComparison.OrdinalIgnoreCase)).ToList();
        if (familyRefs.Count > 0 && !familyRefs.Any(r => Guid.TryParse(r.ResourceId,out var id) && id == familyId))
            throw new AbpAuthorizationException();
        if (familyRefs.Count == 0 && !file.PdfSourceFamilyId.HasValue && (file.References.Count > 0 || file.OwnerUserId != user.GetId()))
            throw new AbpAuthorizationException();
        return (parent.Id,file);
    }
}
