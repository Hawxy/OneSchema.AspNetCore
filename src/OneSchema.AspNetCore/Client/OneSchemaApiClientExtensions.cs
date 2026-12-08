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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OneSchema.AspNetCore.Authentication;

namespace OneSchema.AspNetCore.Client;

/// <summary>
/// Extension methods for registering the OneSchema API client.
/// </summary>
public static class OneSchemaApiClientExtensions
{
    /// <summary>
    /// Registers <see cref="IOneSchemaApiClient"/> as a typed <see cref="HttpClient"/> configured
    /// with the API key and base address from <see cref="OneSchemaApiOptions"/>.
    /// Returns the <see cref="IHttpClientBuilder"/> so additional handlers (such as resilience) can be chained.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddOneSchemaApiClient(opts =>
    /// {
    ///     opts.ApiKey = builder.Configuration["OneSchema:ApiKey"]!;
    ///     opts.BaseAddress = OneSchemaApiOptions.EuropeBaseAddress;
    /// });
    /// </code>
    /// </example>
    public static IHttpClientBuilder AddOneSchemaApiClient(
        this IServiceCollection services,
        Action<OneSchemaApiOptions> configure)
    {
        services.Configure(configure);
        services.TryAddTransient<OneSchemaEmbedVerifier>();
        OneSchemaConfiguration.Register<OneSchemaApiOptions>(services);
        return services.AddHttpClient<IOneSchemaApiClient, OneSchemaApiClient>(static (sp, client) =>
        {
            var options = sp.GetRequiredService<IOptions<OneSchemaApiOptions>>().Value;
            client.BaseAddress = options.BaseAddress;
            if (options.IsConfigured)
                client.DefaultRequestHeaders.Add("X-API-KEY", options.ApiKey);
        });
    }
}
