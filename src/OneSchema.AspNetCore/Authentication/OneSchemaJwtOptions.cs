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
namespace OneSchema.AspNetCore.Authentication;

/// <summary>
/// Options for configuring OneSchema JWT validation on webhook endpoints.
/// </summary>
public class OneSchemaJwtOptions : IOneSchemaSettings
{
    /// <summary>
    /// The OneSchema client id. Used to validate the <c>iss</c> (issuer) claim.
    /// </summary>
    public required string ClientId { get; set; }

    /// <summary>
    /// The OneSchema client secret. Used to verify the HMAC-SHA256 signature.
    /// </summary>
    public required string ClientSecret { get; set; }

    /// <summary>
    /// The allowed clock skew when validating token expiration.
    /// Defaults to 5 minutes.
    /// </summary>
    public TimeSpan ClockSkew { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// How long a generated embed token is valid. OneSchema reuses the token for every validation
    /// webhook call of the session, so it must outlast the whole import. Defaults to 6 hours.
    /// </summary>
    public TimeSpan EmbedTokenLifetime { get; set; } = TimeSpan.FromHours(6);

    /// <summary>
    /// Whether <see cref="ClientId"/> and <see cref="ClientSecret"/> are both set (not blank).
    /// </summary>
    public bool IsConfigured => !MissingSettings.Any();

    internal IEnumerable<string> MissingSettings
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ClientId))
                yield return nameof(ClientId);
            if (string.IsNullOrWhiteSpace(ClientSecret))
                yield return nameof(ClientSecret);
        }
    }

    IEnumerable<string> IOneSchemaSettings.MissingSettings => MissingSettings;
}

