using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STNG.Children;
using Volo.Abp.Application.Dtos;

namespace STNG.Controllers;

[ApiController, Authorize(Policy = "ParentBearer")]
[Route("api/families/{familyId:guid}/children")]
public class ChildProfileController(IChildProfileAppService children) : STNGController
{
    [HttpGet("{childId:guid}")]
    public Task<ChildProfileDto> Get(Guid familyId, Guid childId, CancellationToken token) =>
        children.GetAsync(familyId, childId, token);

    [HttpGet]
    public Task<PagedResultDto<ChildListItemDto>> List(Guid familyId, [FromQuery] PagedResultRequestDto input, CancellationToken token) =>
        children.GetListAsync(familyId, input, token);

    [HttpPost]
    public Task<ChildProfileDto> Create(Guid familyId, CreateChildDto input, CancellationToken token) =>
        children.CreateAsync(familyId, input, token);

    [HttpPut("{childId:guid}/date-of-birth")]
    public Task<ChildProfileDto> UpdateBirthDate(Guid familyId, Guid childId, UpdateChildBirthDateDto input, CancellationToken token) =>
        children.UpdateBirthDateAsync(familyId, childId, input, token);

    [HttpPost("{childId:guid}/suspend")]
    public Task<ChildProfileDto> Suspend(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token) =>
        children.SuspendAsync(familyId, childId, input, token);

    [HttpPost("{childId:guid}/reactivate")]
    public Task<ChildProfileDto> Reactivate(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token) =>
        children.ReactivateAsync(familyId, childId, input, token);

    [HttpPost("{childId:guid}/archive")]
    public Task<ChildProfileDto> Archive(Guid familyId, Guid childId, ChildMutationDto input, CancellationToken token) =>
        children.ArchiveAsync(familyId, childId, input, token);
}
