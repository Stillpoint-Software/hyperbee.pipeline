using System.Security.Claims;
using Hyperbee.Pipeline.Context;
using Microsoft.Extensions.DependencyInjection;

namespace Hyperbee.Pipeline.Auth;

public static class PipelineAuthExtensions
{
    private const string ClaimsPrincipalKey = nameof( ClaimsPrincipalKey );

    public static IPipelineBuilder<TStart, TNext> PipeIfClaim<TStart, TOutput, TNext>(
        this IPipelineBuilder<TStart, TOutput> builder,
        Claim claim,
        Func<IPipelineStartBuilder<TOutput, TOutput>, IPipelineBuilder<TOutput, TNext>> childBuilder )
    {
        return (IPipelineBuilder<TStart, TNext>) builder
            .PipeIf( ( context, arg ) =>
                {
                    var claimsPrincipal = context.GetClaimsPrincipal();

                    return claimsPrincipal.HasClaim( x => x.Type == claim.Type && x.Value == claim.Value );
                }
                , childBuilder );

    }

    /// <summary>
    /// Loads the claims principal and adds a step that cancels the pipeline when <paramref name="validateClaims"/> returns <c>false</c>.
    /// </summary>
    /// <remarks>
    /// Can be used in <see cref="PipelineProfile.OnStart{TStart}"/>. The check is a step, so it runs once, before any step
    /// added after it. Only hooks added before this call surround the check. Wraps surround the whole pipeline,
    /// so they begin before the check runs.
    /// </remarks>
    /// <typeparam name="TStart">The input type of the pipeline.</typeparam>
    /// <typeparam name="TOutput">The type of the value passed to the check and on to the next step.</typeparam>
    /// <param name="builder">The pipeline start builder.</param>
    /// <param name="validateClaims">Returns <c>true</c> to continue, or <c>false</c> to cancel the pipeline.</param>
    /// <returns>The pipeline start builder to continue with.</returns>
    public static IPipelineStartBuilder<TStart, TOutput> WithAuth<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder,
        Func<IPipelineContext, TOutput, ClaimsPrincipal, bool> validateClaims )
    {
        // the cast allows more hooks to be added; they apply to the steps that follow the check
        return (IPipelineStartBuilder<TStart, TOutput>) builder
            .WithAuth()
            .Call( ( context, argument ) =>
            {
                var claimsPrincipal = context.GetClaimsPrincipal();

                if ( !validateClaims( context, argument, claimsPrincipal ) )
                    context.CancelAfter();

            } );
    }

    /// <summary>
    /// Adds a hook that loads the claims principal before each step. It does not check any claims.
    /// </summary>
    /// <remarks>
    /// Can be used in <see cref="PipelineProfile.OnStart{TStart}"/>.
    /// </remarks>
    /// <typeparam name="TStart">The input type of the pipeline.</typeparam>
    /// <typeparam name="TOutput">The output type of the pipeline.</typeparam>
    /// <param name="builder">The pipeline start builder.</param>
    /// <returns>The pipeline start builder to continue with.</returns>
    public static IPipelineStartBuilder<TStart, TOutput> WithAuth<TStart, TOutput>(
        this IPipelineStartBuilder<TStart, TOutput> builder )
    {
        return builder.HookAsync( async ( context, argument, next ) =>
        {
            context.GetClaimsPrincipal();

            return await next( context, argument );

        } );
    }

    public static ClaimsPrincipal GetClaimsPrincipal( this IPipelineContext context )
    {
        if ( context.Items.TryGetValue<ClaimsPrincipal>( ClaimsPrincipalKey, out var claimsPrincipal ) )
            return claimsPrincipal;

        var claimsPrincipalAccessor = context.ServiceProvider.GetService<IClaimsPrincipalAccessor>();
        claimsPrincipal = claimsPrincipalAccessor.ClaimsPrincipal;

        context.Items.SetValue( ClaimsPrincipalKey, claimsPrincipal );
        return claimsPrincipal;
    }


}
