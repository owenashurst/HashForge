namespace HashForge.Web.Services;

/// <summary>Which HashForge release is running.</summary>
public interface IAppVersion
{
    /// <summary>The release number alone, such as <c>0.1.12</c>.</summary>
    string Current { get; }
}
