namespace HashForge.Web.Api;

/// <summary>Which HashForge release answered, so an app can tell its user when theirs is out of date.</summary>
public sealed record VersionInfo(string Version);
