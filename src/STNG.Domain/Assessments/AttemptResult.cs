using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Volo.Abp.Domain.Entities;

namespace STNG.Assessments;

public class AttemptResult : Entity
{
    public Guid AttemptId { get; private set; }
    public int Version { get; private set; }
    public decimal TotalPoints { get; private set; }
    public bool Passed { get; private set; }
    public string AnswerPointsJson { get; private set; } = null!;
    public Guid? CorrectedByParentId { get; private set; }
    public string? CorrectionReason { get; private set; }

    private AttemptResult() { }
    internal AttemptResult(Guid attemptId, int version, IReadOnlyDictionary<Guid, decimal> points, bool passed, Guid? actor, string? reason)
    {
        AttemptId = attemptId;
        Version = version;
        TotalPoints = points.Values.Sum();
        AnswerPointsJson = JsonSerializer.Serialize(points);
        Passed = passed;
        CorrectedByParentId = actor;
        CorrectionReason = reason;
    }
    public override object[] GetKeys() => [AttemptId, Version];
}
