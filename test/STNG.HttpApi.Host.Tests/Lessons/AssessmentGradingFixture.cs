using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using STNG.Assessments;
using Volo.Abp.BackgroundJobs;
using Xunit;

namespace STNG;

public sealed class AssessmentGradingFixture : AuthenticationHostFixture
{
    public TestEssayGrader Grader { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.Configure<AbpBackgroundJobOptions>(o => o.IsJobExecutionEnabled = true);
            services.Configure<AbpBackgroundJobWorkerOptions>(o => { o.JobPollPeriod = 250; o.DefaultFirstWaitDuration = 1; });
            services.AddSingleton<IEssayGrader>(Grader);
        });
    }
}

public sealed class TestEssayGrader : IEssayGrader
{
    public volatile bool Available;
    public TaskCompletionSource FirstFailure { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task<EssayEvaluation> EvaluateAsync(EssayGradingInput input, CancellationToken token)
    {
        if (!Available) { FirstFailure.TrySetResult(); throw new TimeoutException(); }
        return Task.FromResult(new EssayEvaluation(Guid.NewGuid(), input.AttemptId, input.RevisionId, input.QuestionId,
            50m, new Dictionary<string,string> { ["parts"] = "Partly correct." }));
    }
}

[CollectionDefinition("Assessment grading host", DisableParallelization = true)]
public class AssessmentGradingCollection : ICollectionFixture<AssessmentGradingFixture> { }
