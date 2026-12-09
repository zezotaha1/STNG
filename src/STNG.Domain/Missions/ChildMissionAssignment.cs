using System;
using System.Linq;
using STNG.Assessments;
using STNG.Lessons;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Missions;

public enum MissionCondition { ChildDeclaration, PassingAssessment }
public enum AssignmentState { Available, Completed, Reopened }

public sealed class ChildMissionAssignment : CreationAuditedAggregateRoot<Guid>
{
    public Guid FamilyId { get; private set; }
    public Guid ChildId { get; private set; }
    public Guid CreationRequestId { get; private set; }
    public const int MaxTitleLength = 200;
    public const int MaxInstructionsLength = 2000;
    public string? Title { get; private set; }
    public string? Instructions { get; private set; }
    public MissionCondition Condition { get; private set; }
    public Guid? LessonRevisionId { get; private set; }
    public int FixedRewardMinutes { get; private set; }
    public bool RequiresParentRewardApproval { get; private set; }
    public int RewardVersion { get; private set; }
    public Guid? RewardApprovedBy { get; private set; }
    public DateTime? RewardExpiresAt { get; private set; }
    public int UsedRewardMinutes { get; private set; }
    public decimal? PassingPercentage { get; private set; }
    public AssignmentState State { get; private set; }
    public int CompletionVersion { get; private set; }

    public static bool IsValidContent(MissionCondition condition, string? title, string? instructions)
    {
        if (condition == MissionCondition.ChildDeclaration && (title == null || instructions == null)) return false;
        return (title == null || title.Trim().Length is > 0 and <= MaxTitleLength)
            && (instructions == null || instructions.Trim().Length is > 0 and <= MaxInstructionsLength);
    }

    private ChildMissionAssignment() { }

    public ChildMissionAssignment(Guid id, Guid familyId, Guid childId, Guid creationRequestId,
        MissionCondition condition, Guid? lessonRevisionId, decimal? passingPercentage = null, int fixedRewardMinutes = 0, bool requiresParentRewardApproval = false,
        string? title = null, string? instructions = null) : base(id)
    {
        if (familyId == Guid.Empty || childId == Guid.Empty || creationRequestId == Guid.Empty ||
            !Enum.IsDefined(condition) || lessonRevisionId == Guid.Empty ||
            (condition == MissionCondition.PassingAssessment) != lessonRevisionId.HasValue)
            throw new BusinessException("STNG.Missions:InvalidAssignment");
        if (passingPercentage is < 0 or > 100 || passingPercentage.HasValue != lessonRevisionId.HasValue)
            throw new BusinessException("STNG.Missions:InvalidThreshold");
        if (fixedRewardMinutes < 0) throw new BusinessException("STNG.Missions:InvalidReward");
        Title = title?.Trim();
        Instructions = instructions?.Trim();
        if (!IsValidContent(condition,Title,Instructions))
            throw new BusinessException("STNG.Missions:InvalidContent");
        FixedRewardMinutes = fixedRewardMinutes;
        RequiresParentRewardApproval = requiresParentRewardApproval;
        PassingPercentage = passingPercentage;
        FamilyId = familyId;
        ChildId = childId;
        CreationRequestId = creationRequestId;
        Condition = condition;
        LessonRevisionId = lessonRevisionId;
    }

    public void DeclareDone(int expectedCompletionVersion)
    {
        if (Condition != MissionCondition.ChildDeclaration)
            throw new BusinessException("STNG.Missions:AssessmentRequired");
        EnsureVersion(expectedCompletionVersion);
        if (State == AssignmentState.Completed)
            throw new BusinessException("STNG.Missions:AlreadyCompleted");
        CompletionVersion++;
        State = AssignmentState.Completed;
    }

    public MissionRewardRequest Complete(Guid rewardId, Guid requestId, int expectedVersion,
        LessonAttempt? attempt, LessonRevision? revision)
    {
        if (requestId == Guid.Empty) throw new BusinessException("STNG.Missions:RequestRequired");
        if (Condition == MissionCondition.ChildDeclaration)
        {
            if (attempt != null) throw new BusinessException("STNG.Missions:InvalidAttempt");
            DeclareDone(expectedVersion);
            return new MissionRewardRequest(rewardId, this, requestId, null, null);
        }
        EnsureVersion(expectedVersion);
        var result = attempt?.Results.MaxBy(r => r.Version);
        if (State == AssignmentState.Completed || attempt == null || attempt.AssignmentId != Id ||
            attempt.AssignmentVersion != expectedVersion || attempt.ChildId != ChildId || attempt.FamilyId != FamilyId ||
            attempt.RevisionId != LessonRevisionId || revision?.Id != LessonRevisionId || revision?.Quiz == null ||
            result?.Passed != true || result.TotalPoints * 100m < revision.Quiz.Questions.Sum(q => q.Points) * PassingPercentage)
            throw new BusinessException("STNG.Missions:PassingResultRequired");
        CompletionVersion++;
        State = AssignmentState.Completed;
        return new MissionRewardRequest(rewardId, this, requestId, attempt.Id, result.Version);
    }

    public void ProcessReward(MissionRewardRequest request, DateTime originalExpiry)
    {
        if (!request.IsCurrent(this) || RewardVersion == CompletionVersion) return;
        RewardExpiresAt ??= originalExpiry;
        RewardVersion = CompletionVersion;
        RewardApprovedBy = null;
    }

    public bool ApproveReward(int version, Guid parent)
    {
        if (!RequiresParentRewardApproval || parent == Guid.Empty || State != AssignmentState.Completed ||
            RewardVersion != version || CompletionVersion != version || version == 0) return false;
        RewardApprovedBy ??= parent;
        return true;
    }

    public int SpendableRewardMinutes(DateTime now) =>
        State == AssignmentState.Completed && RewardVersion == CompletionVersion && RewardExpiresAt > now &&
        (!RequiresParentRewardApproval || RewardApprovedBy.HasValue) ? FixedRewardMinutes - UsedRewardMinutes : 0;

    public void CorrectProvisionalReward(int minutes)
    {
        if (minutes <= 0 || minutes > UsedRewardMinutes) throw new InvalidOperationException("Invalid provisional correction.");
        UsedRewardMinutes -= minutes;
    }

    public void SettleReservedReward(int minutes)
    {
        if (minutes <= 0 || minutes > FixedRewardMinutes - UsedRewardMinutes)
            throw new BusinessException("STNG.Missions:InvalidReservedReward");
        UsedRewardMinutes += minutes;
    }

    public void SpendRewardMinutes(int minutes, DateTime now)
    {
        if (minutes <= 0 || minutes > SpendableRewardMinutes(now))
            throw new BusinessException("STNG.Missions:InsufficientReward");
        UsedRewardMinutes += minutes;
    }

    public void Reopen(int expectedCompletionVersion)
    {
        EnsureVersion(expectedCompletionVersion);
        if (State != AssignmentState.Completed)
            throw new BusinessException("STNG.Missions:CompletionRequired");
        State = AssignmentState.Reopened;
    }

    private void EnsureVersion(int expected)
    {
        if (CompletionVersion != expected)
            throw new BusinessException("STNG.Missions:StaleCompletion");
    }
}
