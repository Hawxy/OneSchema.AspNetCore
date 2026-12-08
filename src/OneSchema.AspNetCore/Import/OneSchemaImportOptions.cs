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
/// How <see cref="IOneSchemaImporter.ImportAsync"/> runs one import.
/// </summary>
public sealed class OneSchemaImportOptions
{
    /// <summary>
    /// The <see cref="OneSchemaImportProgress.LastRowNumber"/> an earlier, interrupted run of this
    /// import reported, so this run starts at the row after it. Zero imports from the first row.
    /// </summary>
    public int ResumeAfterRow { get; init; }

    /// <summary>
    /// Called with running totals after each completed batch. Persist
    /// <see cref="OneSchemaImportProgress.LastRowNumber"/> here to make the import resumable.
    /// </summary>
    public OneSchemaImportProgressCallback? OnProgress { get; init; }
}
