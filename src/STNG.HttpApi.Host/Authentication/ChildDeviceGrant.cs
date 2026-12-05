using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using STNG.ChildDevices;
using Volo.Abp;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace STNG.Authentication;

public class ChildDeviceGrant(ChildEnrollmentManager enrollment, IOptions<ChildDeviceOptions> options)
    : IOpenIddictServerHandler<HandleDeviceAuthorizationRequestContext>
{
    public const string Scope = "stng.child";
    public const string Audience = "STNG.Child";
    public const string PairingClaim = "stng_pairing";
    public const string SessionClaim = "stng_session";

    public async ValueTask HandleAsync(HandleDeviceAuthorizationRequestContext context)
    {
        if (context.Request.ClientId != ChildDeviceOptions.ClientId ||
            !context.Request.HasScope(Scope))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        try
        {
            var request = await enrollment.StartAsync((string?)context.Request["device_public_key"] ?? "", context.CancellationToken);
            var identity = new ClaimsIdentity();
            identity.SetClaim(PairingClaim, request.Id.ToString("D"));
            var principal = new ClaimsPrincipal(identity);
            principal.SetScopes(context.Request.GetScopes());
            principal.SetDeviceCodeLifetime(options.Value.PairingLifetime);
            principal.SetUserCodeLifetime(options.Value.PairingLifetime);
            context.Parameters["pairing_id"] = request.Id.ToString("D");
            context.Parameters["device_challenge"] = request.Challenge;
            context.SignIn(principal);
        }
        catch (BusinessException)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
        }
    }
}
