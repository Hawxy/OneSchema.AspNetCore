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
using OneSchema.AspNetCore.Import.Handlers;

namespace OneSchema.AspNetCore.Import;

/// <summary>
/// Extension methods for registering import handlers.
/// </summary>
public static class OneSchemaImportExtensions
{
    /// <summary>
    /// Registers a <typeparamref name="THandler"/> as a scoped service and makes it available to
    /// <see cref="IOneSchemaImporter"/> for template-key dispatch. Unlike validation hook handlers
    /// (which each map to their own endpoint), import handlers are additionally registered against
    /// <see cref="IOneSchemaImportHandler"/> because the importer selects them by template key at runtime.
    /// <para>
    /// Requires the API client to be registered via
    /// <see cref="Client.OneSchemaApiClientExtensions.AddOneSchemaApiClient"/>.
    /// </para>
    /// </summary>
    public static IServiceCollection AddOneSchemaImportHandler<THandler>(this IServiceCollection services)
        where THandler : class, IOneSchemaImportHandler
    {
        services.TryAddScoped<IOneSchemaImporter, OneSchemaImporter>();
        services.AddScoped<THandler>();
        services.AddScoped<IOneSchemaImportHandler>(static sp => sp.GetRequiredService<THandler>());
        return services;
    }
}
