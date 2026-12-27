using System.ComponentModel;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Hyperbee.Pipeline.Auth;

/// <summary>
/// The cancellation value of a pipeline that failed a claims check: 401 when the user is not authenticated, otherwise 403.
/// </summary>
/// <remarks>
/// A canceled pipeline converts its cancellation value to its output type. The type converter prevents this, because a
/// <see cref="string"/> pipeline would otherwise return the name of this type as its result.
/// </remarks>
[TypeConverter( typeof( NoConverter ) )]
internal sealed class AccessDeniedResult( ClaimsPrincipal claimsPrincipal ) : IResult, IStatusCodeHttpResult
{
    public int? StatusCode { get; } = claimsPrincipal?.Identities.Any( identity => identity.IsAuthenticated ) == true
        ? StatusCodes.Status403Forbidden
        : StatusCodes.Status401Unauthorized;

    public Task ExecuteAsync( HttpContext httpContext ) => Results.Problem( statusCode: StatusCode ).ExecuteAsync( httpContext );

    private sealed class NoConverter : TypeConverter
    {
        public override bool CanConvertTo( ITypeDescriptorContext context, Type destinationType ) => false;
    }
}
