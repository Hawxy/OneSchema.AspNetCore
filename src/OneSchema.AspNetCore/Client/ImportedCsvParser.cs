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
using System.Runtime.CompilerServices;
using nietras.SeparatedValues;

namespace OneSchema.AspNetCore.Client;

/// <summary>
/// Streams the CSV file behind an embed's imported-file URL, backed by
/// <a href="https://github.com/nietras/Sep">Sep</a>. The first record is the header; each header
/// is renamed via <c>headerMap</c> when a mapping exists (the file uses template column display
/// names, while rows are keyed by template column keys). Every subsequent record is yielded as a
/// column/value dictionary. Empty cells and missing trailing fields are returned as
/// <see langword="null"/>, matching how the imported-rows endpoint represents blank values.
/// Blank lines are skipped, and so are the first <c>skipRows</c> rows.
/// </summary>
internal static class ImportedCsvParser
{
    public static async IAsyncEnumerable<Dictionary<string, string?>> ParseAsync(
        Stream stream,
        IReadOnlyDictionary<string, string>? headerMap = null,
        int skipRows = 0,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // StreamReader defaults detect and strip a UTF-8 BOM.
        using var textReader = new StreamReader(stream);

        // Fixed comma (no separator sniffing), unescaped values, and no column-count enforcement —
        // rows shorter than the header pad with nulls below.
        using var reader = await Sep
            .Reader(static o => o with { Sep = new Sep(','), Unescape = true, DisableColCountCheck = true })
            .FromAsync(textReader, cancellationToken);

        var headers = reader.Header.ColNames.ToArray();
        if (headerMap is not null)
        {
            for (var i = 0; i < headers.Length; i++)
            {
                if (headerMap.TryGetValue(headers[i], out var mapped))
                    headers[i] = mapped;
            }
        }

        await foreach (var row in reader)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A blank line parses as a single empty column, and is not a row.
            if (row.ColCount == 1 && row[0].Span.IsEmpty)
                continue;

            if (skipRows > 0)
            {
                skipRows--;
                continue;
            }

            yield return ToRow(row, headers);
        }
    }

    private static Dictionary<string, string?> ToRow(SepReader.Row row, string[] headers)
    {
        var result = new Dictionary<string, string?>(headers.Length);
        for (var i = 0; i < headers.Length; i++)
        {
            var value = i < row.ColCount ? row[i].ToString() : string.Empty;
            result[headers[i]] = value.Length == 0 ? null : value;
        }

        return result;
    }
}
