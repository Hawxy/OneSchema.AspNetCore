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
using System.Text.Json.Serialization;

namespace OneSchema.AspNetCore.Authentication;

/// <summary>
/// The response body of the endpoint mapped by
/// <see cref="OneSchemaEmbedTokenEndpointExtensions.MapOneSchemaEmbedToken"/> — everything a
/// frontend needs to launch the OneSchema importer.
/// </summary>
public sealed class OneSchemaEmbedTokenResponse
{
    /// <summary>
    /// The signed embed token to pass to the importer as <c>userJwt</c>.
    /// </summary>
    [JsonPropertyName("jwt")]
    public required string Jwt { get; set; }

    /// <summary>
    /// The OneSchema client id the importer boots with. Exposing it here keeps the value
    /// configured on the backend only.
    /// </summary>
    [JsonPropertyName("clientId")]
    public required string ClientId { get; set; }
}
