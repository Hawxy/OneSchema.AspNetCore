using System.Net;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OneSchema.AspNetCore.Authentication;
using OneSchema.AspNetCore.Tests.Infrastructure;

namespace OneSchema.AspNetCore.Tests;

/// <summary>
/// The sandbox host with some OneSchema settings blank: it starts, and only the endpoints that need
/// the missing settings answer 501.
/// </summary>
public class UnconfiguredHostTests
{
    [Test]
    public async Task Without_jwt_settings_the_token_endpoint_and_a_jwt_protected_hook_answer_501()
    {
        await using var host = await HostWith("OneSchema:ClientSecret");

        await host.Scenario(s =>
        {
            s.Get.Url("/validation/jwt");
            s.StatusCodeShouldBe(HttpStatusCode.NotImplemented);
        });
        await host.Scenario(s =>
        {
            s.Post.RawJson(new ValidationHookRequestBuilder().WithJwt("a.b.c").AddRow(1, new()).BuildJson())
                .ToUrl("/webhooks/validate-contacts");
            s.StatusCodeShouldBe(HttpStatusCode.NotImplemented);
        });
    }

    [Test]
    public async Task Without_an_api_key_only_the_endpoints_requiring_configuration_answer_501()
    {
        await using var host = await HostWith("OneSchema:ApiKey");

        await host.Scenario(s =>
        {
            s.Post.Url("/imports/1?templateKey=contacts");
            s.StatusCodeShouldBe(HttpStatusCode.NotImplemented);
        });
        await host.Scenario(s =>
        {
            s.Get.Url("/validation/jwt");
            s.StatusCodeShouldBe(HttpStatusCode.OK);
        });
        await Assert.That(host.Services.GetRequiredService<OneSchemaConfiguration>().MissingSettings)
            .IsEquivalentTo(["ApiKey"]);
    }

    [Test]
    public async Task A_configured_host_reports_no_missing_settings()
    {
        await using var host = await AlbaHost.For<Program>();

        await Assert.That(host.Services.GetRequiredService<OneSchemaConfiguration>().IsConfigured).IsTrue();
    }

    [Test]
    public async Task An_unconfigured_jwt_context_constructs_and_refuses_to_sign()
    {
        var context = new OneSchemaJwtContext(new OptionsWrapper<OneSchemaJwtOptions>(
            new OneSchemaJwtOptions { ClientId = "id", ClientSecret = "" }));

        await Assert.That(context.IsConfigured).IsFalse();
        await Assert.That(() => context.GenerateEmbedToken("user")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Generating_a_token_leaves_the_callers_claims_unchanged()
    {
        var claims = new Dictionary<string, object> { ["org-id"] = "org" };

        TestConstants.ValidContext.GenerateEmbedToken("user", claims);
        TestConstants.ValidContext.GenerateEmbedToken("user", claims);

        await Assert.That(claims.Keys).IsEquivalentTo(["org-id"]);
    }

    // The sandbox falls back to working values only for a missing key, so a blank one stays blank.
    private static Task<IAlbaHost> HostWith(string blankSetting)
        => AlbaHost.For<Program>(builder => builder.UseSetting(blankSetting, " "));
}
