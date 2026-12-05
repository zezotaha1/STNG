using System;
using System.Linq;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Validation;
using OpenIddict.Validation.AspNetCore;
using STNG.ChildDevices;
using STNG.Controllers;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace STNG.Authentication;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ChildDeviceAccessAttribute : Attribute { }

public class ChildAudienceHandler(IHttpContextAccessor accessor)
    : IOpenIddictValidationHandler<OpenIddictValidationEvents.ValidateTokenContext>
{
    public ValueTask HandleAsync(OpenIddictValidationEvents.ValidateTokenContext context)
    {
        if (accessor.HttpContext?.GetEndpoint()?.Metadata.GetMetadata<ChildDeviceAccessAttribute>() != null)
        {
            context.ValidAudiences.Clear();
            context.ValidAudiences.Add(ChildDeviceGrant.Audience);
        }
        return default;
    }
}

[ApiController, DisableAuditing]
public class ChildContextController(ChildSessionManager manager, IRepository<ChildDeviceSession, Guid> sessions) : STNGController
{
    [AllowAnonymous, HttpGet("~/api/child-device-enrollment/sessions/{sessionId:guid}/challenge")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetChallenge(Guid sessionId, CancellationToken token)
    {
        var session = await sessions.FindAsync(sessionId, cancellationToken: token);
        if (session == null || !session.IsActive(Clock.Now)) return NotFound();
        return Ok(new { challenge = session.ProofChallenge });
    }

    [ChildDeviceAccess, Authorize(AuthenticationSchemes = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)]
    [HttpGet("~/api/child/me"), UnitOfWork(true)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Me(CancellationToken token)
    {
        if (!User.HasScope(ChildDeviceGrant.Scope) ||
            !Guid.TryParse(User.GetClaim(ChildDeviceGrant.SessionClaim), out var sessionId) ||
            !Guid.TryParse(User.GetClaim(OpenIddictConstants.Claims.Subject), out var subject) ||
            User.GetAuthorizationId() is not string authorizationId ||
            !AuthenticationHeaderValue.TryParse(Request.Headers.Authorization.ToString(), out var bearer) ||
            bearer.Parameter == null)
            return Unauthorized();
        try
        {
            var current = await manager.AuthenticateProofAsync(sessionId, subject, authorizationId, "GET /api/child/me",
                bearer.Parameter, Request.Headers["STNG-Device-Proof"].ToString(), token);
            return Ok(new { deviceId = current.Session.DeviceId, childId = current.Child.Id, familyId = current.Child.FamilyId, displayName = current.Child.DisplayName });
        }
        catch (BusinessException) { return Unauthorized(); }
        catch (AbpDbConcurrencyException) { return Unauthorized(); }
    }
}
