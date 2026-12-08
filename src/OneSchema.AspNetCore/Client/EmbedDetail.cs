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
using System.Text.Json.Serialization;

namespace OneSchema.AspNetCore.Client;

/// <summary>
/// Details of an embed session, as returned by the get-embed endpoint.
/// </summary>
public sealed class EmbedDetail
{
    /// <summary>The id of the embed session.</summary>
    [JsonPropertyName("id")]
    public required int Id { get; set; }

    /// <summary>The Template Key of the Template used by the embed session.</summary>
    [JsonPropertyName("template_key")]
    public required string TemplateKey { get; set; }

    /// <summary>The embed session's status, e.g. <c>"imported"</c>.</summary>
    [JsonPropertyName("status")]
    public required string Status { get; set; }

    /// <summary>Total rows imported. Only present once <see cref="Status"/> is <c>"imported"</c>.</summary>
    [JsonPropertyName("imported_row_count")]
    public int? ImportedRowCount { get; set; }

    /// <summary>
    /// The embed token the session was opened with, or <see langword="null"/> when it was opened
    /// without one. Its signature and claims identify who opened the session; see
    /// <see cref="Authentication.OneSchemaEmbedVerifier"/>.
    /// </summary>
    [JsonPropertyName("user_jwt")]
    public string? UserJwt { get; set; }

    /// <summary>Whether the session has finished importing (<see cref="Status"/> is <c>"imported"</c>).</summary>
    [JsonIgnore]
    public bool IsImported => string.Equals(Status, "imported", StringComparison.Ordinal);

    /// <summary>The columns of the embed session.</summary>
    [JsonPropertyName("columns")]
    public EmbedColumn[]? Columns { get; set; }
}

/// <summary>
/// A column of an embed session.
/// </summary>
public sealed class EmbedColumn
{
    /// <summary>The id of the column.</summary>
    [JsonPropertyName("id")]
    public required int Id { get; set; }

    /// <summary>The name of the column in the uploaded sheet.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; set; }

    /// <summary>The key of the template column this column is mapped to.</summary>
    [JsonPropertyName("template_column_key")]
    public required string TemplateColumnKey { get; set; }

    /// <summary>Whether this is a custom column (not part of the original template).</summary>
    [JsonPropertyName("is_custom")]
    public bool IsCustom { get; set; }
}
