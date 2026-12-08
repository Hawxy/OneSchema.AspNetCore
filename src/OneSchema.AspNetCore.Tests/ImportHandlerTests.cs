using Microsoft.Extensions.DependencyInjection;
using OneSchema.AspNetCore.Import;
using OneSchema.AspNetCore.Testing;
using OneSchema.AspNetCore.Tests.Infrastructure;
using OneSchemaSandbox.Handlers;

namespace OneSchema.AspNetCore.Tests;

[ClassDataSource<ImportAlbaFixture>(Shared = SharedType.PerTestSession)]
public class ImportHandlerTests(ImportAlbaFixture fixture)
{
    // The fixture host and store are shared across tests, so every test uses its own
    // embed id and email domain to stay isolated under parallel execution.

    [Test]
    public async Task Import_endpoint_imports_all_rows_across_batches()
    {
        // ContactImportHandler.BatchSize is 2, so five rows span three batches.
        fixture.FakeClient.SetRows(201,
            Contact("one@batch.test"),
            Contact("two@batch.test"),
            Contact("three@batch.test"),
            Contact("four@batch.test"),
            Contact("five@batch.test"));

        var result = await fixture.Host.Scenario(s =>
        {
            s.Post.Url("/imports/201?templateKey=contacts");
            s.StatusCodeShouldBe(200);
        });

        var progress = await result.ReadAsJsonAsync<OneSchemaImportProgress>();
        await Assert.That(progress!.Imported).IsEqualTo(5);
        await Assert.That(progress.Skipped).IsEqualTo(0);

        var store = fixture.Host.Services.GetRequiredService<InMemoryContactStore>();
        await Assert.That(store.Contacts.Select(x => x.Email!).Where(x => x.EndsWith("@batch.test")))
            .Count().IsEqualTo(5);
    }

    [Test]
    public async Task Rows_without_an_email_are_skipped_by_prepare_row()
    {
        fixture.FakeClient.SetRows(202,
            Contact("kept-one@prepare.test"),
            Contact(""),
            Contact("   "),
            Contact("kept-two@prepare.test"));

        var result = await fixture.Host.Scenario(s =>
        {
            s.Post.Url("/imports/202?templateKey=contacts");
            s.StatusCodeShouldBe(200);
        });

        var progress = await result.ReadAsJsonAsync<OneSchemaImportProgress>();
        await Assert.That(progress!.Imported).IsEqualTo(2);
        await Assert.That(progress.Skipped).IsEqualTo(2);
    }

    [Test]
    public async Task Duplicate_emails_are_skipped_across_batch_boundaries()
    {
        // The duplicates land in later batches than their originals, proving cross-batch dedup.
        fixture.FakeClient.SetRows(203,
            Contact("first@dedup.test"),
            Contact("second@dedup.test"),
            Contact("first@dedup.test"),
            Contact("third@dedup.test"),
            Contact("SECOND@DEDUP.TEST"));

        var result = await fixture.Host.Scenario(s =>
        {
            s.Post.Url("/imports/203?templateKey=contacts");
            s.StatusCodeShouldBe(200);
        });

        var progress = await result.ReadAsJsonAsync<OneSchemaImportProgress>();
        await Assert.That(progress!.Imported).IsEqualTo(3);
        await Assert.That(progress.Skipped).IsEqualTo(2);
    }

    [Test]
    public async Task Unknown_template_key_is_rejected()
    {
        await fixture.Host.Scenario(s =>
        {
            s.Post.Url("/imports/204?templateKey=unknown");
            s.StatusCodeShouldBe(400);
        });
    }

    [Test]
    public async Task Progress_callback_reports_running_totals_after_each_batch()
    {
        // Handlers are directly unit-testable: build the context by hand, no host involved.
        var fake = new FakeOneSchemaApiClient();
        fake.SetRows(1,
            Contact("a@unit.test"),
            Contact("b@unit.test"),
            Contact(""),
            Contact("c@unit.test"),
            Contact("a@unit.test"));

        var handler = new ContactImportHandler(new InMemoryContactStore());
        var snapshots = new List<(int Imported, int Skipped)>();

        var progress = await handler.ImportAsync(new OneSchemaImportContext
        {
            Client = fake,
            EmbedId = 1,
            Options = new() { OnProgress = (p, _) =>
            {
                snapshots.Add((p.Imported, p.Skipped));
                return Task.CompletedTask;
            } },
        });

        // Batches of 2: [a, b] then [c, a-duplicate]; the blank email is skipped between them.
        await Assert.That(snapshots).IsEquivalentTo([(2, 0), (3, 2)]);
        await Assert.That(progress.Imported).IsEqualTo(3);
        await Assert.That(progress.Skipped).IsEqualTo(2);
    }

    internal static Dictionary<string, string?> Contact(string email)
        => new() { ["first_name"] = "Test", ["email"] = email };
}
