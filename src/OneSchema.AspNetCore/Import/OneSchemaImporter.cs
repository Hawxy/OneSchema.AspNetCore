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
using OneSchema.AspNetCore.Import.Handlers;

namespace OneSchema.AspNetCore.Import;

internal sealed class OneSchemaImporter(
    IEnumerable<IOneSchemaImportHandler> handlers,
    IOneSchemaApiClient client) : IOneSchemaImporter
{
    public bool SupportsTemplate(string templateKey)
        => handlers.Any(x => string.Equals(x.TemplateKey, templateKey, StringComparison.Ordinal));

    public Task<OneSchemaImportProgress> ImportAsync(
        string templateKey,
        int embedId,
        OneSchemaImportOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var matches = handlers
            .Where(x => string.Equals(x.TemplateKey, templateKey, StringComparison.Ordinal))
            .ToArray();

        var handler = matches switch
        {
            { Length: 1 } => matches[0],
            { Length: 0 } => throw new InvalidOperationException(
                $"No import handler is registered for template key '{templateKey}'. " +
                $"Register one with AddOneSchemaImportHandler<THandler>()."),
            _ => throw new InvalidOperationException(
                $"Multiple import handlers are registered for template key '{templateKey}': " +
                $"{string.Join(", ", matches.Select(x => x.GetType().Name))}."),
        };

        var context = new OneSchemaImportContext
        {
            Client = client,
            EmbedId = embedId,
            ResumeAfterRow = options?.ResumeAfterRow ?? 0,
            OnProgress = options?.OnProgress,
        };

        return handler.ImportAsync(context, cancellationToken);
    }
}
