using OneSchema.AspNetCore.Import;
using OneSchema.AspNetCore.Import.Handlers;

namespace OneSchemaSandbox.Handlers;

/// <summary>
/// Demonstrates <see cref="OneSchemaImportHandler{TRow}"/>: streams the rows of a completed
/// "contacts" embed session in batches, skipping rows without an email via
/// <see cref="PrepareRow"/> and deduplicating by email against the store.
/// </summary>
public class ContactImportHandler(InMemoryContactStore store) : OneSchemaImportHandler<ContactRow>
{
    public override string TemplateKey => "contacts";

    // Deliberately tiny so a handful of sandbox rows spans multiple batches.
    protected override int BatchSize => 2;

    protected override ContactRow? PrepareRow(ContactRow row)
    {
        var email = row.Email?.Trim();
        if (string.IsNullOrEmpty(email))
            return null;

        row.Email = email;
        return row;
    }

    protected override Task<OneSchemaImportBatchResult> ProcessBatchAsync(
        IReadOnlyList<ContactRow> batch,
        OneSchemaImportContext context,
        CancellationToken cancellationToken)
    {
        var imported = 0;
        var skipped = 0;

        foreach (var contact in batch)
        {
            if (store.TryAdd(contact))
                imported++;
            else
                skipped++;
        }

        return Task.FromResult(new OneSchemaImportBatchResult { Imported = imported, Skipped = skipped });
    }
}
