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
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace OneSchema.AspNetCore.Client;

/// <summary>
/// Default <see cref="IOneSchemaApiClient"/> implementation backed by a typed <see cref="HttpClient"/>.
/// </summary>
public sealed class OneSchemaApiClient(HttpClient httpClient) : IOneSchemaApiClient
{
    // Matches the serialization behavior of ASP.NET Core model binding, ensuring TRecord
    // models behave identically to Row<TValues> models used by validation hooks.
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    // Presigned file URLs point at a different host and must NOT be requested through the typed
    // client, whose default headers carry the X-API-KEY. Shared across instances; the pooled
    // connection lifetime keeps DNS fresh.
    private static readonly HttpClient FileDownloadClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    });

    // Test seam: substitutes the presigned-URL download so streaming can be tested without HTTP.
    internal Func<Uri, CancellationToken, Task<Stream>>? FileStreamProvider { get; set; }

    /// <inheritdoc />
    public Task<ImportedRowsResponse> GetImportedRowsAsync(
        int embedId,
        int? startRow = null,
        int? count = null,
        CancellationToken cancellationToken = default)
        => GetImportedRowsCoreAsync<ImportedRowsResponse>(embedId, startRow, count, cancellationToken);

    /// <inheritdoc />
    public Task<ImportedRowsResponse<TRecord>> GetImportedRowsAsync<TRecord>(
        int embedId,
        int? startRow = null,
        int? count = null,
        CancellationToken cancellationToken = default) where TRecord : class
        => GetImportedRowsCoreAsync<ImportedRowsResponse<TRecord>>(embedId, startRow, count, cancellationToken);

    /// <inheritdoc />
    public IAsyncEnumerable<Dictionary<string, string?>> StreamImportedRowsAsync(
        int embedId,
        int pageSize = 1000,
        int startRow = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(startRow);
        return StreamCoreAsync<ImportedRowsResponse, Dictionary<string, string?>>(
            embedId, pageSize, startRow, static response => response.Records, cancellationToken);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TRecord> StreamImportedRowsAsync<TRecord>(
        int embedId,
        int pageSize = 1000,
        int startRow = 0,
        CancellationToken cancellationToken = default) where TRecord : class
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(startRow);
        return StreamCoreAsync<ImportedRowsResponse<TRecord>, TRecord>(
            embedId, pageSize, startRow, static response => response.Records, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<EmbedDetail> GetEmbedAsync(int embedId, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync($"v1/embeds/{embedId}", cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<EmbedDetail>(SerializerOptions, cancellationToken))!;
    }

    /// <inheritdoc />
    public async Task<EmbedDetail?> FindEmbedAsync(int embedId, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync($"v1/embeds/{embedId}", cancellationToken);

        // OneSchema answers an unknown embed id with 422 rather than 404.
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<EmbedDetail>(SerializerOptions, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Uri> GetImportedFileUrlAsync(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync(BuildImportedFileUrlUri(embedId, rowFilter), cancellationToken);
        response.EnsureSuccessStatusCode();
        var payload = await response.Content.ReadFromJsonAsync<ImportedFileUrlResponse>(SerializerOptions, cancellationToken);
        return new Uri(payload!.Url);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<Dictionary<string, string?>> StreamImportedFileRowsAsync(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        int startRow = 0,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startRow);

        var headerMap = await GetFileHeaderMapAsync(embedId, cancellationToken);
        var fileUrl = await GetImportedFileUrlAsync(embedId, rowFilter, cancellationToken);

        if (FileStreamProvider is not null)
        {
            await using var fileStream = await FileStreamProvider(fileUrl, cancellationToken);
            await foreach (var row in ImportedCsvParser.ParseAsync(fileStream, headerMap, startRow, cancellationToken))
                yield return row;
            yield break;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, fileUrl);
        using var response = await FileDownloadClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        await foreach (var row in ImportedCsvParser.ParseAsync(stream, headerMap, startRow, cancellationToken))
            yield return row;
    }

    // The imported file's headers are template column NAMES (display labels) while records from
    // the imported-rows endpoint are keyed by template column KEYS. One metadata page provides the
    // name→key mapping, keeping file-sourced rows identical to imported-rows records.
    private async Task<Dictionary<string, string>> GetFileHeaderMapAsync(int embedId, CancellationToken cancellationToken)
    {
        var metadata = await GetImportedRowsAsync(embedId, startRow: 0, count: 1, cancellationToken);

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var column in metadata.Columns)
        {
            map.TryAdd(column.TemplateColumnName, column.TemplateColumnKey);
            // Headers already equal to a key (or templates whose name matches the key) map to themselves.
            map.TryAdd(column.TemplateColumnKey, column.TemplateColumnKey);
        }

        return map;
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<TRecord> StreamImportedFileRowsAsync<TRecord>(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        int startRow = 0,
        [EnumeratorCancellation] CancellationToken cancellationToken = default) where TRecord : class
    {
        await foreach (var row in StreamImportedFileRowsAsync(embedId, rowFilter, startRow, cancellationToken))
        {
            yield return JsonSerializer.Deserialize<TRecord>(
                JsonSerializer.SerializeToUtf8Bytes(row, SerializerOptions), SerializerOptions)!;
        }
    }

    private async Task<TResponse> GetImportedRowsCoreAsync<TResponse>(
        int embedId, int? startRow, int? count, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildImportedRowsUri(embedId, startRow, count));
        // ResponseHeadersRead avoids buffering the full body, deserialization streams from the network.
        using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TResponse>(SerializerOptions, cancellationToken))!;
    }

    private async IAsyncEnumerable<TRecord> StreamCoreAsync<TResponse, TRecord>(
        int embedId,
        int pageSize,
        int startRow,
        Func<TResponse, TRecord[]> recordSelector,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (true)
        {
            var response = await GetImportedRowsCoreAsync<TResponse>(embedId, startRow, pageSize, cancellationToken);
            var records = recordSelector(response);

            foreach (var record in records)
                yield return record;

            if (records.Length < pageSize)
                yield break;

            startRow += pageSize;
        }
    }

    private static string BuildImportedRowsUri(int embedId, int? startRow, int? count)
    {
        // Relative URI so custom base addresses compose correctly.
        // Omitted parameters fall back to the API defaults (start_row=0, count=all rows).
        var query = QueryString.Empty;
        if (startRow is not null)
            query = query.Add("start_row", startRow.Value.ToString(CultureInfo.InvariantCulture));
        if (count is not null)
            query = query.Add("count", count.Value.ToString(CultureInfo.InvariantCulture));

        return $"v1/embeds/{embedId}/imported-rows{query.ToUriComponent()}";
    }

    private static string BuildImportedFileUrlUri(int embedId, ImportedFileRowFilter rowFilter)
    {
        var filter = rowFilter switch
        {
            ImportedFileRowFilter.All => "all",
            ImportedFileRowFilter.Clean => "clean",
            ImportedFileRowFilter.Errors => "errors",
            _ => throw new ArgumentOutOfRangeException(nameof(rowFilter), rowFilter, null),
        };

        return $"v1/embeds/{embedId}/imported-file-url?row_filter={filter}";
    }
}
