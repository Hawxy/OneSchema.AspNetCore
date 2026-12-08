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
namespace OneSchema.AspNetCore.Client;

/// <summary>
/// Client for the OneSchema REST API.
/// </summary>
public interface IOneSchemaApiClient
{
    /// <summary>
    /// Gets a page of imported rows for an embed session.
    /// Throws <see cref="HttpRequestException"/> if the API returns a non-success status code.
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="startRow">0-based index of the first row to return. The API defaults to 0 when omitted.</param>
    /// <param name="count">Number of rows to return. The API defaults to all rows when omitted.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    Task<ImportedRowsResponse> GetImportedRowsAsync(
        int embedId,
        int? startRow = null,
        int? count = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a page of imported rows for an embed session, with each record deserialized
    /// into <typeparamref name="TRecord"/>.
    /// Throws <see cref="HttpRequestException"/> if the API returns a non-success status code.
    /// </summary>
    /// <typeparam name="TRecord">
    /// A class whose properties map to the Column Keys of the Template's columns.
    /// Use <see cref="System.Text.Json.Serialization.JsonPropertyNameAttribute"/> to control the mapping.
    /// </typeparam>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="startRow">0-based index of the first row to return. The API defaults to 0 when omitted.</param>
    /// <param name="count">Number of rows to return. The API defaults to all rows when omitted.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    Task<ImportedRowsResponse<TRecord>> GetImportedRowsAsync<TRecord>(
        int embedId,
        int? startRow = null,
        int? count = null,
        CancellationToken cancellationToken = default) where TRecord : class;

    /// <summary>
    /// Streams all imported rows for an embed session, fetching pages of
    /// <paramref name="pageSize"/> rows as the sequence is enumerated.
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="pageSize">Number of rows fetched per request. Must be at least 1.</param>
    /// <param name="startRow">0-based index of the first row to return, to resume a stream after the rows already processed.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    IAsyncEnumerable<Dictionary<string, string?>> StreamImportedRowsAsync(
        int embedId,
        int pageSize = 1000,
        int startRow = 0,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams all imported rows for an embed session deserialized into <typeparamref name="TRecord"/>,
    /// fetching pages of <paramref name="pageSize"/> rows as the sequence is enumerated.
    /// </summary>
    /// <typeparam name="TRecord">
    /// A class whose properties map to the Column Keys of the Template's columns.
    /// Use <see cref="System.Text.Json.Serialization.JsonPropertyNameAttribute"/> to control the mapping.
    /// </typeparam>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="pageSize">Number of rows fetched per request. Must be at least 1.</param>
    /// <param name="startRow">0-based index of the first row to return, to resume a stream after the rows already processed.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    IAsyncEnumerable<TRecord> StreamImportedRowsAsync<TRecord>(
        int embedId,
        int pageSize = 1000,
        int startRow = 0,
        CancellationToken cancellationToken = default) where TRecord : class;

    /// <summary>
    /// Gets an embed session's details — template key, status, columns, and (once imported) the
    /// total imported row count.
    /// Throws <see cref="HttpRequestException"/> if the API returns a non-success status code.
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    Task<EmbedDetail> GetEmbedAsync(int embedId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets an embed session's details, or <see langword="null"/> when OneSchema knows no embed
    /// session with that id (the API answers <c>404</c> or <c>422</c>).
    /// Throws <see cref="HttpRequestException"/> for any other non-success status code.
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    Task<EmbedDetail?> FindEmbedAsync(int embedId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a presigned URL for the imported CSV file of an embed session. The URL is valid for
    /// 15 minutes and must be downloaded without the OneSchema API key. Note the file's headers
    /// are template column display names, not template column keys — the streaming variants remap
    /// them; raw downloads must handle this themselves.
    /// Throws <see cref="HttpRequestException"/> if the API returns a non-success status code.
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="rowFilter">Which rows the file should contain. Defaults to all rows.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    Task<Uri> GetImportedFileUrlAsync(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams all imported rows for an embed session by downloading and parsing the imported CSV
    /// file — three requests in total (column metadata, presigned URL, download), regardless of
    /// row count. Prefer this over <see cref="StreamImportedRowsAsync(int, int, int, CancellationToken)"/>
    /// for large imports, where per-page requests dominate the import time. Rows are keyed by
    /// template column key and empty cells are returned as <see langword="null"/>, identical to
    /// the imported-rows endpoint.
    /// </summary>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="rowFilter">Which rows the file should contain. Defaults to all rows.</param>
    /// <param name="startRow">0-based index of the first row to return, to resume a stream after the rows already processed. The whole file is still downloaded.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    IAsyncEnumerable<Dictionary<string, string?>> StreamImportedFileRowsAsync(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        int startRow = 0,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Streams all imported rows for an embed session from the imported CSV file, with each record
    /// deserialized into <typeparamref name="TRecord"/> — three requests in total (column metadata,
    /// presigned URL, download), regardless of row count. Prefer this over
    /// <see cref="StreamImportedRowsAsync{TRecord}(int, int, int, CancellationToken)"/> for large
    /// imports, where per-page requests dominate the import time.
    /// </summary>
    /// <typeparam name="TRecord">
    /// A class whose properties map to the Column Keys of the Template's columns.
    /// Use <see cref="System.Text.Json.Serialization.JsonPropertyNameAttribute"/> to control the mapping.
    /// </typeparam>
    /// <param name="embedId">The id of the embed session.</param>
    /// <param name="rowFilter">Which rows the file should contain. Defaults to all rows.</param>
    /// <param name="startRow">0-based index of the first row to return, to resume a stream after the rows already processed. The whole file is still downloaded.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    IAsyncEnumerable<TRecord> StreamImportedFileRowsAsync<TRecord>(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        int startRow = 0,
        CancellationToken cancellationToken = default) where TRecord : class;
}
