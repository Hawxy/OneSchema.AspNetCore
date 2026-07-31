using Microsoft.Extensions.DependencyInjection;
using OneSchema.AspNetCore.Authentication;
using OneSchema.AspNetCore.Tests.Infrastructure;

namespace OneSchema.AspNetCore.Tests;

[ClassDataSource<AlbaFixture>(Shared = SharedType.PerTestSession)]
public class EmbedTokenEndpointTests(AlbaFixture albaBootstrap) : AlbaTestBase(albaBootstrap)
{
    [Test]
    public async Task Returns_jwt_and_client_id()
    {
        var result = await Host.Scenario(s =>
        {
            s.Get.Url("/validation/jwt");
            s.StatusCodeShouldBe(200);
        });

        var response = await result.ReadAsJsonAsync<OneSchemaEmbedTokenResponse>();

        await Assert.That(response!.ClientId).IsEqualTo("test-client-id");
        await Assert.That(response.Jwt).IsNotEmpty();
    }

    [Test]
    public async Task Minted_jwt_validates_and_carries_the_configured_claims()
    {
        var result = await Host.Scenario(s =>
        {
            s.Get.Url("/validation/jwt");
            s.StatusCodeShouldBe(200);
        });

        var response = await result.ReadAsJsonAsync<OneSchemaEmbedTokenResponse>();

        var jwtContext = Host.Services.GetRequiredService<OneSchemaJwtContext>();
        var validation = await jwtContext.ValidateTokenAsync(response!.Jwt);

        await Assert.That(validation.IsValid).IsTrue();
        await Assert.That(validation.ClaimsIdentity.FindFirst("user_id")?.Value).IsEqualTo("sandbox-user");
        await Assert.That(validation.ClaimsIdentity.FindFirst("org-id")?.Value).IsEqualTo("sandbox-org");
    }
}
