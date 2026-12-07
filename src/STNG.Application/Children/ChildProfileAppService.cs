using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using STNG.Families;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Uow;
using Volo.Abp.Users;
using IdentityUser = Volo.Abp.Identity.IdentityUser;

namespace STNG.Children;

[Authorize, RemoteService(false), UnitOfWork(true)]
public class ChildProfileAppService : STNGAppService, IChildProfileAppService
{
    private readonly IRepository<ChildProfile, Guid> _children;
    private readonly IRepository<Family, Guid> _families;
    private readonly FamilyManager _familyManager;
    private readonly IdentityUserManager _users;

    public ChildProfileAppService(IRepository<ChildProfile, Guid> children, IRepository<Family, Guid> families,
        FamilyManager familyManager, IdentityUserManager users)
    {
        _children = children;
        _families = families;
        _familyManager = familyManager;
        _users = users;
    }

    private async Task<Guid> AuthorizeFamilyAsync(Guid familyId, bool ownerOnly, CancellationToken token)
    {
        var parent = await _familyManager.GetParentByUserIdAsync(CurrentUser.GetId(), token);
        var query = await _families.WithDetailsAsync(x => x.Members);
        var family = await AsyncExecuter.SingleOrDefaultAsync(query.Where(x => x.Id == familyId &&
            x.Members.Any(m => m.ParentId == parent.Id && m.Status == FamilyMemberStatus.Active)), token)
            ?? throw new BusinessException(FamilyErrorCodes.NotFound);
        if (ownerOnly) family.RequireOwner(parent.Id);
        else family.RequireAdministrator(parent.Id);
        return parent.Id;
    }

    public virtual async Task<ChildProfileDto> GetAsync(Guid familyId, Guid childId, CancellationToken token)
    {
        await AuthorizeFamilyAsync(familyId, false, token);
        return Map(await GetChildAsync(familyId, childId, token));
    }

    private async Task<ChildProfile> GetChildAsync(Guid familyId, Guid childId, CancellationToken token) =>
        await _children.FindAsync(x => x.FamilyId == familyId && x.Id == childId, cancellationToken: token)
        ?? throw new EntityNotFoundException(typeof(ChildProfile), childId);

    public virtual async Task<ChildProfileDto> CreateAsync(Guid familyId, CreateChildDto input, CancellationToken token)
    {
        var parentId = await AuthorizeFamilyAsync(familyId, false, token);
        if (input.RequestId == Guid.Empty) throw new BusinessException("STNG:ChildRequestIdRequired");
        var existing = await _children.FindAsync(x => x.FamilyId == familyId && x.CreatedByParentId == parentId &&
            x.CreationRequestId == input.RequestId, cancellationToken: token);
        if (existing != null) return Map(existing);

        var userId = GuidGenerator.Create();
        var child = new ChildProfile(GuidGenerator.Create(), familyId, userId, parentId, input.DisplayName,
            input.DateOfBirth.GetValueOrDefault(), DateOnly.FromDateTime(Clock.Now), input.RequestId);
        // Identity requires an email-shaped identifier. The reserved domain has no delivery route.
        var userName = "child-" + userId.ToString("N");
        var user = new IdentityUser(userId, userName, userName + "@child.invalid");
        (await _users.CreateAsync(user)).CheckErrors();
        await _children.InsertAsync(child, autoSave: true, cancellationToken: token);
        return Map(child);
    }

    public virtual async Task<PagedResultDto<ChildListItemDto>> GetListAsync(Guid familyId, PagedResultRequestDto input, CancellationToken token)
    {
        await AuthorizeFamilyAsync(familyId, false, token);
        var query = (await _children.GetQueryableAsync()).Where(x => x.FamilyId == familyId);
        var total = await AsyncExecuter.LongCountAsync(query, token);
        var rows = await AsyncExecuter.ToListAsync(query.OrderBy(x => x.DisplayName).ThenBy(x => x.Id)
            .Skip(input.SkipCount).Take(input.MaxResultCount)
            .Select(x => new ChildListItemDto { Id = x.Id, DisplayName = x.DisplayName, Status = x.Status }), token);
        return new PagedResultDto<ChildListItemDto>(total, rows);
    }

    public virtual Task<ChildProfileDto> UpdateBirthDateAsync(Guid familyId, Guid childId, UpdateChildBirthDateDto input, CancellationToken token) =>
        ChangeAsync(familyId, childId, input, false, child => child.ChangeDateOfBirth(input.DateOfBirth.GetValueOrDefault(),
            DateOnly.FromDateTime(Clock.Now)), token);

    public virtual Task<ChildProfileDto> SuspendAsync(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token) =>
        ChangeAsync(familyId, childId, input, false, child => child.Suspend(Clock.Now), token);

    public virtual Task<ChildProfileDto> ReactivateAsync(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token) =>
        ChangeAsync(familyId, childId, input, false, child => child.Reactivate(), token);

    public virtual Task<ChildProfileDto> ArchiveAsync(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token) =>
        ChangeAsync(familyId, childId, input, true, child => child.Archive(Clock.Now), token);

    private async Task<ChildProfileDto> ChangeAsync(Guid familyId, Guid childId, ChildMutationDto input, bool ownerOnly,
        Action<ChildProfile> change, CancellationToken token)
    {
        await AuthorizeFamilyAsync(familyId, ownerOnly, token);
        var child = await GetChildAsync(familyId, childId, token);
        if (child.ConcurrencyStamp != input.ConcurrencyStamp)
            throw new AbpDbConcurrencyException("The child profile has changed.");
        change(child);
        await _children.UpdateAsync(child, autoSave: true, cancellationToken: token);
        return Map(child);
    }

    private static ChildProfileDto Map(ChildProfile child) => new()
    {
        Id = child.Id, DisplayName = child.DisplayName, DateOfBirth = child.DateOfBirth,
        Status = child.Status, ConcurrencyStamp = child.ConcurrencyStamp
    };
}
