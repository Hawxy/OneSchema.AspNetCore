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
namespace OneSchema.AspNetCore.Import.Handlers;

/// <summary>
/// Imports the rows of a completed embed session for a single template.
/// Implement via <see cref="OneSchemaImportHandler{TRow}"/> and register with
/// <see cref="OneSchemaImportExtensions.AddOneSchemaImportHandler{THandler}"/>.
/// </summary>
public interface IOneSchemaImportHandler
{
    /// <summary>
    /// The template key this handler imports. Matched ordinally by <see cref="IOneSchemaImporter"/>.
    /// </summary>
    string TemplateKey { get; }

    /// <summary>
    /// Imports every row of the embed session described by <paramref name="context"/>.
    /// </summary>
    Task<OneSchemaImportProgress> ImportAsync(
        OneSchemaImportContext context,
        CancellationToken cancellationToken = default);
}
