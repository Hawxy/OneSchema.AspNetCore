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
namespace OneSchema.AspNetCore.Import;

/// <summary>
/// The outcome of processing a single batch, returned by
/// <see cref="Handlers.OneSchemaImportHandler{TRow}.ProcessBatchAsync"/>.
/// </summary>
public sealed class OneSchemaImportBatchResult
{
    /// <summary>
    /// Number of rows in the batch that were imported.
    /// </summary>
    public required int Imported { get; init; }

    /// <summary>
    /// Number of rows in the batch that were skipped (e.g. duplicates).
    /// </summary>
    public required int Skipped { get; init; }

    /// <summary>
    /// Number of rows in the batch that were refused, such as rows that failed a business rule.
    /// </summary>
    public int Refused { get; init; }
}
