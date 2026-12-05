using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using STNG.Missions;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace STNG.Missions;

public interface IFamilyRewardExpiry
{
    Task<DateTime> OriginalExpiryAsync(Guid familyId, DateTime earnedAt);
}

[BackgroundJobName("stng.missions.process-reward")]
public sealed record ProcessMissionRewardArgs(Guid RequestId);

public class ProcessMissionRewardJob(IRepository<MissionRewardRequest, Guid> requests,
    IRepository<ChildMissionAssignment, Guid> assignments, IServiceProvider services)
    : AsyncBackgroundJob<ProcessMissionRewardArgs>, ITransientDependency
{
    [UnitOfWork(true)]
    public override async Task ExecuteAsync(ProcessMissionRewardArgs args)
    {
        var request = await requests.GetAsync(args.RequestId);
        var assignment = await assignments.GetAsync(request.AssignmentId);
        if (!request.IsCurrent(assignment) || assignment.FixedRewardMinutes == 0 ||
            assignment.RewardVersion == request.CompletionVersion) return;
        var first = request.CompletionVersion == 1 ? request : await requests.GetAsync(
            r => r.AssignmentId == assignment.Id && r.CompletionVersion == 1);
        var expiry = assignment.RewardExpiresAt ?? await services.GetRequiredService<IFamilyRewardExpiry>()
            .OriginalExpiryAsync(assignment.FamilyId,first.CreationTime);
        assignment.ProcessReward(request,expiry);
        await assignments.UpdateAsync(assignment,autoSave:true);
    }
}
