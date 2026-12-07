using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using STNG.ChildDevices;
using STNG.Children;
using STNG.Families;
using Volo.Abp;
using Volo.Abp.Data;
using STNG.Controllers;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace STNG.Authentication;

[ApiController, DisableAuditing, Authorize(Policy = "ParentBearer")]
public class ChildVerificationController(ChildEnrollmentManager enrollment, IRepository<ChildProfile, Guid> children) : STNGController
{
    [HttpPost("~/connect/child/verify"), UnitOfWork(true)]
    public async Task<IActionResult> Approve([FromForm] Guid familyId, [FromForm] Guid childId,
        [FromForm] Guid pairingId, [FromForm] bool approved, CancellationToken token)
    {
        var userCode = (await HttpContext.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)).Principal;
        if (!approved || userCode == null || !userCode.HasPresenter(ChildDeviceOptions.ClientId) ||
            !Guid.TryParse(userCode.GetClaim(ChildDeviceGrant.PairingClaim), out var sourceId) || sourceId != pairingId)
            return BadRequest();
        try
        {
            await enrollment.ApproveAsync(pairingId, familyId, childId, CurrentUser.GetId(), token);
        }
        catch (BusinessException e) when (e.Code == FamilyErrorCodes.NotFound) { return NotFound(); }
        catch (BusinessException e) when (e.Code == FamilyErrorCodes.InsufficientRole) { return StatusCode(403); }
        catch (BusinessException) { return BadRequest(); }
        catch (AbpDbConcurrencyException) { return Conflict(); }
        var child = await children.GetAsync(childId, cancellationToken: token);
        var identity = new ClaimsIdentity("ChildDevice");
        identity.SetClaim(OpenIddictConstants.Claims.Subject, child.IdentityUserId.ToString("D"));
        identity.SetClaim(ChildDeviceGrant.PairingClaim, pairingId.ToString("D"));
        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(userCode.GetScopes());
        principal.SetResources(ChildDeviceGrant.Audience);
        return SignIn(principal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }
}
