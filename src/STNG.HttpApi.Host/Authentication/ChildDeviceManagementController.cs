using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STNG.ChildDevices;
using STNG.Controllers;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace STNG.Authentication;

[ApiController, Authorize(Policy = "ParentBearer")]
[Route("api/families/{familyId:guid}/children/{childId:guid}/devices")]
public class ChildDeviceManagementController(ChildSessionManager sessions) : STNGController
{
    [HttpPost("{deviceId:guid}/revoke"), UnitOfWork(true)]
    public Task Revoke(Guid familyId, Guid childId, Guid deviceId, CancellationToken token) =>
        sessions.RevokeDeviceAsync(familyId, childId, deviceId, CurrentUser.GetId(), token);
}
