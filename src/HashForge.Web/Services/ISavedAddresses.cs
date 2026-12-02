namespace HashForge.Web.Services;

/// <summary>
/// The addresses a visitor has looked up on each pool, remembered in their own browser so they do not
/// have to be entered again. The pool keeps none of this.
/// </summary>
public interface ISavedAddresses
{
    /// <summary>The addresses saved for a pool, most recently added first.</summary>
    Task<IReadOnlyList<string>> GetAsync(string pool);

    Task SaveAsync(string pool, string address);

    /// <summary>Removes one address and returns those that remain.</summary>
    Task<IReadOnlyList<string>> RemoveAsync(string pool, string address);
}
