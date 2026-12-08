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
/// var verified = await verifier.VerifyAsync(embedId, "contacts", ct);
/// if (verified?.UserId != currentUserId)
///     return Results.NotFound();
///
/// var rowCount = verified.Embed.ImportedRowCount;
/// </code>
/// </example>
public sealed class OneSchemaEmbedVerifier(IOneSchemaApiClient client, OneSchemaJwtContext jwtContext)
{
    /// <summary>
    /// The session <paramref name="embedId"/> and the claims of the embed token it was opened with,
    /// once that token's signature, issuer and lifetime are validated. <see langword="null"/> when
    /// OneSchema knows no such session, the session was opened for another template, it was opened
    /// without a token, or its token does not validate (signed by another client secret, or expired).
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="templateKey">The template the session must have been opened for, compared ordinally.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <exception cref="InvalidOperationException">JWT validation is not configured.</exception>
    public async Task<OneSchemaVerifiedEmbed?> VerifyAsync(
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
        return validation.IsValid ? new OneSchemaVerifiedEmbed(embed, validation.ClaimsIdentity) : null;
    }
}

/// <summary>
/// An embed session whose token this host signed.
/// </summary>
/// <param name="Embed">
/// The session as OneSchema records it, including its <see cref="EmbedDetail.Status"/> and, once
/// imported, its <see cref="EmbedDetail.ImportedRowCount"/>.
/// </param>
/// <param name="Identity">The validated claims of the embed token the session was opened with.</param>
public sealed record OneSchemaVerifiedEmbed(EmbedDetail Embed, ClaimsIdentity Identity)
{
    /// <summary>The <c>user_id</c> the embed token was generated for.</summary>
    public string? UserId => Identity.FindOneSchemaClaim(OneSchemaClaimTypes.UserId);

    /// <summary>The value of a claim signed into the embed token, or <see langword="null"/>.</summary>
    public string? FindClaim(string type) => Identity.FindOneSchemaClaim(type);
}

/// <summary>
/// The claims OneSchema defines on an embed token.
/// </summary>
public static class OneSchemaClaimTypes
{
    /// <summary>The user the token was generated for (<c>user_id</c>).</summary>
    public const string UserId = "user_id";

    internal static string? FindOneSchemaClaim(this ClaimsIdentity? identity, string type)
        => identity?.FindFirst(type)?.Value;
}
