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
using OneSchema.AspNetCore.Authentication;

namespace OneSchema.AspNetCore.Api;

/// <summary>
/// Reads the claims of a webhook request's validated embed token.
/// </summary>
public static class OneSchemaWebhookRequestExtensions
{
    extension(IOneSchemaWebhookRequest request)
    {
        /// <summary>
        /// The <c>user_id</c> the validated embed token was generated for, or <see langword="null"/>
        /// when <see cref="IOneSchemaWebhookRequest.Identity"/> is.
        /// </summary>
        public string? UserId => request.Identity.FindOneSchemaClaim(OneSchemaClaimTypes.UserId);

        /// <summary>
        /// The value of a claim signed into the validated embed token, or <see langword="null"/> when
        /// the token carries no such claim or <see cref="IOneSchemaWebhookRequest.Identity"/> is null.
        /// </summary>
        public string? FindClaim(string type) => request.Identity.FindOneSchemaClaim(type);
    }

    internal static string? FindOneSchemaClaim(this ClaimsIdentity? identity, string type)
        => identity?.FindFirst(type)?.Value;
}
