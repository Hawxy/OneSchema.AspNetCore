using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OneSchema.AspNetCore.Client;
using OneSchema.AspNetCore.Testing;
using TUnit.Core.Interfaces;

namespace OneSchema.AspNetCore.Tests.Infrastructure;

/// <summary>
/// Boots the sandbox with <see cref="FakeOneSchemaApiClient"/> substituted for the real
/// <see cref="IOneSchemaApiClient"/> so import tests can seed rows per embed id.
/// </summary>
public sealed class ImportAlbaFixture : IAsyncInitializer, IAsyncDisposable
{
    public IAlbaHost Host { get; private set; } = null!;

    public FakeOneSchemaApiClient FakeClient { get; } = new();

    public async Task InitializeAsync()
    {
        Host = await AlbaHost.For<Program>(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IOneSchemaApiClient>();
                services.AddSingleton<IOneSchemaApiClient>(FakeClient);
            });
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
    }
}
