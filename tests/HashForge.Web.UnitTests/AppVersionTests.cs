using HashForge.Web.Services;

namespace HashForge.Web.UnitTests;

public sealed class AppVersionTests
{
    [Theory]
    [InlineData("0.1.13", "0.1.13")]
    [InlineData("0.1.13+fdedc17ffc45b5b0c0c9487ced2a0d08d6cdab07", "0.1.13")]
    [InlineData("", "0.0.0")]
    [InlineData(null, "0.0.0")]
    public void GIVEN_AppVersion_WHEN_TheBuildStampedIt_THEN_TheReleaseNumberAloneIsGiven(string? stamped, string expected)
    {
        Assert.Equal(expected, new AppVersion(stamped).Current);
    }

    [Fact]
    public void GIVEN_AppVersion_WHEN_ReadFromTheProgram_THEN_ItIsTheVersionWrittenInTheSource()
    {
        // Guards the link between Directory.Build.props and the API: without it every build says 1.0.0.
        var written = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(RepositoryRoot(), "Directory.Build.props")), "<Version>(.+)</Version>").Groups[1].Value;

        Assert.Equal(written, new AppVersion().Current);
    }

    // The tests folder has a Directory.Build.props of its own, so the solution file marks the right one.
    private static string RepositoryRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "HashForge.sln")))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException("The repository root was not found above the test output.");
    }
}
