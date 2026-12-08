using System.Net;
using System.Text;
using System.Web;
using OneSchema.AspNetCore.Client;
using OneSchema.AspNetCore.Testing;
using OneSchema.AspNetCore.Tests.Infrastructure;

namespace OneSchema.AspNetCore.Tests;

public class StreamResumeTests
{
    private const string EmptyPage =
        """
        {"template_key":"contacts","workspace_id":1,"sheet_id":1,"sheet_metadata":{"original_file_name":"c.csv"},
         "columns":[{"sheet_column_name":"Name","template_column_name":"Name","template_column_key":"name"}],
         "count":0,"records":[]}
        """;

    [Test]
    public async Task Paged_stream_asks_the_api_for_rows_from_the_start_row()
    {
        var stub = new StubHttpMessageHandler(_ => Json(EmptyPage));
        var client = Client(stub);

        await client.StreamImportedRowsAsync(123, pageSize: 50, startRow: 120).ToListAsync();

        var query = HttpUtility.ParseQueryString(stub.Requests[0].RequestUri!.Query);
        await Assert.That(query["start_row"]).IsEqualTo("120");
    }

    [Test]
    public async Task File_stream_skips_the_rows_before_the_start_row()
    {
        var stub = new StubHttpMessageHandler(request => request.RequestUri!.AbsolutePath.EndsWith("/imported-rows")
            ? Json(EmptyPage)
            : Json("""{"url":"https://bucket.s3.test/file.csv"}"""));
        var client = Client(stub);
        client.FileStreamProvider = (_, _) =>
            Task.FromResult<Stream>(new MemoryStream("Name\na\n\nb\nc\n"u8.ToArray()));

        var rows = await client.StreamImportedFileRowsAsync(123, startRow: 2).ToListAsync();

        // The blank line is not a row, so the third row is "c".
        await Assert.That(rows.Select(x => x["name"]!)).IsEquivalentTo(["c"]);
    }

    [Test]
    public async Task Fake_streams_start_at_the_start_row()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Rows(5));

        var paged = await fake.StreamImportedRowsAsync(1, pageSize: 2, startRow: 3).ToListAsync();
        var file = await fake.StreamImportedFileRowsAsync(1, startRow: 4).ToListAsync();

        await Assert.That(paged.Select(x => x["name"]!)).IsEquivalentTo(["n3", "n4"]);
        await Assert.That(file.Select(x => x["name"]!)).IsEquivalentTo(["n4"]);
    }

    [Test]
    public async Task Fake_failure_fails_every_call_until_cleared()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Rows(2));
        fake.SetFailure(1, new HttpRequestException("down"));

        await Assert.That(() => fake.FindEmbedAsync(1)).Throws<HttpRequestException>();
        await Assert.That(async () => await fake.StreamImportedFileRowsAsync(1).ToListAsync())
            .Throws<HttpRequestException>();

        fake.ClearFailure(1);

        await Assert.That(await fake.StreamImportedFileRowsAsync(1).ToListAsync()).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Fake_failure_after_rows_yields_them_first_and_leaves_other_calls_working()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Rows(5));
        fake.SetFailure(1, new HttpRequestException("down"), afterRows: 2);
        var yielded = new List<string>();

        await Assert.That(async () =>
        {
            await foreach (var row in fake.StreamImportedFileRowsAsync(1))
                yielded.Add(row["name"]!);
        }).Throws<HttpRequestException>();

        await Assert.That(yielded).IsEquivalentTo(["n0", "n1"]);
        await Assert.That(await fake.FindEmbedAsync(1)).IsNotNull();
    }

    private static OneSchemaApiClient Client(StubHttpMessageHandler stub)
        => new(new HttpClient(stub) { BaseAddress = OneSchemaApiOptions.UnitedStatesBaseAddress });

    private static HttpResponseMessage Json(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static Dictionary<string, string?>[] Rows(int count)
        => Enumerable.Range(0, count)
            .Select(i => new Dictionary<string, string?> { ["name"] = $"n{i}" })
            .ToArray();
}
