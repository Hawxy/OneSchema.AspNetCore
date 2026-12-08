using OneSchema.AspNetCore.Client;
using OneSchema.AspNetCore.Testing;

namespace OneSchema.AspNetCore.Tests;

public class FakeOneSchemaApiClientTests
{
    // No JsonPropertyName attributes — proves the fake uses web-defaults (camelCase,
    // case-insensitive) serialization, matching the real client.
    private class PlainRow
    {
        public string? FirstName { get; set; }
        public string? Email { get; set; }
    }

    [Test]
    public async Task Get_returns_all_rows_and_synthesized_envelope_when_params_omitted()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1,
            new Dictionary<string, string?> { ["name"] = "Acme", ["email"] = "hello@acme.test" },
            new Dictionary<string, string?> { ["name"] = "Globex", ["email"] = null });

        var response = await fake.GetImportedRowsAsync(1);

        await Assert.That(response.Records).Count().IsEqualTo(2);
        await Assert.That(response.Count).IsEqualTo(2);
        await Assert.That(response.TemplateKey).IsEqualTo("test_template");
        await Assert.That(response.Columns.Select(x => x.TemplateColumnKey)).IsEquivalentTo(["name", "email"]);
    }

    [Test]
    public async Task Get_pages_with_start_row_and_count()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Rows(5));

        var response = await fake.GetImportedRowsAsync(1, startRow: 2, count: 2);

        await Assert.That(response.Records.Select(x => x["name"]!)).IsEquivalentTo(["n2", "n3"]);
        await Assert.That(response.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Stream_yields_all_rows_and_stops_on_short_page()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Rows(5));

        var records = await fake.StreamImportedRowsAsync(1, pageSize: 2).ToListAsync();

        await Assert.That(records.Select(x => x["name"]!)).IsEquivalentTo(["n0", "n1", "n2", "n3", "n4"]);
    }

    [Test]
    public async Task Stream_is_empty_for_an_unseeded_embed()
    {
        var fake = new FakeOneSchemaApiClient();

        var records = await fake.StreamImportedRowsAsync(999).ToListAsync();

        await Assert.That(records).IsEmpty();
    }

    [Test]
    public async Task Stream_rejects_non_positive_page_size()
    {
        var fake = new FakeOneSchemaApiClient();

        await Assert.That(() => fake.StreamImportedRowsAsync(1, pageSize: 0))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Typed_reads_round_trip_with_web_defaults()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, new Dictionary<string, string?> { ["firstName"] = "Jane", ["email"] = "jane@example.com" });

        var records = await fake.StreamImportedRowsAsync<PlainRow>(1).ToListAsync();

        await Assert.That(records[0].FirstName).IsEqualTo("Jane");
        await Assert.That(records[0].Email).IsEqualTo("jane@example.com");
    }

    [Test]
    public async Task Typed_set_rows_serializes_with_web_defaults()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, new PlainRow { FirstName = "Jane", Email = "jane@example.com" });

        var response = await fake.GetImportedRowsAsync(1);

        await Assert.That(response.Records[0]["firstName"]).IsEqualTo("Jane");
        await Assert.That(response.Records[0]["email"]).IsEqualTo("jane@example.com");
    }

    [Test]
    public async Task Dictionary_rows_resolve_to_the_non_generic_overload_and_keep_keys_verbatim()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, new Dictionary<string, string?> { ["first_name"] = "Jane" });

        var response = await fake.GetImportedRowsAsync(1);

        await Assert.That(response.Records[0].Keys).IsEquivalentTo(["first_name"]);
    }

    [Test]
    public async Task Cancellation_stops_streaming()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Rows(3));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.That(async () =>
        {
            await foreach (var _ in fake.StreamImportedRowsAsync(1, pageSize: 2, cancellationToken: cts.Token))
            {
            }
        }).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task File_rows_serve_the_seeded_rows()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Rows(3));

        var records = await fake.StreamImportedFileRowsAsync(1).ToListAsync();

        await Assert.That(records.Select(x => x["name"]!)).IsEquivalentTo(["n0", "n1", "n2"]);
    }

    [Test]
    public async Task Get_embed_synthesizes_from_seeded_rows()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(7, Rows(3));

        var embed = await fake.GetEmbedAsync(7);

        await Assert.That(embed.TemplateKey).IsEqualTo("test_template");
        await Assert.That(embed.Status).IsEqualTo("imported");
        await Assert.That(embed.ImportedRowCount).IsEqualTo(3);
        await Assert.That(embed.Columns!.Select(x => x.TemplateColumnKey)).IsEquivalentTo(["name"]);
    }

    [Test]
    public async Task Find_embed_is_null_for_an_embed_neither_seeded_nor_set()
    {
        var fake = new FakeOneSchemaApiClient();

        await Assert.That(await fake.FindEmbedAsync(7)).IsNull();
    }

    [Test]
    public async Task Find_embed_synthesizes_from_seeded_rows()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(7, Rows(3));

        var embed = await fake.FindEmbedAsync(7);

        await Assert.That(embed!.ImportedRowCount).IsEqualTo(3);
    }

    [Test]
    public async Task A_set_embed_is_what_get_and_find_answer()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(7, Rows(3));
        fake.SetEmbed(new EmbedDetail { Id = 7, TemplateKey = "contacts", Status = "mapping", UserJwt = "a.b.c" });

        var found = await fake.FindEmbedAsync(7);
        var got = await fake.GetEmbedAsync(7);

        await Assert.That(found!.UserJwt).IsEqualTo("a.b.c");
        await Assert.That(got.Status).IsEqualTo("mapping");
    }

    [Test]
    public async Task File_url_is_synthesized_per_embed()
    {
        var fake = new FakeOneSchemaApiClient();

        var url = await fake.GetImportedFileUrlAsync(42);

        await Assert.That(url.ToString()).Contains("/embeds/42/");
    }

    internal static Dictionary<string, string?>[] Rows(int count)
        => Enumerable.Range(0, count)
            .Select(i => new Dictionary<string, string?> { ["name"] = $"n{i}" })
            .ToArray();
}
