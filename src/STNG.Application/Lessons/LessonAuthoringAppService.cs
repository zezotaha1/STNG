using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using STNG.Families;
using STNG.Permissions;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace STNG.Lessons;

[Authorize, RemoteService(false), UnitOfWork(true)]
public class LessonAuthoringAppService(IRepository<Lesson, Guid> lessons, IRepository<LessonRevision, Guid> revisions,
    IRepository<Family, Guid> families, IRepository<SelfStudyAccess, Guid> grants, IRepository<STNG.Children.ChildProfile, Guid> children, FamilyManager parents, IPermissionChecker permissions,
    IRepository<LibraryClass, Guid> classes, IRepository<LibrarySubject, Guid> subjects,
    IRepository<QuestionGeneration, Guid> generations, Volo.Abp.BackgroundJobs.IBackgroundJobManager jobs, IUnitOfWorkManager units) : STNGAppService, ILessonAuthoringAppService
{
    private async Task<(Guid ParentId, FamilyMemberRole Role)> ActorAsync(Guid familyId, CancellationToken token)
    {
        var actor = await parents.GetParentByUserIdAsync(CurrentUser.GetId(), token);
        var query = await families.WithDetailsAsync(f => f.Members);
        var family = await AsyncExecuter.SingleOrDefaultAsync(query.Where(f => f.Id == familyId &&
            f.Members.Any(m => m.ParentId == actor.Id && m.Status == FamilyMemberStatus.Active)), token)
            ?? throw new BusinessException(FamilyErrorCodes.NotFound);
        family.EnsureActive();
        return (actor.Id, family.RequireMember(actor.Id).Role);
    }

    private async Task CheckAuthorAsync((Guid ParentId, FamilyMemberRole Role) actor, Guid? authorId, string permission)
    {
        if (actor.Role == FamilyMemberRole.Member &&
            (authorId.HasValue && authorId != actor.ParentId || !await permissions.IsGrantedAsync(permission)))
            throw new AbpAuthorizationException();
    }

    private async Task<Lesson> FindAsync(Guid familyId, Guid lessonId, CancellationToken token) =>
        await lessons.FindAsync(x => x.Id == lessonId && x.FamilyId == familyId, cancellationToken: token)
        ?? throw new EntityNotFoundException(typeof(Lesson), lessonId);

    public virtual async Task<LessonAuthoringDto> CreateAsync(Guid familyId, CreateLessonDto input, CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        await CheckAuthorAsync(actor, null, STNGPermissions.Library.Author);
        if (input.RequestId == Guid.Empty) throw new BusinessException("STNG:LessonRequestRequired");
        var existing = await lessons.FindAsync(x => x.FamilyId == familyId && x.AuthorParentId == actor.ParentId &&
            x.CreationRequestId == input.RequestId, cancellationToken: token);
        if (existing != null) return Map(existing);
        var lesson = new Lesson(GuidGenerator.Create(), familyId, actor.ParentId, input.RequestId, input.Title);
        await SetClassificationAsync(lesson,input.ClassId,input.SubjectId,token);
        await lessons.InsertAsync(lesson, autoSave: true, cancellationToken: token);
        return Map(lesson);
    }

    private async Task SetClassificationAsync(Lesson lesson, Guid? classId, Guid? subjectId, CancellationToken token)
    {
        var grade = classId.HasValue ? await classes.FindAsync(x => x.Id == classId && x.FamilyId == lesson.FamilyId,cancellationToken:token) : null;
        var subject = subjectId.HasValue && grade != null ? await subjects.FindAsync(x => x.Id == subjectId && x.ClassId == grade.Id,cancellationToken:token) : null;
        if (classId != grade?.Id || subjectId != subject?.Id) throw new BusinessException("STNG.Library:1003");
        lesson.Classify(grade,subject);
    }

    public virtual async Task<LessonAuthoringDto> ClassifyAsync(Guid familyId, Guid lessonId, ClassifyLessonDto input, CancellationToken token)
    {
        var actor = await ActorAsync(familyId,token);
        var lesson = await FindAsync(familyId,lessonId,token);
        await CheckAuthorAsync(actor,lesson.AuthorParentId,STNGPermissions.Library.Author);
        CheckStamp(lesson,input);
        await SetClassificationAsync(lesson,input.ClassId,input.SubjectId,token);
        await lessons.UpdateAsync(lesson,autoSave:true,cancellationToken:token);
        return Map(lesson);
    }

    public virtual async Task<LessonAuthoringDto> GetAsync(Guid familyId, Guid lessonId, CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        var lesson = await FindAsync(familyId, lessonId, token);
        await CheckAuthorAsync(actor, lesson.AuthorParentId, STNGPermissions.Library.Author);
        return Map(lesson);
    }

    public virtual async Task<LessonAuthoringDto> SaveDraftAsync(Guid familyId, Guid lessonId, SaveLessonDraftDto input,
        CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        var lesson = await FindAsync(familyId, lessonId, token);
        await CheckAuthorAsync(actor, lesson.AuthorParentId, STNGPermissions.Library.Author);
        CheckStamp(lesson, input);
        lesson.SaveDraft(input.Title, input.Content);
        await lessons.UpdateAsync(lesson, autoSave: true, cancellationToken: token);
        return Map(lesson);
    }

    public virtual async Task<LessonAuthoringDto> SaveQuizAsync(Guid familyId, Guid lessonId, SaveQuizDraftDto input, CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        var lesson = await FindAsync(familyId, lessonId, token);
        await CheckAuthorAsync(actor, lesson.AuthorParentId, STNGPermissions.Library.Author);
        CheckStamp(lesson, input);
        var questions = input.Questions.Select(q => new QuizQuestion(q.Id, (QuestionKind)q.Type, q.Prompt, q.Points,
            q.Options.Select(o => new QuizOption(o.Id, o.Text)).ToList(), q.CorrectOptionId, q.ModelAnswer, q.Rubric)).ToList();
        lesson.SaveQuiz(new QuizDefinition(input.PassingPercentage ?? throw new BusinessException("STNG:InvalidQuiz"), questions));
        await lessons.UpdateAsync(lesson, autoSave: true, cancellationToken: token);
        return Map(lesson);
    }

    public virtual async Task<PublishedLessonDto> PublishAsync(Guid familyId, Guid lessonId, PublishLessonDto input,
        CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        var lesson = await FindAsync(familyId, lessonId, token);
        await CheckAuthorAsync(actor, lesson.AuthorParentId, STNGPermissions.Library.Publish);
        if (input.RequestId == Guid.Empty) throw new BusinessException("STNG:LessonRequestRequired");
        var existing = await revisions.FindAsync(r => r.LessonId == lessonId && r.PublishedByParentId == actor.ParentId &&
            r.PublishRequestId == input.RequestId, cancellationToken: token);
        if (existing != null) return Map(existing);
        CheckStamp(lesson, input);
        var revision = lesson.Publish(GuidGenerator.Create(), actor.ParentId, input.RequestId, Clock.Now);
        await revisions.InsertAsync(revision, cancellationToken: token);
        await lessons.UpdateAsync(lesson, cancellationToken: token);
        await units.Current!.SaveChangesAsync(token);
        return Map(revision);
    }

    public virtual async Task<PublishedLessonDto> GetRevisionAsync(Guid familyId, Guid lessonId, Guid revisionId, CancellationToken token)
    {
        await ActorAsync(familyId, token);
        await FindAsync(familyId, lessonId, token);
        var revision = await revisions.FindAsync(r => r.Id == revisionId && r.LessonId == lessonId, cancellationToken: token)
            ?? throw new EntityNotFoundException(typeof(LessonRevision), revisionId);
        return Map(revision);
    }

    private async Task<(Lesson Lesson, Guid Actor)> AuthorizeGenerationAsync(Guid familyId, Guid lessonId, CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        var lesson = await FindAsync(familyId, lessonId, token);
        await CheckAuthorAsync(actor, lesson.AuthorParentId, STNGPermissions.Library.GenerateQuestions);
        return (lesson, actor.ParentId);
    }

    public virtual async Task<QuestionGenerationDto> RequestQuestionsAsync(Guid familyId, Guid lessonId, RequestQuestionsDto input, CancellationToken token)
    {
        using var readOnlyLesson = lessons.DisableTracking();
        var (lesson, actor) = await AuthorizeGenerationAsync(familyId, lessonId, token);
        var existing = await generations.FindAsync(x => x.LessonId == lessonId && x.ParentId == actor && x.RequestId == input.RequestId, cancellationToken: token);
        if (existing != null) return Map(existing);
        CheckStamp(lesson, input);
        var generation = new QuestionGeneration(GuidGenerator.Create(), lesson, actor, input.RequestId,
            (QuestionKind)(input.Type ?? throw new BusinessException("STNG:InvalidQuestionGeneration")), input.Count);
        await generations.InsertAsync(generation, autoSave: true, cancellationToken: token);
        await jobs.EnqueueAsync(new GenerateQuestionsArgs(generation.Id));
        return Map(generation);
    }

    private async Task<QuestionGeneration> FindGenerationAsync(Guid familyId, Guid lessonId, Guid id, CancellationToken token)
        => await generations.FindAsync(x => x.Id == id && x.FamilyId == familyId && x.LessonId == lessonId, cancellationToken: token)
            ?? throw new EntityNotFoundException(typeof(QuestionGeneration), id);

    public virtual async Task<QuestionGenerationDto> ReviewQuestionsAsync(Guid familyId, Guid lessonId, Guid generationId, CancellationToken token)
    {
        await AuthorizeGenerationAsync(familyId, lessonId, token);
        return Map(await FindGenerationAsync(familyId, lessonId, generationId, token));
    }

    public virtual async Task<QuestionGenerationDto> AcceptQuestionsAsync(Guid familyId, Guid lessonId, Guid generationId, AcceptQuestionsDto input, CancellationToken token)
    {
        var (lesson, actor) = await AuthorizeGenerationAsync(familyId, lessonId, token);
        var generation = await FindGenerationAsync(familyId, lessonId, generationId, token);
        generation.Accept(lesson, actor, input.Selected, input.PassingPercentage ?? throw new BusinessException("STNG:InvalidQuiz"), Clock.Now);
        await generations.UpdateAsync(generation, cancellationToken: token);
        await lessons.UpdateAsync(lesson, autoSave: true, cancellationToken: token);
        return Map(generation);
    }

    private static QuestionGenerationDto Map(QuestionGeneration generation) => new(generation.Id, generation.DraftStamp,
        generation.Suggestions?.Select(q => new QuizItemDto { Id = q.Id, Type = (QuizItemType)q.Kind, Prompt = q.Prompt, Points = q.Points,
            Options = q.Options.Select(o => new QuizOptionDto(o.Id, o.Text)).ToList(), CorrectOptionId = q.CorrectOptionId,
            ModelAnswer = q.ModelAnswer, Rubric = q.Rubric.ToDictionary(p => p.Key, p => p.Value) }).ToList(), generation.AcceptedAt);
    public virtual async Task SetSelfStudyAsync(Guid familyId, Guid lessonId, Guid revisionId, Guid childId, bool available, CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        if (actor.Role is not (FamilyMemberRole.Owner or FamilyMemberRole.Admin)) throw new AbpAuthorizationException();
        var lesson = await FindAsync(familyId, lessonId, token);
        if (!await children.AnyAsync(c => c.Id == childId && c.FamilyId == familyId, token) ||
            !await revisions.AnyAsync(r => r.Id == revisionId && r.LessonId == lessonId, token))
            throw new EntityNotFoundException();
        var grant = await grants.FindAsync(g => g.ChildId == childId && g.RevisionId == revisionId, cancellationToken: token);
        if (!available && grant != null) await grants.DeleteAsync(grant, cancellationToken: token);
        if (available && grant == null)
        {
            if (lesson.ArchivedAt.HasValue || lesson.CurrentRevisionId != revisionId) throw new BusinessException("STNG:LessonArchived");
            await grants.InsertAsync(new SelfStudyAccess(GuidGenerator.Create(), childId, revisionId), cancellationToken: token);
        }
    }
    public virtual async Task ArchiveAsync(Guid familyId, Guid lessonId, LessonMutationDto input, CancellationToken token)
    {
        var actor = await ActorAsync(familyId, token);
        if (actor.Role == FamilyMemberRole.Member) throw new AbpAuthorizationException();
        var lesson = await FindAsync(familyId, lessonId, token);
        CheckStamp(lesson, input);
        lesson.Archive(Clock.Now);
        await lessons.UpdateAsync(lesson, autoSave: true, cancellationToken: token);
    }

    private static void CheckStamp(Lesson lesson, LessonMutationDto input)
    {
        if (lesson.ConcurrencyStamp != input.ConcurrencyStamp) throw new AbpDbConcurrencyException();
    }

    private static LessonAuthoringDto Map(Lesson lesson) => new()
    {
        Id = lesson.Id, ClassId = lesson.ClassId, SubjectId = lesson.SubjectId, Title = lesson.Draft.Title, Content = lesson.Draft.Content, CurrentRevisionId = lesson.CurrentRevisionId,
        ConcurrencyStamp = lesson.ConcurrencyStamp, IsArchived = lesson.ArchivedAt.HasValue
    };

    private static PublishedLessonDto Map(LessonRevision revision) => new()
    {
        Id = revision.Id, Number = revision.Number, Title = revision.Title, Content = revision.Content, PublishedAt = revision.PublishedAt
    };
}
