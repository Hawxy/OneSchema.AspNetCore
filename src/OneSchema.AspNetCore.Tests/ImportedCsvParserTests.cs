using System.Text;
using OneSchema.AspNetCore.Client;

namespace OneSchema.AspNetCore.Tests;

public class ImportedCsvParserTests
{
    [Test]
    public async Task Parses_header_and_rows()
    {
        var rows = await Parse("name,email\nAcme,hello@acme.test\nGlobex,info@globex.test\n");

        await Assert.That(rows).Count().IsEqualTo(2);
        await Assert.That(rows[0]["name"]).IsEqualTo("Acme");
        await Assert.That(rows[0]["email"]).IsEqualTo("hello@acme.test");
        await Assert.That(rows[1]["name"]).IsEqualTo("Globex");
    }

    [Test]
    public async Task Handles_crlf_line_endings()
    {
        var rows = await Parse("name\r\nAcme\r\nGlobex\r\n");

        await Assert.That(rows.Select(x => x["name"]!)).IsEquivalentTo(["Acme", "Globex"]);
    }

    [Test]
    public async Task Quoted_fields_preserve_commas_quotes_and_newlines()
    {
        var rows = await Parse("name,notes\n\"Acme, Inc.\",\"Said \"\"hi\"\"\nacross two lines\"\n");

        await Assert.That(rows).Count().IsEqualTo(1);
        await Assert.That(rows[0]["name"]).IsEqualTo("Acme, Inc.");
        await Assert.That(rows[0]["notes"]).IsEqualTo("Said \"hi\"\nacross two lines");
    }

    [Test]
    public async Task Empty_cells_and_missing_trailing_fields_map_to_null()
    {
        var rows = await Parse("a,b,c\n1,,3\n4\n");

        await Assert.That(rows[0]["a"]).IsEqualTo("1");
        await Assert.That(rows[0]["b"]).IsNull();
        await Assert.That(rows[0]["c"]).IsEqualTo("3");
        await Assert.That(rows[1]["a"]).IsEqualTo("4");
        await Assert.That(rows[1]["b"]).IsNull();
        await Assert.That(rows[1]["c"]).IsNull();
    }

    [Test]
    public async Task Quoted_empty_string_maps_to_null()
    {
        var rows = await Parse("a,b\n\"\",x\n");

        await Assert.That(rows[0]["a"]).IsNull();
        await Assert.That(rows[0]["b"]).IsEqualTo("x");
    }

    [Test]
    public async Task Final_row_without_trailing_newline_is_emitted()
    {
        var rows = await Parse("name\nAcme");

        await Assert.That(rows).Count().IsEqualTo(1);
        await Assert.That(rows[0]["name"]).IsEqualTo("Acme");
    }

    [Test]
    public async Task Blank_lines_are_skipped()
    {
        var rows = await Parse("name\nAcme\n\nGlobex\n\n");

        await Assert.That(rows.Select(x => x["name"]!)).IsEquivalentTo(["Acme", "Globex"]);
    }

    [Test]
    public async Task Utf8_bom_does_not_leak_into_the_first_header()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat("name\nAcme\n"u8.ToArray()).ToArray();
        using var stream = new MemoryStream(bytes);

        var rows = await ImportedCsvParser.ParseAsync(stream).ToListAsync();

        await Assert.That(rows[0].Keys).IsEquivalentTo(["name"]);
    }

    [Test]
    public async Task Fields_spanning_the_read_buffer_boundary_stay_intact()
    {
        // Larger than the parser's 8192-char read buffer, so the quoted value and the CRLF pairs
        // are guaranteed to straddle buffer boundaries.
        var big = new string('x', 20_000);
        var rows = await Parse($"name,notes\r\nAcme,\"{big}\"\r\nGlobex,after\r\n");

        await Assert.That(rows).Count().IsEqualTo(2);
        await Assert.That(rows[0]["notes"]).IsEqualTo(big);
        await Assert.That(rows[1]["notes"]).IsEqualTo("after");
    }

    [Test]
    public async Task Header_map_renames_mapped_headers_and_passes_unmapped_through()
    {
        var map = new Dictionary<string, string> { ["Employer Name"] = "name" };
        using var stream = new MemoryStream("Employer Name,notes\nAcme,hi\n"u8.ToArray());

        var rows = await ImportedCsvParser.ParseAsync(stream, map).ToListAsync();

        await Assert.That(rows[0].Keys).IsEquivalentTo(["name", "notes"]);
        await Assert.That(rows[0]["name"]).IsEqualTo("Acme");
    }

    [Test]
    public async Task Cancellation_stops_parsing()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        using var stream = new MemoryStream("name\nAcme\n"u8.ToArray());

        await Assert.That(async () =>
        {
            await foreach (var _ in ImportedCsvParser.ParseAsync(stream, cancellationToken: cts.Token))
            {
            }
        }).Throws<OperationCanceledException>();
    }

    private static async Task<List<Dictionary<string, string?>>> Parse(string csv)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        return await ImportedCsvParser.ParseAsync(stream).ToListAsync();
    }
}
