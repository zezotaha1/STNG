using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using STNG.Children;
using STNG.Families;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Identity;
using Volo.Abp.Uow;

namespace STNG.ChildDevices;

public sealed record AuthenticatedChild(Guid Id, Guid FamilyId, string DisplayName);

public class ChildSessionManager(
    IRepository<ChildDeviceSession, Guid> sessions,
    IRepository<ChildDevice, Guid> devices,
    IRepository<ChildPairingRequest, Guid> requests,
    IRepository<ChildProfile, Guid> children,
    IRepository<Family, Guid> families,
    IRepository<IdentityUser, Guid> users,
    FamilyManager familyManager,
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens,
    IOptions<ChildDeviceOptions> options) : DomainService
{
    [UnitOfWork(true)]
    public virtual async Task RevokeDeviceAsync(Guid familyId, Guid childId, Guid deviceId, Guid actorUserId, CancellationToken token)
    {
        var parent = await familyManager.GetParentByUserIdAsync(actorUserId, token);
        var familyQuery = await families.WithDetailsAsync(x => x.Members);
        var family = await AsyncExecuter.SingleOrDefaultAsync(familyQuery.Where(x => x.Id == familyId &&
            x.Members.Any(m => m.ParentId == parent.Id && m.Status == FamilyMemberStatus.Active)), token)
            ?? throw new BusinessException(FamilyErrorCodes.NotFound);
        family.RequireAdministrator(parent.Id);
        if (!await children.AnyAsync(c => c.Id == childId && c.FamilyId == familyId, token))
            throw new BusinessException("STNG:ChildPairingDenied");
        var device = await devices.FindAsync(d => d.Id == deviceId && d.ChildId == childId, cancellationToken: token)
            ?? throw new BusinessException("STNG:ChildPairingDenied");
        device.Revoke(parent.Id, Clock.Now);
        await devices.UpdateAsync(device, cancellationToken: token);
        var active = await sessions.GetListAsync(s => s.DeviceId == deviceId && s.RevokedAt == null, cancellationToken: token);
        foreach (var session in active)
        {
            await RevokeSessionAsync(session, token);
        }
    }

    public virtual async Task<(AuthenticatedChild Child, ChildDeviceSession Session)> RequireActiveAsync(
        Guid sessionId, Guid subject, string authorizationId, CancellationToken token)
    {
        var now = Clock.Now;
        var query = from s in await sessions.GetQueryableAsync()
                    join d in await devices.GetQueryableAsync() on s.DeviceId equals d.Id
                    join c in await children.GetQueryableAsync() on d.ChildId equals c.Id
                    join f in await families.GetQueryableAsync() on c.FamilyId equals f.Id
                    join u in await users.GetQueryableAsync() on c.IdentityUserId equals u.Id
                    where s.Id == sessionId && s.AuthorizationId == authorizationId && s.RevokedAt == null &&
                        s.ExpiresAt > now && s.InactivityExpiresAt > now && d.State == ChildDeviceState.Active &&
                        c.Status == ChildStatus.Active && f.Status == FamilyStatus.Active && u.Id == subject && u.IsActive
                    select new { Child = new AuthenticatedChild(c.Id, c.FamilyId, c.DisplayName), Session = s };
        var current = await AsyncExecuter.SingleOrDefaultAsync(query, token)
            ?? throw new BusinessException("STNG:ChildPairingDenied");
        var authorization = await authorizations.FindByIdAsync(authorizationId, token);
        if (authorization == null || !await authorizations.HasStatusAsync(authorization, OpenIddictConstants.Statuses.Valid, token))
            throw new BusinessException("STNG:ChildPairingDenied");
        return (current.Child, current.Session);
    }

    [UnitOfWork(true)]
    public virtual async Task<(AuthenticatedChild Child, ChildDeviceSession Session)> AuthenticateProofAsync(Guid sessionId,
        Guid subject, string authorizationId, string operation, string credential, string? proof, CancellationToken token)
    {
        var current = await RequireActiveAsync(sessionId, subject, authorizationId, token);
        var device = await devices.GetAsync(current.Session.DeviceId, cancellationToken: token);
        var request = await requests.GetAsync(device.PairingRequestId, cancellationToken: token);
        current.Session.VerifyAndRotateProof(request.PublicKey, operation, credential, proof);
        if (operation == "refresh") current.Session.Refresh(Clock.Now, options.Value.InactivityLifetime);
        await sessions.UpdateAsync(current.Session, autoSave: true, cancellationToken: token);
        return current;
    }

    public virtual Task<ChildDeviceSession> StartAsync(ChildDevice device, string authorizationId, CancellationToken token) =>
        sessions.InsertAsync(new ChildDeviceSession(device.PairingRequestId, device, authorizationId, Clock.Now, options.Value),
            autoSave: true, cancellationToken: token);

    public virtual async Task RevokeSessionAsync(ChildDeviceSession session, CancellationToken token)
    {
        session.Revoke(Clock.Now);
        await sessions.UpdateAsync(session, autoSave: true, cancellationToken: token);
        var authorization = await authorizations.FindByIdAsync(session.AuthorizationId, token);
        if (authorization != null && !await authorizations.TryRevokeAsync(authorization, token) &&
            !await authorizations.HasStatusAsync(authorization, OpenIddictConstants.Statuses.Revoked, token))
            throw new BusinessException("STNG:ChildPairingDenied");
        await tokens.RevokeByAuthorizationIdAsync(session.AuthorizationId, token);
    }
}
