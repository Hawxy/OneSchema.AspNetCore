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
/// Describes the embed token to mint for the current request. Produced by the delegate passed to
/// <see cref="OneSchemaEmbedTokenEndpointExtensions.MapOneSchemaEmbedToken"/>.
/// </summary>
public sealed class OneSchemaEmbedTokenRequest
{
    /// <summary>
    /// The user id embedded in the token's <c>user_id</c> claim.
    /// </summary>
    public required string UserId { get; init; }

    /// <summary>
    /// Additional claims to embed in the token (e.g. a tenant identifier). These round-trip back
    /// to validation hooks via the <c>embed_user_jwt</c>.
    /// </summary>
    public IDictionary<string, object>? AdditionalClaims { get; init; }
}
