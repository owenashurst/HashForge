using System.Text.RegularExpressions;

namespace HashForge.Web.UnitTests;

/// <summary>
/// The reconnect dialog ships with Blazor's template colours, which are a white box whatever the theme.
/// These tests keep it on the site's own theme variables so it is readable in dark and light mode.
/// </summary>
public sealed partial class ReconnectModalStyleTests
{
    private static readonly string Modal = ReadStyles("ReconnectModal.razor.css");
    private static readonly string Theme = ReadStyles("app.css");
    private static readonly string Script = ReadStyles("ReconnectModal.razor.js");
    private static readonly string App = ReadStyles("App.razor");
    private static readonly string Notice = ReadStyles("ReconnectModal.razor");

    [Theory]
    [InlineData("background-color", "var(--surface-raised)")]
    [InlineData("color", "var(--text)")]
    [InlineData("border", "1px solid var(--border-strong)")]
    public void GIVEN_ReconnectModal_WHEN_Styled_THEN_DialogTakesItsColoursFromTheTheme(string property, string value)
    {
        var dialog = Rule("#components-reconnect-modal");

        Assert.Contains($"    {property}: {value};", dialog, StringComparison.Ordinal);
    }

    [Fact]
    public void GIVEN_ReconnectModal_WHEN_Styled_THEN_NoColourIsFixed()
    {
        Assert.Empty(FixedColour().Matches(Modal).Select(match => match.Value));
    }

    [Fact]
    public void GIVEN_ReconnectModal_WHEN_Styled_THEN_ItIsANoticeAtTheFootOfTheScreenAndNotABoxOverThePage()
    {
        var notice = Rule("#components-reconnect-modal");

        Assert.Contains("    position: fixed;", notice, StringComparison.Ordinal);
        Assert.Contains("    inset: auto 0 1rem 0;", notice, StringComparison.Ordinal);
        Assert.DoesNotContain("::backdrop", Modal, StringComparison.Ordinal);
    }

    [Fact]
    public void GIVEN_ReconnectModal_WHEN_Opened_THEN_ItWaitsAMomentSoAQuickReconnectShowsNothing()
    {
        Assert.Contains("0.6s both;", Rule("#components-reconnect-modal[open]"), StringComparison.Ordinal);
    }

    [Fact]
    public void GIVEN_ReconnectScript_WHEN_ItShowsTheNotice_THEN_ThePageBehindStaysUsable()
    {
        Assert.Contains("notice.show();", Script, StringComparison.Ordinal);
        Assert.DoesNotContain("showModal", Script, StringComparison.Ordinal);
    }

    [Fact]
    public void GIVEN_App_WHEN_BlazorIsNotStartedByItsOwnScript_THEN_TheReconnectScriptStartsIt()
    {
        // The two go together: with only the first, no page would ever become interactive.
        Assert.Contains("autostart=\"false\"", App, StringComparison.Ordinal);
        Assert.Single(StartCall().Matches(Script));
    }

    [Fact]
    public void GIVEN_ReconnectScript_WHEN_BlazorIsStarted_THEN_ItIsGivenTheSitesOwnWayOfReconnecting()
    {
        // Blazor's own cannot try more often than once a second, which is what kept a returning phone waiting.
        Assert.Contains("reconnectionHandler: {", Script, StringComparison.Ordinal);
        Assert.Contains("onConnectionDown(", Script, StringComparison.Ordinal);
        Assert.Contains("onConnectionUp()", Script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("components-reconnect-modal")]
    [InlineData("components-resume-button")]
    public void GIVEN_ReconnectScript_WHEN_ItLooksUpAnElement_THEN_TheNoticeHasIt(string id)
    {
        // A missing element would stop the script before it starts Blazor, leaving every page lifeless.
        Assert.Contains($"getElementById(\"{id}\")", Script, StringComparison.Ordinal);
        Assert.Contains($"id=\"{id}\"", Notice, StringComparison.Ordinal);
    }

    [Fact]
    public void GIVEN_ReconnectScript_WHEN_ItLooksUpElements_THEN_ItAsksOnlyForThoseTheNoticeHas()
    {
        Assert.All(ElementLookup().Matches(Script), lookup => Assert.Contains($"id=\"{lookup.Groups[1].Value}\"", Notice, StringComparison.Ordinal));
    }

    [Fact]
    public void GIVEN_ReconnectModal_WHEN_Styled_THEN_EveryColourVariableItUsesIsDefinedForDarkAndLight()
    {
        var used = VariableUse().Matches(Modal)
            .Select(match => match.Groups[1].Value)
            .Where(name => !name.StartsWith("--radius", StringComparison.Ordinal))
            .Distinct()
            .ToList();

        Assert.NotEmpty(used);
        Assert.All(used, name => Assert.Equal(2, VariableDefinition(name).Count(Theme)));
    }

    [Fact]
    public void GIVEN_ReconnectModal_WHEN_Styled_THEN_DialogItselfShowsNoFocusRing()
    {
        Assert.Contains("    outline: none;", Rule("#components-reconnect-modal"), StringComparison.Ordinal);
    }

    [Fact]
    public void GIVEN_ReconnectModal_WHEN_Styled_THEN_ButtonsKeepTheSiteWideButtonStyle()
    {
        Assert.DoesNotContain("#components-reconnect-modal button", Modal, StringComparison.Ordinal);
    }

    private static string ReadStyles(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Styles", fileName)).ReplaceLineEndings("\n");

    /// <summary>The whole rule, selector to closing brace, whose selector is exactly this.</summary>
    private static string Rule(string selector)
    {
        var start = Modal.IndexOf(selector + " {", StringComparison.Ordinal);
        Assert.True(start >= 0, $"No rule for {selector}");
        return Modal[start..(Modal.IndexOf('}', start) + 1)];
    }

    private static Regex VariableDefinition(string name) =>
        new($@"^\s*{Regex.Escape(name)}\s*:", RegexOptions.Multiline | RegexOptions.CultureInvariant);

    [GeneratedRegex(@"#[0-9a-fA-F]{3,8}\b|\brgba?\(|\bhsla?\(|:\s*(white|black)\b", RegexOptions.CultureInvariant)]
    private static partial Regex FixedColour();

    [GeneratedRegex(@"getElementById\(""([^""]+)""\)", RegexOptions.CultureInvariant)]
    private static partial Regex ElementLookup();

    [GeneratedRegex(@"\bBlazor\.start\(", RegexOptions.CultureInvariant)]
    private static partial Regex StartCall();

    [GeneratedRegex(@"var\((--[a-z-]+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex VariableUse();
}
