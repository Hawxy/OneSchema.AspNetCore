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
/// Base class for import handlers. Owns the mechanical loop — streaming rows from the
/// OneSchema API, normalizing them via <see cref="PrepareRow"/>, buffering them into batches of
/// <see cref="BatchSize"/>, and reporting running totals — so implementations only decide how a
/// single batch is persisted.
/// <para>
/// No exceptions are caught: failures from the API client, <see cref="ProcessBatchAsync"/>, and
/// cancellation all propagate to the caller. <see cref="OneSchemaImportOptions.OnProgress"/>
/// fires only after a batch succeeds, so reported totals never include a failed batch, and its
/// <see cref="OneSchemaImportProgress.LastRowNumber"/> is where an interrupted import resumes.
/// </para>
/// <para>
/// Example — deduplicating against a database, with one transaction spanning the whole import:
/// <code>
/// public class ContactImportHandler(AppDbContext db) : OneSchemaImportHandler&lt;ContactRow&gt;
/// {
///     public override string TemplateKey => "contacts";
///
///     protected override ContactRow? PrepareRow(ContactRow row)
///         => string.IsNullOrWhiteSpace(row.Email) ? null : row;
///
///     public override async Task&lt;OneSchemaImportProgress&gt; ImportAsync(
///         OneSchemaImportContext context, CancellationToken cancellationToken = default)
///     {
///         await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
///         var progress = await base.ImportAsync(context, cancellationToken);
///         await transaction.CommitAsync(cancellationToken);
///         return progress;
///     }
///
///     protected override async Task&lt;OneSchemaImportBatchResult&gt; ProcessBatchAsync(
///         IReadOnlyList&lt;ContactRow&gt; batch, OneSchemaImportContext context, CancellationToken cancellationToken)
///     {
///         // dedupe, insert, save...
///     }
/// }
/// </code>
/// </para>
/// </summary>
/// <typeparam name="TRow">The row model rows are deserialized into, keyed by template column keys.</typeparam>
public abstract class OneSchemaImportHandler<TRow> : IOneSchemaImportHandler
    where TRow : class
{
    /// <inheritdoc />
    public abstract string TemplateKey { get; }

    /// <summary>
    /// Number of rows buffered per <see cref="ProcessBatchAsync"/> call. Defaults to 1000.
    /// </summary>
    protected virtual int BatchSize => 1000;

    /// <summary>
    /// Normalizes or filters a row before it is batched. Return <see langword="null"/> to skip the
    /// row; skipped rows count toward <see cref="OneSchemaImportProgress.Skipped"/>.
    /// The default implementation passes the row through unchanged.
    /// </summary>
    protected virtual TRow? PrepareRow(TRow row) => row;

    /// <summary>
    /// Persists a single batch of prepared rows and reports how many were imported, skipped and refused.
    /// The list instance is reused between batches — do not retain a reference to it.
    /// </summary>
    protected abstract Task<OneSchemaImportBatchResult> ProcessBatchAsync(
        IReadOnlyList<TRow> batch,
        OneSchemaImportContext context,
        CancellationToken cancellationToken);

    /// <summary>
    /// The row source for the import. Defaults to streaming the imported CSV file — a fixed
    /// three requests, regardless of row count. Override to page the imported-rows endpoint instead,
    /// e.g. when the presigned file host is unreachable from the importing environment. An override
    /// must start after <see cref="OneSchemaImportOptions.ResumeAfterRow"/>, or a resumed import
    /// processes its first rows twice:
    /// <code>
    /// protected override IAsyncEnumerable&lt;ContactRow&gt; StreamRowsAsync(
    ///     OneSchemaImportContext context, CancellationToken cancellationToken)
    ///     =&gt; context.Client.StreamImportedRowsAsync&lt;ContactRow&gt;(
    ///         context.EmbedId, BatchSize, context.Options.ResumeAfterRow, cancellationToken);
    /// </code>
    /// </summary>
    protected virtual IAsyncEnumerable<TRow> StreamRowsAsync(
        OneSchemaImportContext context,
        CancellationToken cancellationToken)
        => context.Client.StreamImportedFileRowsAsync<TRow>(
            context.EmbedId, startRow: context.Options.ResumeAfterRow, cancellationToken: cancellationToken);

    /// <summary>
    /// Runs the stream → prepare → batch → aggregate loop. Override to wrap the whole import in a
    /// unit of work (e.g. a database transaction) around the <see langword="base"/> call —
    /// per-batch writes remain visible inside the open transaction, and disposing it on an
    /// exception rolls the entire import back.
    /// </summary>
    public virtual async Task<OneSchemaImportProgress> ImportAsync(
        OneSchemaImportContext context,
        CancellationToken cancellationToken = default)
    {
        var imported = 0;
        var skipped = 0;
        var refused = 0;
        var lastRowNumber = context.Options.ResumeAfterRow;
        var batch = new List<TRow>(BatchSize);

        OneSchemaImportProgress Progress()
            => new() { Imported = imported, Skipped = skipped, Refused = refused, LastRowNumber = lastRowNumber };

        async Task FlushAsync()
        {
            if (batch.Count == 0)
                return;

            var result = await ProcessBatchAsync(batch, context, cancellationToken);
            imported += result.Imported;
            skipped += result.Skipped;
            refused += result.Refused;
            batch.Clear();

            if (context.Options.OnProgress is not null)
                await context.Options.OnProgress(Progress(), cancellationToken);
        }

        await foreach (var row in StreamRowsAsync(context, cancellationToken))
        {
            lastRowNumber++;
            var prepared = PrepareRow(row);
            if (prepared is null)
            {
                skipped++;
                continue;
            }

            batch.Add(prepared);
            if (batch.Count >= BatchSize)
                await FlushAsync();
        }

        await FlushAsync();

        return Progress();
    }
}
