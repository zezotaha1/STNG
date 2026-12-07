using System;
using System.Threading.Tasks;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace STNG.Lessons;

[BackgroundJobName("stng.lessons.generate-questions")]
public sealed record GenerateQuestionsArgs(Guid GenerationId);

public class GenerateQuestionsJob(IRepository<QuestionGeneration, Guid> requests, IQuestionSuggestionProvider provider,
    ICancellationTokenProvider cancellation) : AsyncBackgroundJob<GenerateQuestionsArgs>, ITransientDependency
{
    [UnitOfWork(true)]
    public override async Task ExecuteAsync(GenerateQuestionsArgs args)
    {
        var token = cancellation.Token;
        var request = await requests.GetAsync(args.GenerationId, cancellationToken: token);
        if (request.Suggestions != null) return;
        request.Receive(await provider.GenerateAsync(request.SourceContent, request.Kind, request.Count, token));
        await requests.UpdateAsync(request, autoSave: true, cancellationToken: token);
    }
}
