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
/// Running totals for an import. Reported to <see cref="OneSchemaImportContext.OnBatchCompleted"/>
/// after each completed batch, and returned as the final result of the import.
/// </summary>
public sealed class OneSchemaImportProgress
{
    /// <summary>
    /// Total number of rows imported so far.
    /// </summary>
    public required int Imported { get; init; }

    /// <summary>
    /// Total number of rows skipped so far.
    /// </summary>
    public required int Skipped { get; init; }
}
