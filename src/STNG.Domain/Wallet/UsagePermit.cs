using System;
using Volo.Abp.Domain.Entities;

namespace STNG.Wallet;

public class UsagePermit : Entity<Guid>
{
    public Guid FamilyId { get; private set; }
    public Guid ChildId { get; private set; }
    public Guid DeviceId { get; private set; }
    public Guid RequestId { get; private set; }
    public int RequestedMinutes { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime EndsAt { get; private set; }
    public int? SettledMinutes { get; private set; }
    public Guid? ReportId { get; private set; }
    public void Settle(Guid reportId, int used)
    {
        if (reportId == Guid.Empty || SettledMinutes.HasValue || used < 0 || used > (EndsAt - StartedAt).TotalMinutes)
            throw new InvalidOperationException("Invalid settlement.");
        ReportId = reportId;
        SettledMinutes = used;
        Active = false;
    }
    public bool Active { get; private set; }
    private UsagePermit() { }
    public UsagePermit(Guid id, Guid family, Guid child, Guid device, Guid request, int requested, DateTime start, DateTime end) : base(id)
    {
        FamilyId = family; ChildId = child; DeviceId = device; RequestId = request;
        RequestedMinutes = requested; StartedAt = start; EndsAt = end; Active = true;
    }
}

public class PermitReservation : Entity<Guid>
{
    public Guid PermitId { get; private set; }
    public Guid LotId { get; private set; }
    public int Minutes { get; private set; }
    public TimeSource Source { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public int AllocationOrder { get; private set; }
    private PermitReservation() { }
    public PermitReservation(Guid id, Guid permit, TimeLot lot, int minutes, int order) : base(id)
    { PermitId = permit; LotId = lot.Id; Minutes = minutes; Source = lot.Source; ExpiresAt = lot.ExpiresAt; AllocationOrder = order; }
}

public class ChildUsageWindow
{
    public Guid FamilyId { get; set; }
    public Guid ChildId { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
    public int MaximumPermitMinutes { get; set; }
}
