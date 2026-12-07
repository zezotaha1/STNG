using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using STNG.Assessments;
using STNG.Lessons;
using Volo.Abp.BackgroundJobs;
using Xunit;

namespace STNG;

public sealed class AssessmentGradingFixture : AuthenticationHostFixture
{
    public RecordingTutor Tutor { get; } = new();
    public TestEssayGrader Grader { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.Configure<AbpBackgroundJobOptions>(o => o.IsJobExecutionEnabled = true);
            services.Configure<AbpBackgroundJobWorkerOptions>(o => { o.JobPollPeriod = 250; o.DefaultFirstWaitDuration = 1; });

            services.AddSingleton<RetryOnceRewardExpiry>();
            services.AddSingleton<STNG.Missions.IFamilyRewardExpiry>(sp => sp.GetRequiredService<RetryOnceRewardExpiry>());
            services.Configure<LessonTutorOptions>(o => { o.MaximumMessagesPerSession = 8; o.SessionLifetime = TimeSpan.FromHours(1); });
            services.AddSingleton<ILessonTutorProvider>(Tutor);
            services.AddSingleton<IEssayGrader>(Grader);
        });
    }
}

public sealed class RetryOnceRewardExpiry(STNG.Missions.FamilyRewardExpiry schedule) : STNG.Missions.IFamilyRewardExpiry
{
    private int calls;
    public int Calls => Volatile.Read(ref calls);
    public Func<Task>? BeforeExpiry { get; set; }
    public async Task<DateTime> OriginalExpiryAsync(Guid familyId, DateTime earnedAt)
    {
        if (Interlocked.Increment(ref calls) == 1) throw new TimeoutException("Synthetic reward schedule outage.");
        if (BeforeExpiry != null) await BeforeExpiry();
        return await schedule.OriginalExpiryAsync(familyId,earnedAt);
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

public sealed class RecordingTutor : ILessonTutorProvider
{
    public List<string> Questions { get; } = new();
    public Task<int?> SelectPassageAsync(IReadOnlyList<string> passages, string question, CancellationToken token)
    {
        Assert.Equal("Divide equally.", Assert.Single(passages));
        Questions.Add(question);
        return Task.FromResult<int?>(0);
    }
}