using OneSchema.AspNetCore.Authentication;
using OneSchema.AspNetCore.Client;
using OneSchema.AspNetCore.Testing;
using OneSchema.AspNetCore.Tests.Infrastructure;

namespace OneSchema.AspNetCore.Tests;

public class EmbedVerifierTests
{
    private const int EmbedId = 55;

    [Test]
    public async Task A_session_opened_with_this_hosts_token_yields_its_claims()
    {
        var verifier = Verifier(Embed("contacts", TestConstants.GenerateValidJwt("user-9")));

        var verified = await verifier.VerifyAsync(EmbedId, "contacts");

        await Assert.That(verified?.UserId).IsEqualTo("user-9");

        await Assert.That(verified!.Embed.Id).IsEqualTo(EmbedId);
    }

    public static IEnumerable<Func<(string Case, EmbedDetail? Embed)>> UnverifiedSessions()
    {
        yield return () => ("unknown embed", null);
        yield return () => ("another template", Embed("products", TestConstants.GenerateValidJwt()));
        yield return () => ("no token", Embed("contacts", null));
        yield return () => ("another client secret", Embed("contacts", TestConstants.GenerateJwtWithWrongSecret()));
    }

    [Test]
    [MethodDataSource(nameof(UnverifiedSessions))]
    public async Task A_session_not_provably_opened_by_this_host_for_the_template_yields_null(string @case, EmbedDetail? embed)
    {
        var verifier = Verifier(embed);

        var verified = await verifier.VerifyAsync(EmbedId, "contacts");

        await Assert.That(verified).IsNull().Because(@case);
    }

    private static EmbedDetail Embed(string templateKey, string? userJwt)
        => new() { Id = EmbedId, TemplateKey = templateKey, Status = "imported", UserJwt = userJwt };

    private static OneSchemaEmbedVerifier Verifier(EmbedDetail? embed)
    {
        var client = new FakeOneSchemaApiClient();
        if (embed is not null)
            client.SetEmbed(embed);
        return new OneSchemaEmbedVerifier(client, TestConstants.ValidContext);
    }
}
