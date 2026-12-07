using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace STNG.Lessons;

public class CreateLessonDto
{
    public Guid? ClassId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid RequestId { get; set; }
    [Required] public string Title { get; set; } = null!;
}

public class LessonMutationDto
{
    [Required] public string ConcurrencyStamp { get; set; } = null!;
}

public class SaveLessonDraftDto : LessonMutationDto
{
    [Required] public string Title { get; set; } = null!;
    public string Content { get; set; } = "";
}

public class ClassifyLessonDto : LessonMutationDto
{
    public Guid? ClassId { get; set; }
    public Guid? SubjectId { get; set; }
}

public class PublishLessonDto : LessonMutationDto
{
    public Guid RequestId { get; set; }
}

public class LessonAuthoringDto : EntityDto<Guid>
{
    public string Title { get; set; } = null!;
    public string Content { get; set; } = null!;
    public Guid? ClassId { get; set; }
    public Guid? SubjectId { get; set; }
    public Guid? CurrentRevisionId { get; set; }
    public string ConcurrencyStamp { get; set; } = null!;
    public bool IsArchived { get; set; }
}

public class PublishedLessonDto : EntityDto<Guid>
{
    public int Number { get; set; }
    public string Title { get; set; } = null!;
    public string Content { get; set; } = null!;
    public DateTime PublishedAt { get; set; }
}

public interface ILessonAuthoringAppService : IApplicationService
{
    Task<LessonAuthoringDto> ClassifyAsync(Guid familyId, Guid lessonId, ClassifyLessonDto input, CancellationToken token);
    Task<QuestionGenerationDto> RequestQuestionsAsync(Guid familyId, Guid lessonId, RequestQuestionsDto input, CancellationToken token);
    Task<QuestionGenerationDto> ReviewQuestionsAsync(Guid familyId, Guid lessonId, Guid generationId, CancellationToken token);
    Task<QuestionGenerationDto> AcceptQuestionsAsync(Guid familyId, Guid lessonId, Guid generationId, AcceptQuestionsDto input, CancellationToken token);
    Task SetSelfStudyAsync(Guid familyId, Guid lessonId, Guid revisionId, Guid childId, bool available, CancellationToken token);
    Task<LessonAuthoringDto> CreateAsync(Guid familyId, CreateLessonDto input, CancellationToken token);
    Task<LessonAuthoringDto> GetAsync(Guid familyId, Guid lessonId, CancellationToken token);
    Task<LessonAuthoringDto> SaveDraftAsync(Guid familyId, Guid lessonId, SaveLessonDraftDto input, CancellationToken token);
    Task<LessonAuthoringDto> SaveQuizAsync(Guid familyId, Guid lessonId, SaveQuizDraftDto input, CancellationToken token);
    Task<PublishedLessonDto> PublishAsync(Guid familyId, Guid lessonId, PublishLessonDto input, CancellationToken token);
    Task<PublishedLessonDto> GetRevisionAsync(Guid familyId, Guid lessonId, Guid revisionId, CancellationToken token);
    Task ArchiveAsync(Guid familyId, Guid lessonId, LessonMutationDto input, CancellationToken token);
}
