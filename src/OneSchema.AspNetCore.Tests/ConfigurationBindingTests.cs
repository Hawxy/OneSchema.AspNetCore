using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using OneSchema.AspNetCore.Authentication;
using OneSchema.AspNetCore.Client;
using OneSchema.AspNetCore.Tests.Infrastructure;

namespace OneSchema.AspNetCore.Tests;

public class ConfigurationBindingTests
{
    [Test]
    public async Task One_section_binds_both_features()
    {
        await using var services = Services(new()
        {
            ["OneSchema:ClientId"] = "client",
            ["OneSchema:ClientSecret"] = "a-secret-that-is-long-enough-for-hmac-256",
            ["OneSchema:ApiKey"] = "key",
            ["OneSchema:Region"] = "Australia",
            ["OneSchema:EmbedTokenLifetime"] = "12:00:00",
        });

        var jwt = services.GetRequiredService<IOptions<OneSchemaJwtOptions>>().Value;
        var api = services.GetRequiredService<IOptions<OneSchemaApiOptions>>().Value;

        await Assert.That((jwt.ClientId, jwt.EmbedTokenLifetime)).IsEqualTo(("client", TimeSpan.FromHours(12)));
        await Assert.That((api.ApiKey, api.BaseAddress)).IsEqualTo(("key", OneSchemaApiOptions.AustraliaBaseAddress));
        await Assert.That(services.GetRequiredService<OneSchemaConfiguration>().IsConfigured).IsTrue();
        await Assert.That(services.GetRequiredService<IOneSchemaApiClient>()).IsNotNull();
    }

    [Test]
    public async Task An_empty_section_starts_and_names_what_is_missing()
    {
        await using var services = Services([]);

        await Assert.That(services.GetRequiredService<OneSchemaConfiguration>().MissingSettings)
            .IsEquivalentTo(["ClientId", "ClientSecret", "ApiKey"]);
        await Assert.That(services.GetRequiredService<IOneSchemaApiClient>()).IsNotNull();
    }

    [Test]
    public async Task A_token_expires_after_the_configured_lifetime_and_carries_its_own_id()
    {
        var context = new OneSchemaJwtContext(new OptionsWrapper<OneSchemaJwtOptions>(new OneSchemaJwtOptions
        {
            ClientId = "client",
            ClientSecret = "a-secret-that-is-long-enough-for-hmac-256",
            EmbedTokenLifetime = TimeSpan.FromHours(48),
        }));

        var first = new JsonWebToken(context.GenerateEmbedToken("user"));
        var second = new JsonWebToken(context.GenerateEmbedToken("user"));

        await Assert.That(first.ValidTo - first.IssuedAt).IsEqualTo(TimeSpan.FromHours(48));
        await Assert.That(first.Id).IsNotEmpty();
        await Assert.That(first.Id).IsNotEqualTo(second.Id);
    }

    [Test]
    public async Task A_supplied_token_id_is_kept()
    {
        var token = new JsonWebToken(TestConstants.ValidContext.GenerateEmbedToken(
            "user", new Dictionary<string, object> { ["jti"] = "mine" }));

        await Assert.That(token.Id).IsEqualTo("mine");
    }

    private static ServiceProvider Services(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddOneSchema(configuration.GetSection("OneSchema"));
        return services.BuildServiceProvider();
    }
}
