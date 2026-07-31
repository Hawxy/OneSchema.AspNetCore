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
using System.Text.Json;
using System.Text.Json.Serialization;
using OneSchema.AspNetCore.Api;

namespace OneSchema.AspNetCore.Client;

/// <summary>
/// Base class containing the shared envelope of an imported rows response.
/// </summary>
public abstract class ImportedRowsResponseBase
{
    /// <summary>
    /// The Template Key of the Template applied to the imported Sheet.
    /// </summary>
    [JsonPropertyName("template_key")]
    public required string TemplateKey { get; set; }

    /// <summary>
    /// The id of the Workspace the imported Sheet belongs to.
    /// </summary>
    [JsonPropertyName("workspace_id")]
    public required int WorkspaceId { get; set; }

    /// <summary>
    /// A JSON Object containing any custom metadata associated with the Workspace.
    /// </summary>
    [JsonPropertyName("workspace_metadata")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorkspaceMetadata? WorkspaceMetadata { get; set; }

    /// <summary>
    /// The id of the imported Sheet.
    /// </summary>
    [JsonPropertyName("sheet_id")]
    public required int SheetId { get; set; }

    /// <summary>
    /// A JSON Object containing any custom metadata associated with the Sheet at time of import.
    /// </summary>
    [JsonPropertyName("sheet_metadata")]
    public required SheetMetadata SheetMetadata { get; set; }

    /// <summary>
    /// Information about the columns included in the imported data.
    /// </summary>
    [JsonPropertyName("columns")]
    public required Column[] Columns { get; set; }

    /// <summary>
    /// Number of records contained in this response.
    /// </summary>
    [JsonPropertyName("count")]
    public required int Count { get; set; }

    /// <summary>
    /// Records that contain one or more errors. Left untyped as the shape is undocumented.
    /// </summary>
    [JsonPropertyName("error_records")]
    public JsonElement? ErrorRecords { get; set; }
}

/// <summary>
/// Imported rows response with untyped records.
/// </summary>
public sealed class ImportedRowsResponse : ImportedRowsResponseBase
{
    /// <summary>
    /// Array of imported records. Each record's keys are the Column Keys of the Template's columns.
    /// </summary>
    [JsonPropertyName("records")]
    public required Dictionary<string, string?>[] Records { get; set; }
}
