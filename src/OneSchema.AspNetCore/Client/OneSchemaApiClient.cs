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
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        return StreamCoreAsync<ImportedRowsResponse, Dictionary<string, string?>>(
            embedId, pageSize, static response => response.Records, cancellationToken);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TRecord> StreamImportedRowsAsync<TRecord>(
        int embedId,
        int pageSize = 1000,
        CancellationToken cancellationToken = default) where TRecord : class
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        return StreamCoreAsync<ImportedRowsResponse<TRecord>, TRecord>(
            embedId, pageSize, static response => response.Records, cancellationToken);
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
        Func<TResponse, TRecord[]> recordSelector,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var startRow = 0;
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
}
