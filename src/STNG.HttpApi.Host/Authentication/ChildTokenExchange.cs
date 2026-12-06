using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using STNG.ChildDevices;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Uow;

namespace STNG.Authentication;

public class ChildTokenExchange(ChildEnrollmentManager enrollment, ChildSessionManager sessions,
    IOpenIddictAuthorizationManager authorizations, IOpenIddictApplicationManager applications,
    IOpenIddictTokenManager tokens, IOptions<ChildDeviceOptions> options) : ITransientDependency
{
    [UnitOfWork(true)]
    public virtual async Task<ClaimsPrincipal> ExchangeAsync(ClaimsPrincipal approved, OpenIddictRequest request, CancellationToken token)
    {
        var encoded = (string?)request["device_proof"];
        var proof = new byte[64];
        if (!Guid.TryParse(approved.GetClaim(ChildDeviceGrant.PairingClaim), out var pairingId) ||
            encoded?.Length != 88 || !Convert.TryFromBase64String(encoded, proof, out var count) || count != 64)
            throw new BusinessException("STNG:ChildPairingDenied");
        var (child, device) = await enrollment.ExchangeAsync(pairingId, proof, token, (string?)request["device_platform"]);
        var subject = child.IdentityUserId.ToString("D");
        if (!string.Equals(approved.GetClaim(OpenIddictConstants.Claims.Subject), subject, StringComparison.OrdinalIgnoreCase))
            throw new BusinessException("STNG:ChildPairingDenied");
        var app = await applications.FindByClientIdAsync(ChildDeviceOptions.ClientId, token)
            ?? throw new BusinessException("STNG:ChildPairingDenied");
        var authorization = await authorizations.CreateAsync(new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = await applications.GetIdAsync(app, token),
            Subject = subject, Status = OpenIddictConstants.Statuses.Valid, Type = OpenIddictConstants.AuthorizationTypes.Permanent,
            Scopes = { ChildDeviceGrant.Scope }
        }, token);
        var authorizationId = (await authorizations.GetIdAsync(authorization, token))!;
        var session = await sessions.StartAsync(device, authorizationId, token);
        var identity = new ClaimsIdentity("ChildDevice");
        identity.SetClaim(OpenIddictConstants.Claims.Subject, subject);
        identity.SetClaim(ChildDeviceGrant.SessionClaim, session.Id.ToString("D"));
        identity.SetDestinations(_ => [OpenIddictConstants.Destinations.AccessToken]);
        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(approved.GetScopes());
        principal.SetResources(ChildDeviceGrant.Audience);
        principal.SetAuthorizationId(authorizationId);
        principal.SetAccessTokenLifetime(options.Value.AccessTokenLifetime);
        principal.SetRefreshTokenLifetime(options.Value.MaximumSessionLifetime);
        return principal;
    }

    [UnitOfWork(true)]
    public virtual async Task<ClaimsPrincipal?> RefreshAsync(ClaimsPrincipal principal, OpenIddictRequest request, CancellationToken token)
    {
        if (!Guid.TryParse(principal.GetClaim(ChildDeviceGrant.SessionClaim), out var sessionId) ||
            !Guid.TryParse(principal.GetClaim(OpenIddictConstants.Claims.Subject), out var subject) ||
            principal.GetAuthorizationId() is not string authorizationId || request.RefreshToken == null)
            throw new BusinessException("STNG:ChildPairingDenied");
        var current = await sessions.AuthenticateProofAsync(sessionId, subject, authorizationId, "refresh", request.RefreshToken,
            (string?)request["device_proof"], token);
        var tokenId = principal.GetTokenId();
        var entry = tokenId == null ? null : await tokens.FindByIdAsync(tokenId, token);
        if (entry == null || !await tokens.HasStatusAsync(entry, OpenIddictConstants.Statuses.Valid, token))
        {
            await sessions.RevokeSessionAsync(current.Session, token);
            return null;
        }
        return principal;
    }
}
