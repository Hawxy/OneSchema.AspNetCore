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
/// Dispatches imports to the registered <see cref="Handlers.IOneSchemaImportHandler"/> whose
/// template key matches. Registered by
/// <see cref="OneSchemaImportExtensions.AddOneSchemaImportHandler{THandler}"/>.
/// </summary>
public interface IOneSchemaImporter
{
    /// <summary>
    /// Whether a handler is registered for <paramref name="templateKey"/> (ordinal match).
    /// </summary>
    bool SupportsTemplate(string templateKey);

    /// <summary>
    /// Imports every row of the given embed session using the handler registered for
    /// <paramref name="templateKey"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// No handler — or more than one — is registered for <paramref name="templateKey"/>.
    /// Guard with <see cref="SupportsTemplate"/>.
    /// </exception>
    Task<OneSchemaImportProgress> ImportAsync(
        string templateKey,
        int embedId,
        OneSchemaImportProgressCallback? onBatchCompleted = null,
        CancellationToken cancellationToken = default);
}
