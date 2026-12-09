using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using STNG.Children;
using STNG.Families;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Uow;

namespace STNG.ChildDevices;

public class ChildEnrollmentManager : DomainService
{
    private readonly IRepository<ChildPairingRequest, Guid> _requests;
    private readonly IRepository<ChildDevice, Guid> _devices;
    private readonly IRepository<ChildProfile, Guid> _children;
    private readonly IRepository<Family, Guid> _families;
    private readonly FamilyManager _familyManager;
    private readonly ChildDeviceOptions _options;

    public ChildEnrollmentManager(IRepository<ChildPairingRequest, Guid> requests, IRepository<ChildDevice, Guid> devices,
        IRepository<ChildProfile, Guid> children, IRepository<Family, Guid> families, FamilyManager familyManager,
        IOptions<ChildDeviceOptions> options)
    {
        _requests = requests;
        _devices = devices;
        _children = children;
        _families = families;
        _familyManager = familyManager;
        _options = options.Value;
    }

    [UnitOfWork(true)]
    public virtual Task<ChildPairingRequest> StartAsync(string publicKey, CancellationToken token)
    {
        var request = new ChildPairingRequest(GuidGenerator.Create(), publicKey, Clock.Now, _options.PairingLifetime);
        return _requests.InsertAsync(request, autoSave: true, cancellationToken: token);
    }

    [UnitOfWork(true)]
    public virtual async Task<ChildDevice> ApproveAsync(Guid requestId, Guid familyId, Guid childId, Guid parentUserId,
        CancellationToken token)
    {
        var parent = await _familyManager.GetParentByUserIdAsync(parentUserId, token);
        var families = await _families.WithDetailsAsync(x => x.Members);
        var family = await AsyncExecuter.SingleOrDefaultAsync(families.Where(f => f.Id == familyId &&
            f.Members.Any(m => m.ParentId == parent.Id && m.Status == FamilyMemberStatus.Active)), token)
            ?? throw new BusinessException(FamilyErrorCodes.NotFound);
        family.RequireAdministrator(parent.Id);
        if (!await _children.AnyAsync(c => c.Id == childId && c.FamilyId == familyId && c.Status == ChildStatus.Active, token))
            throw new BusinessException("STNG:ChildPairingDenied");

        var request = await _requests.GetAsync(requestId, cancellationToken: token);
        var now = Clock.Now;
        if (request.State != PairingState.Pending || now >= request.ExpiresAt) throw new BusinessException("STNG:ChildPairingDenied");
        var devices = await _devices.GetListAsync(d => d.ChildId == childId && d.State != ChildDeviceState.Revoked,
            cancellationToken: token);
        foreach (var expired in devices.Where(d => d.State == ChildDeviceState.Reserved && d.ReservationExpiresAt <= now))
        {
            expired.ReleaseExpiredReservation(now);
            await _devices.UpdateAsync(expired, autoSave: true, cancellationToken: token);
        }

        var slot = Enumerable.Range(1, ChildDeviceOptions.PairedDeviceLimit)
            .FirstOrDefault(n => devices.All(d => d.State == ChildDeviceState.Revoked || d.Slot != n));
        if (slot == 0) throw new BusinessException("STNG:ChildDeviceLimit");
        request.Approve(familyId, childId, parent.Id, now);
        await _requests.UpdateAsync(request, cancellationToken: token);
        var device = new ChildDevice(GuidGenerator.Create(), request, slot);
        return await _devices.InsertAsync(device, autoSave: true, cancellationToken: token);
    }

    [UnitOfWork(true)]
    public virtual async Task<(ChildProfile Child, ChildDevice Device)> ExchangeAsync(Guid requestId, byte[] signature,
        CancellationToken token, string? platform = null)
    {
        var request = await _requests.GetAsync(requestId, cancellationToken: token);
        var device = await _devices.FindAsync(d => d.PairingRequestId == requestId, cancellationToken: token)
            ?? throw new BusinessException("STNG:ChildPairingDenied");
        var child = await _children.GetAsync(device.ChildId, cancellationToken: token);
        if (child.Status != ChildStatus.Active || request.FamilyId != child.FamilyId ||
            !await _families.AnyAsync(f => f.Id == child.FamilyId && f.Status == FamilyStatus.Active, token))
            throw new BusinessException("STNG:ChildPairingDenied");
        var now = Clock.Now;
        request.Consume(signature, now);
        device.Activate(request, now, platform);
        await _requests.UpdateAsync(request, cancellationToken: token);
        await _devices.UpdateAsync(device, autoSave: true, cancellationToken: token);
        return (child, device);
    }
}
