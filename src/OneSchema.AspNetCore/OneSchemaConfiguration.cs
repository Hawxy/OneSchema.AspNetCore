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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OneSchema.AspNetCore.Authentication;
using OneSchema.AspNetCore.Client;

namespace OneSchema.AspNetCore;

/// <summary>
/// Whether every OneSchema feature this host registered has its settings: the client id and
/// secret for <see cref="OneSchemaAuthenticationExtensions.AddOneSchemaJwtValidation"/>, and the
/// API key for <see cref="OneSchemaApiClientExtensions.AddOneSchemaApiClient"/>. Registered by
/// either call.
/// </summary>
/// <remarks>
/// A host can run with OneSchema unconfigured: nothing is checked at startup, and endpoints marked
/// with <see cref="OneSchemaConfigurationExtensions.RequireOneSchemaConfigured{TBuilder}"/> answer
/// <c>501 Not Implemented</c> until the settings are present.
/// </remarks>
public sealed class OneSchemaConfiguration
{
    private readonly IReadOnlyList<IOneSchemaSettingsCheck> _checks;

    internal OneSchemaConfiguration(IEnumerable<IOneSchemaSettingsCheck> checks)
    {
        _checks = [.. checks];
    }

    /// <summary>Whether no registered feature is missing a setting.</summary>
    public bool IsConfigured => MissingSettings.Count == 0;

    /// <summary>
    /// The settings that are not set, by option name (<c>ClientId</c>, <c>ClientSecret</c>,
    /// <c>ApiKey</c>). Empty when <see cref="IsConfigured"/>.
    /// </summary>
    public IReadOnlyList<string> MissingSettings => [.. _checks.SelectMany(static x => x.MissingSettings)];

    internal static void Register<TCheck>(IServiceCollection services)
        where TCheck : class, IOneSchemaSettingsCheck
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IOneSchemaSettingsCheck, TCheck>());
        services.TryAddSingleton(static sp => new OneSchemaConfiguration(sp.GetServices<IOneSchemaSettingsCheck>()));
    }
}

/// <summary>
/// Extension methods for refusing requests while OneSchema is not configured.
/// </summary>
public static class OneSchemaConfigurationExtensions
{
    /// <summary>
    /// Registers JWT validation and the API client from one configuration section, binding
    /// <see cref="OneSchemaJwtOptions"/> and <see cref="OneSchemaApiOptions"/> from its keys:
    /// <c>ClientId</c>, <c>ClientSecret</c>, <c>ApiKey</c>, and optionally <c>Region</c> (or
    /// <c>BaseAddress</c>), <c>EmbedTokenLifetime</c> and <c>ClockSkew</c>. A section with blank or
    /// missing keys is legal; see <see cref="OneSchemaConfiguration"/>.
    /// Returns the API client's <see cref="IHttpClientBuilder"/> so handlers can be chained.
    /// </summary>
    /// <example>
    /// <code>
    /// builder.Services.AddOneSchema(builder.Configuration.GetSection("OneSchema"));
    /// </code>
    /// </example>
    public static IHttpClientBuilder AddOneSchema(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOneSchemaJwtValidation(options => configuration.Bind(options));
        return services.AddOneSchemaApiClient(options => configuration.Bind(options));
    }

    /// <summary>
    /// Answers <c>501 Not Implemented</c> on this endpoint, or every endpoint of this group, while
    /// <see cref="OneSchemaConfiguration.IsConfigured"/> is false. It runs as an endpoint filter, so
    /// authentication and authorization still answer first, and so does a request body that fails
    /// to bind.
    /// </summary>
    /// <example>
    /// <code>
    /// var import = app.MapGroup("/import")
    ///     .RequireAuthorization()
    ///     .RequireOneSchemaConfigured();
    /// </code>
    /// </example>
    public static TBuilder RequireOneSchemaConfigured<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
        => builder.AddEndpointFilter(new OneSchemaConfiguredFilter(
            static services => services.GetRequiredService<OneSchemaConfiguration>().IsConfigured));
}

/// <summary>One registered feature's settings.</summary>
internal interface IOneSchemaSettingsCheck
{
    IEnumerable<string> MissingSettings { get; }
}

internal sealed class JwtSettingsCheck(IOptions<OneSchemaJwtOptions> options) : IOneSchemaSettingsCheck
{
    public IEnumerable<string> MissingSettings
    {
        get
        {
            if (string.IsNullOrWhiteSpace(options.Value.ClientId))
                yield return nameof(OneSchemaJwtOptions.ClientId);
            if (string.IsNullOrWhiteSpace(options.Value.ClientSecret))
                yield return nameof(OneSchemaJwtOptions.ClientSecret);
        }
    }
}

internal sealed class ApiSettingsCheck(IOptions<OneSchemaApiOptions> options) : IOneSchemaSettingsCheck
{
    public IEnumerable<string> MissingSettings
    {
        get
        {
            if (!options.Value.IsConfigured)
                yield return nameof(OneSchemaApiOptions.ApiKey);
        }
    }
}

/// <summary>Answers 501 while <paramref name="isConfigured"/> is false.</summary>
internal sealed class OneSchemaConfiguredFilter(Func<IServiceProvider, bool> isConfigured) : IEndpointFilter
{
    public const string NotConfiguredDetail = "OneSchema is not configured for this environment.";

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        => isConfigured(context.HttpContext.RequestServices) ? next(context) : ValueTask.FromResult<object?>(NotConfigured());

    public static IResult NotConfigured()
        => Results.Problem(detail: NotConfiguredDetail, statusCode: StatusCodes.Status501NotImplemented);
}
