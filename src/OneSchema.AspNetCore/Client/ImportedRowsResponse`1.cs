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
/// Imported rows response where each record is deserialized into <typeparamref name="TRecord"/>.
/// </summary>
/// <typeparam name="TRecord">
/// A class whose properties map to the Column Keys of the Template's columns.
/// Use <see cref="JsonPropertyNameAttribute"/> to control the mapping.
/// </typeparam>
public sealed class ImportedRowsResponse<TRecord> : ImportedRowsResponseBase where TRecord : class
{
    /// <summary>
    /// Array of imported records.
    /// </summary>
    [JsonPropertyName("records")]
    public required TRecord[] Records { get; set; }
}
