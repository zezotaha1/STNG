using System;
using System.Threading.Tasks;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace STNG.EntityFrameworkCore;

[BackgroundJobName("stng.usage.reconcile")]
public sealed record ReconcilePermitArgs(Guid ChildId, Guid PermitId);

public class ReconcilePermitJob(WalletStore wallet, ICancellationTokenProvider cancellation)
    : AsyncBackgroundJob<ReconcilePermitArgs>, ITransientDependency
{
    [UnitOfWork(true)]
    public override Task ExecuteAsync(ReconcilePermitArgs args) =>
        wallet.ProvisionalAsync(args.ChildId,args.PermitId,cancellation.Token);
}
