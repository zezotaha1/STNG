using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STNG.ChildDevices;
using STNG.Controllers;
using STNG.Families;
using Volo.Abp;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace STNG.Authentication;

[ApiController, Authorize(Policy = "ParentBearer")]
[Route("api/families/{familyId:guid}/children/{childId:guid}/devices")]
public class ChildDeviceManagementController(ChildSessionManager sessions) : STNGController
{
    public sealed record RenameInput(string DisplayName);

    [HttpGet]
    public Task<IActionResult> List(Guid familyId, Guid childId, CancellationToken token) =>
        ManagementResult(async () => Ok(await sessions.ListDevicesAsync(familyId, childId, CurrentUser.GetId(), token)));

    [HttpPut("{deviceId:guid}/name"), UnitOfWork(true)]
    public Task<IActionResult> Rename(Guid familyId, Guid childId, Guid deviceId, RenameInput input, CancellationToken token) => ManagementResult(async () =>
    {
        if (!ChildDevice.IsValidLabel(input.DisplayName)) return BadRequest();
        await sessions.RenameAsync(familyId, childId, deviceId, input.DisplayName, CurrentUser.GetId(), token);
        return NoContent();
    });

    private async Task<IActionResult> ManagementResult(Func<Task<IActionResult>> operation)
    {
        try { return await operation(); }
        catch (BusinessException ex) when (ex.Code is FamilyErrorCodes.InsufficientRole or FamilyErrorCodes.NotActive or FamilyErrorCodes.Archived)
        { return StatusCode(403); }
        catch (BusinessException ex) when (ex.Code == FamilyErrorCodes.NotFound)
        { return NotFound(); }
    }

    [HttpPost("{deviceId:guid}/revoke"), UnitOfWork(true)]
    public Task Revoke(Guid familyId, Guid childId, Guid deviceId, CancellationToken token) =>
        sessions.RevokeDeviceAsync(familyId, childId, deviceId, CurrentUser.GetId(), token);
}
