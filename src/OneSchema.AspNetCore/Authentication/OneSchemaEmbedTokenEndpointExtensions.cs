/*
   Copyright 2026 Hawxy (JT)

   Licensed under the Apache License, Version 2.0 (the "License");
   you may not use this file except in compliance with the License.
   You may obtain a copy of the License at

       http://www.apache.org/licenses/LICENSE-2.0

   Unless required by applicable law or agreed to in writing, software
   distributed under the License is distributed on an "AS IS" BASIS,
   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
   See the License for the specific language governing permissions and
   limitations under the License.
 */
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace OneSchema.AspNetCore.Authentication;

/// <summary>
/// Extension methods for mapping an embed token endpoint.
/// </summary>
public static class OneSchemaEmbedTokenEndpointExtensions
{
    /// <summary>
    /// Maps a GET endpoint at <paramref name="pattern"/> that mints an embed token via
    /// <see cref="OneSchemaJwtContext.GenerateEmbedToken"/> and returns it together with the
    /// configured client id as a <see cref="OneSchemaEmbedTokenResponse"/>. The endpoint is not
    /// authenticated by default — chain your own requirements onto the returned builder. It answers
    /// <c>501 Not Implemented</c> while the client id or client secret is not set.
    /// </summary>
    /// <example>
    /// <code>
    /// app.MapOneSchemaEmbedToken("/validation/jwt", httpContext => new OneSchemaEmbedTokenRequest
    /// {
    ///     UserId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)!,
    ///     AdditionalClaims = new Dictionary&lt;string, object&gt;
    ///     {
    ///         ["org-id"] = httpContext.User.FindFirstValue("org-id")!,
    ///     },
    /// }).RequireAuthorization();
    /// </code>
    /// </example>
    public static RouteHandlerBuilder MapOneSchemaEmbedToken(
        this IEndpointRouteBuilder endpoints,
        string pattern,
        Func<HttpContext, OneSchemaEmbedTokenRequest> configureToken)
    {
        return endpoints.MapGet(pattern, (
            HttpContext httpContext,
            OneSchemaJwtContext jwtContext,
            IOptions<OneSchemaJwtOptions> options) =>
        {
            var request = configureToken(httpContext);
            var jwt = jwtContext.GenerateEmbedToken(request.UserId, request.AdditionalClaims);

            return TypedResults.Ok(new OneSchemaEmbedTokenResponse
            {
                Jwt = jwt,
                ClientId = options.Value.ClientId,
            });
        })
        .AddEndpointFilter(new OneSchemaConfiguredFilter(
            static services => services.GetRequiredService<OneSchemaJwtContext>().IsConfigured));
    }
}
