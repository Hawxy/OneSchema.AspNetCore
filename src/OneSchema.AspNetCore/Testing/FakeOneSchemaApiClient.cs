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
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using OneSchema.AspNetCore.Api;
using OneSchema.AspNetCore.Client;

namespace OneSchema.AspNetCore.Testing;

/// <summary>
/// In-memory <see cref="IOneSchemaApiClient"/> for tests: seed rows per embed id with
/// <see cref="SetRows(int, Dictionary{string, string?}[])"/>, then substitute it for the real
/// client in the service collection. Paging and streaming semantics mirror
/// <see cref="OneSchemaApiClient"/>: <c>startRow</c>/<c>count</c> slice the seeded rows, streams
/// page through them and terminate on a short page, and typed reads deserialize with the same
/// web-defaults serializer as production.
/// </summary>
/// <example>
/// <code>
/// var fake = new FakeOneSchemaApiClient();
/// fake.SetRows(1234,
///     new Dictionary&lt;string, string?&gt; { ["name"] = "Acme", ["email"] = "hello@acme.test" });
///
/// services.RemoveAll&lt;IOneSchemaApiClient&gt;();
/// services.AddSingleton&lt;IOneSchemaApiClient&gt;(fake);
/// </code>
/// </example>
public sealed class FakeOneSchemaApiClient : IOneSchemaApiClient
{
    // Matches OneSchemaApiClient's serializer so typed reads behave identically to production.
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly ConcurrentDictionary<int, Dictionary<string, string?>[]> _rows = new();
    private readonly ConcurrentDictionary<int, EmbedDetail> _embeds = new();
    private readonly ConcurrentDictionary<int, (Exception Exception, int AfterRows)> _failures = new();

    /// <summary>
    /// Template key stamped on every synthesized response envelope.
    /// </summary>
    public string TemplateKey { get; set; } = "test_template";

    /// <summary>
    /// Replaces the rows returned for <paramref name="embedId"/>. Each dictionary is one record,
    /// keyed by template column key.
    /// </summary>
    public void SetRows(int embedId, params Dictionary<string, string?>[] rows)
    {
        _rows[embedId] = rows;
    }

    /// <summary>
    /// Replaces the details returned for <paramref name="embed"/>'s id by
    /// <see cref="GetEmbedAsync"/> and <see cref="FindEmbedAsync"/>, such as the
    /// <see cref="EmbedDetail.UserJwt"/> the session was opened with.
    /// </summary>
    public void SetEmbed(EmbedDetail embed)
    {
        ArgumentNullException.ThrowIfNull(embed);
        _embeds[embed.Id] = embed;
    }

    /// <summary>
    /// Makes calls for <paramref name="embedId"/> throw <paramref name="exception"/>, as an
    /// unreachable or failing OneSchema would. With <paramref name="afterRows"/> above zero only the
    /// streams fail, once they have yielded the embed's first <paramref name="afterRows"/> rows
    /// (counted from the start of the embed, whatever <c>startRow</c> the stream began at).
    /// </summary>
    public void SetFailure(int embedId, Exception exception, int afterRows = 0)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentOutOfRangeException.ThrowIfNegative(afterRows);
        _failures[embedId] = (exception, afterRows);
    }

    /// <summary>Removes the failure set for <paramref name="embedId"/>.</summary>
    public void ClearFailure(int embedId) => _failures.TryRemove(embedId, out _);

    /// <summary>
    /// Replaces the rows returned for <paramref name="embedId"/> with the given records,
    /// serialized to column/value dictionaries with the same web-defaults options the real client
    /// deserializes with. Record properties should be strings, as the OneSchema API returns all
    /// values as strings.
    /// </summary>
    public void SetRows<TRecord>(int embedId, params TRecord[] records)
        where TRecord : class
    {
        _rows[embedId] = records
            .Select(x => JsonSerializer.Deserialize<Dictionary<string, string?>>(
                JsonSerializer.Serialize(x, SerializerOptions), SerializerOptions)!)
            .ToArray();
    }

    /// <inheritdoc />
    public Task<ImportedRowsResponse> GetImportedRowsAsync(
        int embedId,
        int? startRow = null,
        int? count = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing(embedId);

        var rows = _rows.GetValueOrDefault(embedId) ?? [];
        var page = Page(rows, startRow, count);

        return Task.FromResult(new ImportedRowsResponse
        {
            TemplateKey = TemplateKey,
            WorkspaceId = 1,
            SheetId = embedId,
            SheetMetadata = new SheetMetadata { OriginalFileName = "fake.csv" },
            Columns = BuildColumns(rows),
            Count = page.Length,
            Records = page,
        });
    }

    /// <inheritdoc />
    public async Task<ImportedRowsResponse<TRecord>> GetImportedRowsAsync<TRecord>(
        int embedId,
        int? startRow = null,
        int? count = null,
        CancellationToken cancellationToken = default)
        where TRecord : class
    {
        var response = await GetImportedRowsAsync(embedId, startRow, count, cancellationToken);

        return new ImportedRowsResponse<TRecord>
        {
            TemplateKey = response.TemplateKey,
            WorkspaceId = response.WorkspaceId,
            SheetId = response.SheetId,
            SheetMetadata = response.SheetMetadata,
            Columns = response.Columns,
            Count = response.Count,
            Records = response.Records.Select(Deserialize<TRecord>).ToArray(),
        };
    }

    /// <inheritdoc />
    public IAsyncEnumerable<Dictionary<string, string?>> StreamImportedRowsAsync(
        int embedId,
        int pageSize = 1000,
        int startRow = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(startRow);
        return StreamCoreAsync(embedId, pageSize, startRow, static row => row, cancellationToken);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TRecord> StreamImportedRowsAsync<TRecord>(
        int embedId,
        int pageSize = 1000,
        int startRow = 0,
        CancellationToken cancellationToken = default)
        where TRecord : class
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(startRow);
        return StreamCoreAsync(embedId, pageSize, startRow, Deserialize<TRecord>, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>The embed given to <see cref="SetEmbed"/>, otherwise synthesized from the seeded rows:
    /// status <c>"imported"</c>, columns from the union of row keys with the key as the column name.</remarks>
    public Task<EmbedDetail> GetEmbedAsync(int embedId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing(embedId);
        return Task.FromResult(_embeds.GetValueOrDefault(embedId) ?? Synthesize(embedId));
    }

    /// <inheritdoc />
    /// <remarks>The embed given to <see cref="SetEmbed"/>, otherwise one synthesized as
    /// <see cref="GetEmbedAsync"/> does when rows are seeded for the id; <see langword="null"/> when
    /// neither is.</remarks>
    public Task<EmbedDetail?> FindEmbedAsync(int embedId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing(embedId);
        return Task.FromResult(
            _embeds.GetValueOrDefault(embedId) ?? (_rows.ContainsKey(embedId) ? Synthesize(embedId) : null));
    }

    private EmbedDetail Synthesize(int embedId)
    {
        var rows = _rows.GetValueOrDefault(embedId) ?? [];

        return new EmbedDetail
        {
            Id = embedId,
            TemplateKey = TemplateKey,
            Status = "imported",
            ImportedRowCount = rows.Length,
            Columns = rows.SelectMany(static x => x.Keys)
                .Distinct(StringComparer.Ordinal)
                .Select(static (key, index) => new EmbedColumn
                {
                    Id = index + 1,
                    Name = key,
                    TemplateColumnKey = key,
                })
                .ToArray(),
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// The returned URL is synthetic — download it via
    /// <see cref="StreamImportedFileRowsAsync(int, ImportedFileRowFilter, int, CancellationToken)"/>,
    /// which serves the seeded rows directly.
    /// </remarks>
    public Task<Uri> GetImportedFileUrlAsync(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfFailing(embedId);
        return Task.FromResult(new Uri($"https://fake.oneschema.test/embeds/{embedId}/imported-file.csv?row_filter={rowFilter}"));
    }

    /// <inheritdoc />
    /// <remarks>Serves the seeded rows; <paramref name="rowFilter"/> is ignored, as seeded rows carry no error state.</remarks>
    public IAsyncEnumerable<Dictionary<string, string?>> StreamImportedFileRowsAsync(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        int startRow = 0,
        CancellationToken cancellationToken = default)
        => StreamImportedRowsAsync(embedId, startRow: startRow, cancellationToken: cancellationToken);

    /// <inheritdoc />
    /// <remarks>Serves the seeded rows; <paramref name="rowFilter"/> is ignored, as seeded rows carry no error state.</remarks>
    public IAsyncEnumerable<TRecord> StreamImportedFileRowsAsync<TRecord>(
        int embedId,
        ImportedFileRowFilter rowFilter = ImportedFileRowFilter.All,
        int startRow = 0,
        CancellationToken cancellationToken = default)
        where TRecord : class
        => StreamImportedRowsAsync<TRecord>(embedId, startRow: startRow, cancellationToken: cancellationToken);

    private async IAsyncEnumerable<TRecord> StreamCoreAsync<TRecord>(
        int embedId,
        int pageSize,
        int startRow,
        Func<Dictionary<string, string?>, TRecord> recordSelector,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (true)
        {
            var response = await GetImportedRowsAsync(embedId, startRow, pageSize, cancellationToken);

            for (var i = 0; i < response.Records.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfFailing(embedId, rowsYielded: startRow + i);
                yield return recordSelector(response.Records[i]);
            }

            startRow += response.Records.Length;
            if (response.Records.Length < pageSize)
            {
                ThrowIfFailing(embedId, rowsYielded: startRow);
                yield break;
            }
        }
    }

    private void ThrowIfFailing(int embedId, int rowsYielded = 0)
    {
        if (_failures.TryGetValue(embedId, out var failure) && rowsYielded >= failure.AfterRows)
            throw failure.Exception;
    }

    private static Dictionary<string, string?>[] Page(
        Dictionary<string, string?>[] rows, int? startRow, int? count)
        => rows.Skip(startRow ?? 0).Take(count ?? rows.Length).ToArray();

    private static Column[] BuildColumns(Dictionary<string, string?>[] rows)
        => rows.SelectMany(static x => x.Keys)
            .Distinct(StringComparer.Ordinal)
            .Select(static key => new Column
            {
                SheetColumnName = key,
                TemplateColumnName = key,
                TemplateColumnKey = key,
            })
            .ToArray();

    private static TRecord Deserialize<TRecord>(Dictionary<string, string?> row)
        => JsonSerializer.Deserialize<TRecord>(
            JsonSerializer.Serialize(row, SerializerOptions), SerializerOptions)!;
}
