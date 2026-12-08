using System.Security.Claims;
using OneSchema.AspNetCore;
using OneSchema.AspNetCore.Authentication;
using OneSchema.AspNetCore.Client;
using OneSchema.AspNetCore.Import;
using OneSchema.AspNetCore.Validation;
using OneSchemaSandbox.Handlers;

var builder = WebApplication.CreateBuilder(args);

// Register handlers
builder.Services.AddValidationHookHandler<ContactValidationHandler, ContactRow>();
builder.Services.AddValidationHookHandler<ProductUniquenessHandler, ProductRow>();
builder.Services.AddValidationHookHandler<ContactEmailExistsHandler, ContactRow>();

// Register import handlers
builder.Services.AddSingleton<InMemoryContactStore>();
builder.Services.AddOneSchemaImportHandler<ContactImportHandler>();

// Configure optional JWT validation
builder.Services.AddOneSchemaJwtValidation(opts =>
{
    opts.ClientId = builder.Configuration["OneSchema:ClientId"] ?? "test-client-id";
    opts.ClientSecret = builder.Configuration["OneSchema:ClientSecret"] ?? "super-secret-key-that-is-long-enough-for-hmac";
});

// Configure the OneSchema API client
builder.Services.AddOneSchemaApiClient(opts =>
{
    opts.ApiKey = builder.Configuration["OneSchema:ApiKey"] ?? "test-api-key";
});

var app = builder.Build();

// Map validation hook endpoints
app.MapValidationHook<ContactValidationHandler, ContactRow>("/webhooks/validate-contacts")
    .RequireOneSchemaJwtValidation();

app.MapValidationHook<ProductUniquenessHandler, ProductRow>("/webhooks/validate-products");

app.MapValidationHook<ContactEmailExistsHandler, ContactRow>("/webhooks/validate-contacts-exists");

// JWT validation applied to a whole route group
var securedHooks = app.MapGroup("/secured-webhooks").RequireOneSchemaJwtValidation();
securedHooks.MapValidationHook<ProductUniquenessHandler, ProductRow>("/validate-products");

app.MapOneSchemaEmbedToken("/validation/jwt", httpContext => new OneSchemaEmbedTokenRequest
{
    UserId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "sandbox-user",
    AdditionalClaims = new Dictionary<string, object>
    {
        ["org-id"] = httpContext.User.FindFirstValue("org-id") ?? "sandbox-org",
    },
});

app.MapGet("/imports/{embedId:int}/rows",
    (int embedId, IOneSchemaApiClient client, CancellationToken cancellationToken) =>
        client.GetImportedRowsAsync<ContactRow>(embedId, cancellationToken: cancellationToken));

app.MapPost("/imports/{embedId:int}",
    async (int embedId, string templateKey, IOneSchemaImporter importer, CancellationToken cancellationToken) =>
    {
        if (!importer.SupportsTemplate(templateKey))
            return Results.BadRequest($"Unknown template key '{templateKey}'.");

        var progress = await importer.ImportAsync(templateKey, embedId, cancellationToken: cancellationToken);
        return Results.Ok(progress);
    })
    .RequireOneSchemaConfigured();

app.Run();

// Required for Alba / WebApplicationFactory test access
public partial class Program;
