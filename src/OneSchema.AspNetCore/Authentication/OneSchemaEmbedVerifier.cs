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
using System.Security.Claims;
using OneSchema.AspNetCore.Client;

namespace OneSchema.AspNetCore.Authentication;

/// <summary>
/// Reads who opened an embed session. The OneSchema API key is organisation-wide, so an embed id
/// sent by a browser proves nothing about who opened it; the session's embed token does, because
/// this host signed it with its client secret for one user (see
/// <see cref="OneSchemaJwtContext.GenerateEmbedToken"/>).
/// </summary>
/// <remarks>
/// Needs both <see cref="OneSchemaApiClientExtensions.AddOneSchemaApiClient"/> and
/// <see cref="OneSchemaAuthenticationExtensions.AddOneSchemaJwtValidation"/>; either registers it.
/// </remarks>
/// <example>
/// <code>
/// var identity = await verifier.VerifyAsync(embedId, "contacts", ct);
/// if (identity?.FindFirst("user_id")?.Value != currentUserId)
///     return Results.NotFound();
/// </code>
/// </example>
public sealed class OneSchemaEmbedVerifier(IOneSchemaApiClient client, OneSchemaJwtContext jwtContext)
{
    /// <summary>
    /// The claims of the embed token <paramref name="embedId"/> was opened with, once that token's
    /// signature, issuer and lifetime are validated. <see langword="null"/> when OneSchema knows no
    /// such session, the session was opened for another template, it was opened without a token,
    /// or its token does not validate (signed by another client secret, or expired).
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="templateKey">The template the session must have been opened for, compared ordinally.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <exception cref="InvalidOperationException">JWT validation is not configured.</exception>
    public async Task<ClaimsIdentity?> VerifyAsync(
        int embedId,
        string templateKey,
        CancellationToken cancellationToken = default)
    {
        var embed = await client.FindEmbedAsync(embedId, cancellationToken);
        if (embed is null
            || !string.Equals(embed.TemplateKey, templateKey, StringComparison.Ordinal)
            || string.IsNullOrEmpty(embed.UserJwt))
            return null;

        var validation = await jwtContext.ValidateTokenAsync(embed.UserJwt);
        return validation.IsValid ? validation.ClaimsIdentity : null;
    }
}
