using System.Net;
using System.Text.Json;
using OneSchema.AspNetCore.Api;
using OneSchema.AspNetCore.Tests.Infrastructure;
using OneSchema.AspNetCore.Validation;
using OneSchemaSandbox.Handlers;

namespace OneSchema.AspNetCore.Tests;

[ClassDataSource<AlbaFixture>(Shared = SharedType.PerTestSession)]
public class HookRequestTests(AlbaFixture albaBootstrap) : AlbaTestBase(albaBootstrap)
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private const string TwoColumns =
        """
        [{"sheet_column_name":"A","template_column_name":"A","template_column_key":"col_a"},
         {"sheet_column_name":"B","template_column_name":"B","template_column_key":"col_b"}]
        """;

    private const string CustomColumn =
        """[{"sheet_column_name":"A","template_column_name":"Tier","template_column_key":"tier","is_custom":true}]""";

    [Test]
    public async Task Error_for_all_rows_lands_on_the_first_mapped_column()
    {
        var results = new ValidationResultBuilder();

        results.ErrorForAllRows(Request(TwoColumns), "You may not import.");

        var items = results.Build();
        await Assert.That(items.Select(x => (x.RowId, x.Column, x.Severity, x.Message)))
            .IsEquivalentTo([(1, "col_a", "error", "You may not import."), (2, "col_a", "error", "You may not import.")]);
        await Assert.That(items.All(x => x.ColumnIndex is null)).IsTrue();
    }

    [Test]
    public async Task Error_for_all_rows_gives_a_custom_first_column_its_index()
    {
        var results = new ValidationResultBuilder();

        results.ErrorForAllRows(Request(CustomColumn), "No.");

        await Assert.That(results.Build().All(x => x.ColumnIndex == 0)).IsTrue();
    }

    [Test]
    public async Task Error_for_all_rows_uses_a_given_column_for_typed_rows()
    {
        var request = JsonSerializer.Deserialize<ValidationHookRequest<ProductRow>>(RequestJson("[]"), Web)!;
        var results = new ValidationResultBuilder();

        results.ErrorForAllRows(request, "No.", column: "sku");

        await Assert.That(results.Build().Select(x => (x.RowId, x.Column))).IsEquivalentTo([(1, "sku"), (2, "sku")]);
    }

    [Test]
    public async Task Error_for_all_rows_needs_a_column()
    {
        var results = new ValidationResultBuilder();

        await Assert.That(() => results.ErrorForAllRows(Request("[]"), "No."))
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_null_cell_deserializes_and_reads_as_no_value()
    {
        var request = Request("[]");

        await Assert.That(request.Rows[1].Values["sku"]).IsNull();
    }

    [Test]
    public async Task A_validated_request_exposes_the_tokens_user_and_claims()
    {
        var request = Request("[]");
        var token = TestConstants.ValidContext.GenerateEmbedToken(
            "user-7", new Dictionary<string, object> { ["org-id"] = "org-3" });
        request.Identity = (await TestConstants.ValidContext.ValidateTokenAsync(token)).ClaimsIdentity;

        await Assert.That(request.UserId).IsEqualTo("user-7");
        await Assert.That(request.FindClaim("org-id")).IsEqualTo("org-3");
        await Assert.That(request.FindClaim("absent")).IsNull();
    }

    [Test]
    public async Task An_unvalidated_request_has_no_user()
    {
        await Assert.That(Request("[]").UserId).IsNull();
    }

    [Test]
    public async Task Jwt_validation_on_a_route_group_guards_the_hooks_inside_it()
    {
        var row = new Dictionary<string, string> { ["sku"] = "ABC-001", ["name"] = "Widget", ["price"] = "9.99" };

        await Host.Scenario(s =>
        {
            s.Post.RawJson(new ValidationHookRequestBuilder().AddRow(1, row).BuildJson())
                .ToUrl("/secured-webhooks/validate-products");
            s.StatusCodeShouldBe(HttpStatusCode.Unauthorized);
        });
        await Host.Scenario(s =>
        {
            s.Post.RawJson(new ValidationHookRequestBuilder().AddRow(1, row).WithJwt(TestConstants.GenerateValidJwt()).BuildJson())
                .ToUrl("/secured-webhooks/validate-products");
            s.StatusCodeShouldBe(HttpStatusCode.OK);
        });
    }

    private static ValidationHookRequest Request(string columnsJson)
        => JsonSerializer.Deserialize<ValidationHookRequest>(RequestJson(columnsJson), Web)!;

    private static string RequestJson(string columnsJson) =>
        """
        {"rows":[{"row_id":1,"values":{"sku":"A-1"}},{"row_id":2,"values":{"sku":null}}],
         "columns":COLUMNS,"template_key":"products","hook_id":1,"hook_name":"h","workspace_id":1,
         "sheet_id":1,"sheet_metadata":{"original_file_name":"p.csv"},"embed_user_jwt":"","request_id":"r"}
        """.Replace("COLUMNS", columnsJson);
}
