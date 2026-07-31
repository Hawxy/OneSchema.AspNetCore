using OneSchema.AspNetCore.Api;
using OneSchema.AspNetCore.Validation;
using OneSchema.AspNetCore.Validation.Handlers;

namespace OneSchemaSandbox.Handlers;

/// <summary>
/// Validates contacts using the strongly-typed <see cref="ContactRow"/> model.
/// </summary>
public class ContactValidationHandler : BatchValidationHookHandler<ContactRow>
{
    protected override Task ValidateAsync(
        ValidationHookRequest<ContactRow> request,
        ValidationResultBuilder results,
        CancellationToken cancellationToken)
    {
        foreach (var row in request.Rows)
        {
            var values = row.Values;

            if (string.IsNullOrWhiteSpace(values.Email))
            {
                results.ForRow(row).Error("email", "Email is required.");
            }
            else if (!values.Email.Contains('@'))
            {
                results.ForRow(row).Warning("email", "Email appears invalid.")
                    .WithSuggestion("user@example.com");
            }

            if (string.IsNullOrWhiteSpace(values.FirstName))
            {
                results.ForRow(row).Error("first_name", "First name is required.");
            }

            if (string.IsNullOrWhiteSpace(values.LastName))
            {
                results.ForRow(row).Error("last_name", "Last name is required.");
            }
        }

        return Task.CompletedTask;
    }
}
