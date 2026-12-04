using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Auditing;
using Volo.Abp.Application.Services;

namespace STNG.Children;

public class CreateChildDto
{
    public Guid RequestId { get; set; }
    [Required, DisableAuditing] public string DisplayName { get; set; } = null!;
    [Required, DisableAuditing] public DateOnly? DateOfBirth { get; set; }
}

public class ChildMutationDto
{
    [Required] public string ConcurrencyStamp { get; set; } = null!;
}

public class UpdateChildBirthDateDto : ChildMutationDto
{
    [Required, DisableAuditing] public DateOnly? DateOfBirth { get; set; }
}

public class ChildListItemDto : EntityDto<Guid>
{
    public string DisplayName { get; set; } = null!;
    public ChildStatus Status { get; set; }
}

public class ChildProfileDto : EntityDto<Guid>
{
    public string DisplayName { get; set; } = null!;
    public DateOnly DateOfBirth { get; set; }
    public ChildStatus Status { get; set; }
    public string ConcurrencyStamp { get; set; } = null!;
}

public interface IChildProfileAppService : IApplicationService
{
    Task<ChildProfileDto> GetAsync(Guid familyId, Guid childId, CancellationToken token);
    Task<ChildProfileDto> CreateAsync(Guid familyId, CreateChildDto input, CancellationToken token);
    Task<PagedResultDto<ChildListItemDto>> GetListAsync(Guid familyId, PagedResultRequestDto input, CancellationToken token);
    Task<ChildProfileDto> UpdateBirthDateAsync(Guid familyId, Guid childId, UpdateChildBirthDateDto input, CancellationToken token);
    Task<ChildProfileDto> SuspendAsync(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token);
    Task<ChildProfileDto> ReactivateAsync(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token);
    Task<ChildProfileDto> ArchiveAsync(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token);
}
