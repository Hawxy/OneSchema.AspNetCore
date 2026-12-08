using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.Extensions.DependencyInjection;
using OneSchema.AspNetCore.Client;
using OneSchema.AspNetCore.Tests.Infrastructure;
using OneSchemaSandbox.Handlers;

namespace OneSchema.AspNetCore.Tests;

public class OneSchemaApiClientTests
{
    [Test]
    public async Task Request_targets_imported_rows_url_without_query_when_params_omitted()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload([])));
        var client = CreateClient(stub);

        await client.GetImportedRowsAsync(123);

        await Assert.That(stub.Requests[0].RequestUri!.ToString())
            .IsEqualTo("https://api.oneschema.co/v1/embeds/123/imported-rows");
    }

    [Test]
    public async Task Request_includes_start_row_and_count_when_provided()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload([])));
        var client = CreateClient(stub);

        await client.GetImportedRowsAsync(123, startRow: 100, count: 50);

        await Assert.That(stub.Requests[0].RequestUri!.ToString())
            .IsEqualTo("https://api.oneschema.co/v1/embeds/123/imported-rows?start_row=100&count=50");
    }

    [Test]
    public async Task Full_payload_deserializes_into_untyped_response()
    {
        object[] records =
        [
            new Dictionary<string, string?> { ["first_name"] = "Jane", ["email"] = "jane@example.com" },
            new Dictionary<string, string?> { ["first_name"] = "Bob", ["email"] = null }
        ];
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload(records)));
        var client = CreateClient(stub);

        var response = await client.GetImportedRowsAsync(123);

        await Assert.That(response.TemplateKey).IsEqualTo("contacts");
        await Assert.That(response.WorkspaceId).IsEqualTo(313174);
        await Assert.That(response.SheetId).IsEqualTo(88914);
        await Assert.That(response.SheetMetadata.OriginalFileName).IsEqualTo("contacts.csv");
        await Assert.That(response.Columns).Count().IsEqualTo(2);
        await Assert.That(response.Columns[0].TemplateColumnKey).IsEqualTo("first_name");
        await Assert.That(response.Count).IsEqualTo(2);
        await Assert.That(response.Records).Count().IsEqualTo(2);
        await Assert.That(response.Records[0]["first_name"]).IsEqualTo("Jane");
        await Assert.That(response.Records[1]["email"]).IsNull();
        await Assert.That(response.ErrorRecords).IsNotNull();
    }

    [Test]
    public async Task Payload_without_error_records_deserializes()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload([], includeErrorRecords: false)));
        var client = CreateClient(stub);

        var response = await client.GetImportedRowsAsync(123);

        await Assert.That(response.ErrorRecords).IsNull();
    }

    [Test]
    public async Task Generic_response_deserializes_records_into_user_model()
    {
        object[] records =
        [
            new Dictionary<string, string?> { ["first_name"] = "Jane", ["last_name"] = "Doe", ["email"] = "jane@example.com" }
        ];
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload(records)));
        var client = CreateClient(stub);

        var response = await client.GetImportedRowsAsync<ContactRow>(123);

        await Assert.That(response.Records).Count().IsEqualTo(1);
        await Assert.That(response.Records[0].FirstName).IsEqualTo("Jane");
        await Assert.That(response.Records[0].LastName).IsEqualTo("Doe");
        await Assert.That(response.Records[0].Email).IsEqualTo("jane@example.com");
    }

    [Test]
    public async Task Di_registration_applies_api_key_header_and_base_address()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload([])));

        var services = new ServiceCollection();
        services.AddOneSchemaApiClient(opts =>
        {
            opts.ApiKey = "test-api-key";
            opts.BaseAddress = OneSchemaApiOptions.EuropeBaseAddress;
        }).ConfigurePrimaryHttpMessageHandler(() => stub);

        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IOneSchemaApiClient>();

        await client.GetImportedRowsAsync(123);

        var request = stub.Requests[0];
        await Assert.That(request.RequestUri!.Host).IsEqualTo("api.eu.oneschema.co");
        await Assert.That(request.Headers.GetValues("X-API-KEY").Single()).IsEqualTo("test-api-key");
    }

    [Test]
    public async Task Streaming_yields_all_records_across_multiple_pages()
    {
        var stub = new StubHttpMessageHandler(request => JsonResponse(BuildPagedPayload(request, totalRecords: 5)));
        var client = CreateClient(stub);

        var names = new List<string>();
        await foreach (var record in client.StreamImportedRowsAsync(123, pageSize: 2))
            names.Add(record["first_name"]!);

        await Assert.That(names).IsEquivalentTo(["Name0", "Name1", "Name2", "Name3", "Name4"]);
        await Assert.That(stub.Requests).Count().IsEqualTo(3);
        await Assert.That(GetStartRow(stub.Requests[0])).IsEqualTo(0);
        await Assert.That(GetStartRow(stub.Requests[1])).IsEqualTo(2);
        await Assert.That(GetStartRow(stub.Requests[2])).IsEqualTo(4);
    }

    [Test]
    public async Task Streaming_stops_after_final_partial_page()
    {
        var stub = new StubHttpMessageHandler(request => JsonResponse(BuildPagedPayload(request, totalRecords: 3)));
        var client = CreateClient(stub);

        var records = await client.StreamImportedRowsAsync(123, pageSize: 2).ToListAsync();

        await Assert.That(records).Count().IsEqualTo(3);
        await Assert.That(stub.Requests).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Streaming_returns_empty_for_empty_result()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload([])));
        var client = CreateClient(stub);

        var records = await client.StreamImportedRowsAsync(123).ToListAsync();

        await Assert.That(records).IsEmpty();
        await Assert.That(stub.Requests).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Streaming_generic_yields_typed_records()
    {
        var stub = new StubHttpMessageHandler(request => JsonResponse(BuildPagedPayload(request, totalRecords: 3)));
        var client = CreateClient(stub);

        var records = await client.StreamImportedRowsAsync<ContactRow>(123, pageSize: 2).ToListAsync();

        await Assert.That(records).Count().IsEqualTo(3);
        await Assert.That(records[2].FirstName).IsEqualTo("Name2");
    }

    [Test]
    public async Task Streaming_rejects_non_positive_page_size()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(BuildPayload([])));
        var client = CreateClient(stub);

        await Assert.That(() => client.StreamImportedRowsAsync(123, pageSize: 0))
            .Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Unprocessable_entity_throws_http_request_exception_with_status_code()
    {
        var stub = new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity));
        var client = CreateClient(stub);

        var exception = await Assert.That(async () => { await client.GetImportedRowsAsync(123); })
            .Throws<HttpRequestException>();

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity);
    }

    [Test]
    public async Task Cancellation_stops_streaming()
    {
        using var cts = new CancellationTokenSource();
        var stub = new StubHttpMessageHandler(request =>
        {
            // Cancel after the first (full) page so the next fetch observes the cancellation.
            cts.Cancel();
            return JsonResponse(BuildPagedPayload(request, totalRecords: 4));
        });
        var client = CreateClient(stub);

        await Assert.That(async () =>
        {
            await foreach (var _ in client.StreamImportedRowsAsync(123, pageSize: 2, cancellationToken: cts.Token))
            {
            }
        }).Throws<OperationCanceledException>();

        await Assert.That(stub.Requests).Count().IsEqualTo(1);
    }

    [Test]
    public async Task Imported_file_url_request_targets_expected_uri_and_parses_response()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse("""{"url":"https://bucket.s3.test/file.csv?sig=abc"}"""));
        var client = CreateClient(stub);

        var url = await client.GetImportedFileUrlAsync(123);

        await Assert.That(stub.Requests[0].RequestUri!.ToString())
            .IsEqualTo("https://api.oneschema.co/v1/embeds/123/imported-file-url?row_filter=all");
        await Assert.That(url.ToString()).IsEqualTo("https://bucket.s3.test/file.csv?sig=abc");
    }

    [Test]
    public async Task Imported_file_url_passes_the_row_filter()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse("""{"url":"https://bucket.s3.test/file.csv"}"""));
        var client = CreateClient(stub);

        await client.GetImportedFileUrlAsync(123, ImportedFileRowFilter.Clean);
        await client.GetImportedFileUrlAsync(123, ImportedFileRowFilter.Errors);

        await Assert.That(stub.Requests[0].RequestUri!.Query).IsEqualTo("?row_filter=clean");
        await Assert.That(stub.Requests[1].RequestUri!.Query).IsEqualTo("?row_filter=errors");
    }

    [Test]
    public async Task Streaming_file_rows_downloads_the_presigned_url_and_parses_the_csv()
    {
        var stub = FileStreamingStub();
        var client = CreateClient(stub);

        Uri? downloadedUrl = null;
        client.FileStreamProvider = (url, _) =>
        {
            downloadedUrl = url;
            return Task.FromResult<Stream>(new MemoryStream("first_name,email\nJane,jane@example.com\nBob,\n"u8.ToArray()));
        };

        var records = await client.StreamImportedFileRowsAsync(123).ToListAsync();

        // Exactly two API requests: column metadata and the URL lookup. The file itself comes
        // from the presigned host.
        await Assert.That(stub.Requests).Count().IsEqualTo(2);
        await Assert.That(downloadedUrl!.ToString()).IsEqualTo("https://bucket.s3.test/file.csv");
        await Assert.That(records).Count().IsEqualTo(2);
        await Assert.That(records[0]["first_name"]).IsEqualTo("Jane");
        await Assert.That(records[1]["email"]).IsNull();
    }

    [Test]
    public async Task Streaming_file_rows_remaps_display_name_headers_to_template_keys()
    {
        // The imported file's headers are template column display names ("First Name"), while
        // rows must come back keyed by template column keys ("first_name") for parity with the
        // imported-rows endpoint.
        var stub = FileStreamingStub();
        var client = CreateClient(stub);
        client.FileStreamProvider = (_, _) =>
            Task.FromResult<Stream>(new MemoryStream("First Name,Email\nJane,jane@example.com\n"u8.ToArray()));

        var records = await client.StreamImportedFileRowsAsync(123).ToListAsync();

        var metadataRequest = stub.Requests.Single(r => r.RequestUri!.AbsolutePath.EndsWith("/imported-rows"));
        await Assert.That(metadataRequest.RequestUri!.Query).IsEqualTo("?start_row=0&count=1");
        await Assert.That(records[0].Keys).IsEquivalentTo(["first_name", "email"]);
        await Assert.That(records[0]["first_name"]).IsEqualTo("Jane");
    }

    [Test]
    public async Task Streaming_file_rows_generic_yields_typed_records()
    {
        var stub = FileStreamingStub();
        var client = CreateClient(stub);
        client.FileStreamProvider = (_, _) =>
            Task.FromResult<Stream>(new MemoryStream("first_name,last_name,email\nJane,Doe,jane@example.com\n"u8.ToArray()));

        var records = await client.StreamImportedFileRowsAsync<ContactRow>(123).ToListAsync();

        await Assert.That(records).Count().IsEqualTo(1);
        await Assert.That(records[0].FirstName).IsEqualTo("Jane");
        await Assert.That(records[0].LastName).IsEqualTo("Doe");
        await Assert.That(records[0].Email).IsEqualTo("jane@example.com");
    }

    [Test]
    public async Task Get_embed_targets_expected_uri_and_parses_the_response()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(
            """
            {"id":123,"template_key":"contacts","status":"imported","imported_row_count":42,
             "columns":[{"id":1,"name":"name","template_column_key":"first_name","is_custom":false}]}
            """));
        var client = CreateClient(stub);

        var embed = await client.GetEmbedAsync(123);

        await Assert.That(stub.Requests[0].RequestUri!.ToString()).IsEqualTo("https://api.oneschema.co/v1/embeds/123");
        await Assert.That(embed.TemplateKey).IsEqualTo("contacts");
        await Assert.That(embed.Status).IsEqualTo("imported");
        await Assert.That(embed.ImportedRowCount).IsEqualTo(42);
        await Assert.That(embed.Columns![0].TemplateColumnKey).IsEqualTo("first_name");
    }

    [Test]
    public async Task Find_embed_parses_the_session_token()
    {
        var stub = new StubHttpMessageHandler(_ => JsonResponse(
            """{"id":123,"template_key":"contacts","status":"imported","user_jwt":"a.b.c"}"""));
        var client = CreateClient(stub);

        var embed = await client.FindEmbedAsync(123);

        await Assert.That(stub.Requests[0].RequestUri!.ToString()).IsEqualTo("https://api.oneschema.co/v1/embeds/123");
        await Assert.That(embed!.UserJwt).IsEqualTo("a.b.c");
    }

    [Test]
    [Arguments(HttpStatusCode.NotFound)]
    [Arguments(HttpStatusCode.UnprocessableEntity)]
    public async Task Find_embed_returns_null_for_an_unknown_embed(HttpStatusCode status)
    {
        var client = CreateClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(status)));

        var embed = await client.FindEmbedAsync(123);

        await Assert.That(embed).IsNull();
    }

    [Test]
    public async Task Find_embed_throws_on_any_other_failure()
    {
        var client = CreateClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        await Assert.That(() => client.FindEmbedAsync(123)).Throws<HttpRequestException>();
    }

    // Routes the two API calls file streaming makes: column metadata (display name → key mapping
    // for First Name/Email) and the presigned URL lookup.
    internal static StubHttpMessageHandler FileStreamingStub()
        => new(request => request.RequestUri!.AbsolutePath.EndsWith("/imported-rows")
            ? JsonResponse(BuildPayload([]))
            : JsonResponse("""{"url":"https://bucket.s3.test/file.csv"}"""));

    internal static OneSchemaApiClient CreateClient(StubHttpMessageHandler stub)
        => new(new HttpClient(stub) { BaseAddress = OneSchemaApiOptions.UnitedStatesBaseAddress });

    internal static HttpResponseMessage JsonResponse(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static int GetStartRow(HttpRequestMessage request)
        => int.Parse(HttpUtility.ParseQueryString(request.RequestUri!.Query)["start_row"]!);

    // Returns the page of records for the requested start_row and count out of totalRecords.
    private static string BuildPagedPayload(HttpRequestMessage request, int totalRecords)
    {
        var query = HttpUtility.ParseQueryString(request.RequestUri!.Query);
        var startRow = int.Parse(query["start_row"]!);
        var count = int.Parse(query["count"]!);

        var records = Enumerable.Range(startRow, Math.Max(0, Math.Min(count, totalRecords - startRow)))
            .Select(object (i) => new Dictionary<string, string?>
            {
                ["first_name"] = $"Name{i}",
                ["email"] = $"name{i}@example.com"
            })
            .ToArray();

        return BuildPayload(records);
    }

    private static string BuildPayload(object[] records, bool includeErrorRecords = true)
    {
        var payload = new Dictionary<string, object?>
        {
            ["template_key"] = "contacts",
            ["workspace_id"] = 313174,
            ["workspace_metadata"] = new { customer_id = "cust-1" },
            ["sheet_id"] = 88914,
            ["sheet_metadata"] = new { original_file_name = "contacts.csv" },
            ["columns"] = new object[]
            {
                new { sheet_column_name = "First Name", template_column_name = "First Name", template_column_key = "first_name" },
                new { sheet_column_name = "Email", template_column_name = "Email", template_column_key = "email" }
            },
            ["count"] = records.Length,
            ["records"] = records
        };

        if (includeErrorRecords)
            payload["error_records"] = Array.Empty<object>();

        return JsonSerializer.Serialize(payload);
    }
}
