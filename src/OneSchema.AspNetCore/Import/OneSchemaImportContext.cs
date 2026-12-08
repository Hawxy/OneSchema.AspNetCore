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
using OneSchema.AspNetCore.Client;

namespace OneSchema.AspNetCore.Import;

/// <summary>
/// Everything a handler needs to run a single import. Built by <see cref="IOneSchemaImporter"/>,
/// but directly constructible so handlers can be unit tested without the dispatcher.
/// </summary>
public sealed class OneSchemaImportContext
{
    /// <summary>The API client used to read the embed session's rows.</summary>
    public required IOneSchemaApiClient Client { get; init; }

    /// <summary>The id of the embed session being imported.</summary>
    public required int EmbedId { get; init; }

    /// <summary>
    /// The number of the last row an earlier run of this import completed, so this run starts at
    /// the row after it. Zero imports from the first row. Rows are numbered from 1 in the order
    /// OneSchema returns them.
    /// </summary>
    public int ResumeAfterRow { get; init; }

    /// <summary>
    /// Called with running totals after each completed batch.
    /// </summary>
    public OneSchemaImportProgressCallback? OnProgress { get; init; }
}
