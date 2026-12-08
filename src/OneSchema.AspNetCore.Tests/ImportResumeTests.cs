using Microsoft.Extensions.DependencyInjection;
using OneSchema.AspNetCore.Import;
using OneSchema.AspNetCore.Import.Handlers;
using OneSchema.AspNetCore.Testing;
using OneSchema.AspNetCore.Tests.Infrastructure;

namespace OneSchema.AspNetCore.Tests;

[ClassDataSource<ImportAlbaFixture>(Shared = SharedType.PerTestSession)]
public class ImportResumeTests(ImportAlbaFixture fixture)
{
    private sealed class RecordingHandler : OneSchemaImportHandler<Dictionary<string, string?>>
    {
        public List<string> Seen { get; } = [];

        public override string TemplateKey => "things";

        protected override int BatchSize => 2;

        protected override Task<OneSchemaImportBatchResult> ProcessBatchAsync(
            IReadOnlyList<Dictionary<string, string?>> batch,
            OneSchemaImportContext context,
            CancellationToken cancellationToken)
        {
            Seen.AddRange(batch.Select(x => x["name"]!));
            var refused = batch.Count(x => x["name"] == "bad");
            return Task.FromResult(new OneSchemaImportBatchResult
            {
                Imported = batch.Count - refused,
                Skipped = 0,
                Refused = refused,
            });
        }
    }

    [Test]
    public async Task Refused_rows_are_totalled_across_batches()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Named("a", "bad", "bad", "b", "c"));

        var progress = await new RecordingHandler().ImportAsync(
            new OneSchemaImportContext { Client = fake, EmbedId = 1 });

        await Assert.That((progress.Imported, progress.Refused, progress.LastRowNumber)).IsEqualTo((3, 2, 5));
    }

    [Test]
    public async Task An_interrupted_import_resumes_after_its_last_reported_row()
    {
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1, Named("n1", "n2", "n3", "n4", "n5"));
        fake.SetFailure(1, new HttpRequestException("gone"), afterRows: 3);
        var handler = new RecordingHandler();
        var lastReported = 0;

        await Assert.That(async () => await handler.ImportAsync(new OneSchemaImportContext
        {
            Client = fake,
            EmbedId = 1,
            OnProgress = (p, _) =>
            {
                lastReported = p.LastRowNumber;
                return Task.CompletedTask;
            },
        })).Throws<HttpRequestException>();

        fake.ClearFailure(1);
        var progress = await handler.ImportAsync(new OneSchemaImportContext
        {
            Client = fake,
            EmbedId = 1,
            ResumeAfterRow = lastReported,
        });

        // The third row was read but its batch never completed, so the resumed run reads it again.
        await Assert.That(lastReported).IsEqualTo(2);
        await Assert.That(handler.Seen).IsEquivalentTo(["n1", "n2", "n3", "n4", "n5"]);
        await Assert.That((progress.Imported, progress.LastRowNumber)).IsEqualTo((3, 5));
    }

    [Test]
    public async Task The_importer_resumes_a_handler_from_its_options()
    {
        fixture.FakeClient.SetRows(301,
            Contact("one@resume.test"),
            Contact("two@resume.test"),
            Contact("three@resume.test"));

        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var importer = scope.ServiceProvider.GetRequiredService<IOneSchemaImporter>();

        var progress = await importer.ImportAsync(
            "contacts", 301, new OneSchemaImportOptions { ResumeAfterRow = 2 });

        await Assert.That((progress.Imported, progress.LastRowNumber)).IsEqualTo((1, 3));
    }

    private static Dictionary<string, string?>[] Named(params string[] names)
        => names.Select(x => new Dictionary<string, string?> { ["name"] = x }).ToArray();

    private static Dictionary<string, string?> Contact(string email)
        => new() { ["first_name"] = "Test", ["email"] = email };
}
