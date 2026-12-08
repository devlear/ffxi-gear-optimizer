namespace FFXIGearOptimizer.Core.Data.UserData;

/// <summary>
/// Saved user data (characters, settings, profiles) as named plain-JSON documents.
/// Keys: <c>characters</c>, <c>active-character</c>, <c>settings</c>, <c>profiles/&lt;name&gt;</c>.
/// </summary>
public interface IUserDataStore
{
    /// <summary>The document for <paramref name="key"/>, or null when none is stored.</summary>
    Task<string?> GetAsync(string key, CancellationToken ct = default);

    /// <summary>Stores the document. Throws <see cref="UserDataStoreException"/> on IO or quota failure.</summary>
    Task SetAsync(string key, string json, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);

    /// <summary>Every stored key that starts with <paramref name="prefix"/> (ordinal).</summary>
    Task<IReadOnlyList<string>> ListKeysAsync(string prefix, CancellationToken ct = default);
}
