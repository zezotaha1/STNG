using System;
using Volo.Abp.Domain.Entities;

namespace STNG.Wallet;

public class ReconciliationExperiment
{
    public TimeSpan? Grace { get; set; }
    public bool ChargeFullReservationProvisionally { get; set; }
}

public class UsagePermit : Entity<Guid>
{
    public Guid FamilyId { get; private set; }
    public Guid ChildId { get; private set; }
    public Guid DeviceId { get; private set; }
    public Guid RequestId { get; private set; }
    public int RequestedMinutes { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime EndsAt { get; private set; }
    public Guid? SubmittedReportId { get; private set; }
    public int? SubmittedMinutes { get; private set; }
    public DateTime? ReceivedAt { get; private set; }
    public DateTime? ProvisionalAt { get; private set; }
    public DateTime? ReconcileAfter { get; private set; }

    public void ScheduleReconciliation(TimeSpan grace)
    {
        if (grace <= TimeSpan.Zero || ReconcileAfter.HasValue) throw new ArgumentOutOfRangeException(nameof(grace));
        ReconcileAfter = EndsAt.Add(grace);
    }

    public bool Receive(Guid report, int minutes, DateTime now)
    {
        if (report == Guid.Empty || minutes < 0 || minutes > (EndsAt - StartedAt).TotalMinutes ||
            minutes > (now - StartedAt).TotalMinutes) return false;
        if (ReportId.HasValue) return ReportId == report && SettledMinutes == minutes;
        if (SubmittedReportId.HasValue) return SubmittedReportId == report && SubmittedMinutes == minutes;
        SubmittedReportId = report;
        SubmittedMinutes = minutes;
        ReceivedAt = now;
        return true;
    }

    public void MarkProvisional(DateTime now)
    {
        if (!ReconcileAfter.HasValue || ReconcileAfter > now || ProvisionalAt.HasValue || SettledMinutes.HasValue)
            throw new InvalidOperationException("Permit is ineligible for provisional accounting.");
        ProvisionalAt = now;
        Active = false;
    }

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
    public DateTime? TerminationRequestedAt { get; private set; }
    public Guid? TerminationRequestedByParentId { get; private set; }
    public DateTime? EndedByDeviceAt { get; private set; }

    public void RequestTermination(Guid parentId, DateTime now)
    {
        if (!Active || now >= EndsAt || TerminationRequestedAt.HasValue) return;
        TerminationRequestedAt = now;
        TerminationRequestedByParentId = parentId;
    }

    public void EndByDevice(DateTime now)
    {
        if (!Active || now >= EndsAt) return;
        EndedByDeviceAt = now;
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
