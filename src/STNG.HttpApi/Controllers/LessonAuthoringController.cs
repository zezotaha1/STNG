using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STNG.Lessons;

namespace STNG.Controllers;

[ApiController, Authorize(Policy = "ParentBearer"), Route("api/families/{familyId:guid}/lessons")]
public class LessonAuthoringController(ILessonAuthoringAppService lessons) : STNGController
{
    [HttpPost]
    public Task<LessonAuthoringDto> Create(Guid familyId, CreateLessonDto input, CancellationToken token) =>
        lessons.CreateAsync(familyId, input, token);

    [HttpPut("{lessonId:guid}/classification")]
    public Task<LessonAuthoringDto> Classify(Guid familyId, Guid lessonId, ClassifyLessonDto input, CancellationToken token) =>
        lessons.ClassifyAsync(familyId, lessonId, input, token);

    [HttpGet("{lessonId:guid}")]
    public Task<LessonAuthoringDto> Get(Guid familyId, Guid lessonId, CancellationToken token) =>
        lessons.GetAsync(familyId, lessonId, token);

    [HttpPut("{lessonId:guid}/draft")]
    public Task<LessonAuthoringDto> SaveDraft(Guid familyId, Guid lessonId, SaveLessonDraftDto input, CancellationToken token) =>
        lessons.SaveDraftAsync(familyId, lessonId, input, token);

    [HttpPut("{lessonId:guid}/draft/quiz")]
    public Task<LessonAuthoringDto> SaveQuiz(Guid familyId, Guid lessonId, SaveQuizDraftDto input, CancellationToken token) =>
        lessons.SaveQuizAsync(familyId, lessonId, input, token);

    [HttpPost("{lessonId:guid}/publish")]
    public Task<PublishedLessonDto> Publish(Guid familyId, Guid lessonId, PublishLessonDto input, CancellationToken token) =>
        lessons.PublishAsync(familyId, lessonId, input, token);

    [HttpGet("{lessonId:guid}/revisions/{revisionId:guid}")]
    public Task<PublishedLessonDto> GetRevision(Guid familyId, Guid lessonId, Guid revisionId, CancellationToken token) =>
        lessons.GetRevisionAsync(familyId, lessonId, revisionId, token);

    [HttpPut("{lessonId:guid}/revisions/{revisionId:guid}/self-study/{childId:guid}")]
    public Task AllowStudy(Guid familyId, Guid lessonId, Guid revisionId, Guid childId, CancellationToken token)
        => lessons.SetSelfStudyAsync(familyId, lessonId, revisionId, childId, true, token);

    [HttpDelete("{lessonId:guid}/revisions/{revisionId:guid}/self-study/{childId:guid}")]
    public Task WithdrawStudy(Guid familyId, Guid lessonId, Guid revisionId, Guid childId, CancellationToken token)
        => lessons.SetSelfStudyAsync(familyId, lessonId, revisionId, childId, false, token);
    [HttpPost("{lessonId:guid}/question-generations")]
    public async Task<IActionResult> Generate(Guid familyId, Guid lessonId, RequestQuestionsDto input, CancellationToken token)
        => Accepted(await lessons.RequestQuestionsAsync(familyId, lessonId, input, token));

    [HttpGet("{lessonId:guid}/question-generations/{generationId:guid}")]
    public Task<QuestionGenerationDto> Review(Guid familyId, Guid lessonId, Guid generationId, CancellationToken token)
        => lessons.ReviewQuestionsAsync(familyId, lessonId, generationId, token);

    [HttpPost("{lessonId:guid}/question-generations/{generationId:guid}/accept")]
    public Task<QuestionGenerationDto> Accept(Guid familyId, Guid lessonId, Guid generationId, AcceptQuestionsDto input, CancellationToken token)
        => lessons.AcceptQuestionsAsync(familyId, lessonId, generationId, input, token);
    [HttpPost("{lessonId:guid}/archive")]
    public Task Archive(Guid familyId, Guid lessonId, LessonMutationDto input, CancellationToken token) =>
        lessons.ArchiveAsync(familyId, lessonId, input, token);
}
