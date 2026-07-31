using System.Collections.Concurrent;

namespace OneSchemaSandbox.Handlers;

/// <summary>
/// Stand-in for a database: stores imported contacts keyed by email, case-insensitively.
/// </summary>
public class InMemoryContactStore
{
    private readonly ConcurrentDictionary<string, ContactRow> _contactsByEmail =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<ContactRow> Contacts => _contactsByEmail.Values.ToArray();

    /// <summary>
    /// Adds the contact if its email isn't taken yet. Returns false for duplicates.
    /// </summary>
    public bool TryAdd(ContactRow contact) => _contactsByEmail.TryAdd(contact.Email!, contact);

    public void Clear() => _contactsByEmail.Clear();
}
