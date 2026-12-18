using MDEdit.Editing;

namespace MDEdit.Tests;

public class DefaultAppsGateTests
{
    // Verbatim from an installed machine's HKCU\Software\Classes\MDEdit.Document\shell\open\command.
    private const string ClickOnceCommand =
        "rundll32.exe dfshim.dll, ShOpenVerbExtension {60e9e955-74c1-4102-b6c6-3c6e1afe106a} %1";

    [Fact]
    public void ClickOnceCommand_IsUpdateProof()
        => Assert.True(DefaultAppsGate.IsUpdateProofCommand(ClickOnceCommand));

    // What the removed FileAssociationService wrote: a version-specific exe path that goes stale
    // on the next update. MDEdit must never advertise itself on top of one.
    [Fact]
    public void VersionSpecificExePath_IsNotUpdateProof()
        => Assert.False(DefaultAppsGate.IsUpdateProofCommand(
            "\"C:\\Users\\u\\AppData\\Local\\Apps\\2.0\\AB\\CD\\mded..tion_0000_0001.0000_abcd\\MDEdit.exe\" \"%1\""));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rundll32.exe dfshim.dll, ShOpenVerbApplication https://example.com/x.application")]
    public void MissingOrOtherCommand_IsNotUpdateProof(string? command)
        => Assert.False(DefaultAppsGate.IsUpdateProofCommand(command));

    // ---- Self-repair: ClickOnce skips the association when the extension already exists ----

    [Fact]
    public void OpenCommand_MatchesClickOncesFormat_AndIsUpdateProof()
    {
        var command = DefaultAppsGate.OpenCommand(new Guid("60e9e955-74c1-4102-b6c6-3c6e1afe106a"));
        Assert.Equal(ClickOnceCommand, command);
        Assert.True(DefaultAppsGate.IsUpdateProofCommand(command));
    }

    // CurrentBind as ClickOnce stored it on an installed machine — the .NET Framework shape of
    // UpdatedApplicationFullName. Expected AppId/URL are the values ClickOnce wrote beside its own ProgID.
    private const string FullName =
        "https://cowwarrior.github.io/MDEdit/MDEdit.application#MDEdit.application, Version=1.2.0.118, " +
        "Culture=neutral, PublicKeyToken=c672f1c331a45dc5, processorArchitecture=msil";
    private const string AppId =
        "MDEdit.application, Culture=neutral, PublicKeyToken=c672f1c331a45dc5, processorArchitecture=msil";
    private const string Url = "https://cowwarrior.github.io/MDEdit/MDEdit.application";

    [Fact]
    public void DeploymentIdentity_FromFullName_DropsVersion_AndTakesUrlPrefix()
    {
        Assert.True(DefaultAppsGate.TryGetDeploymentIdentity(FullName, null, out var appId, out var url));
        Assert.Equal(AppId, appId);
        Assert.Equal(Url, url);
    }

    [Fact]
    public void DeploymentIdentity_PrefersUpdateLocation_AndAcceptsANameWithoutUrl()
    {
        var bare = FullName[(FullName.IndexOf('#') + 1)..];
        Assert.True(DefaultAppsGate.TryGetDeploymentIdentity(bare, Url, out var appId, out var url));
        Assert.Equal(AppId, appId);
        Assert.Equal(Url, url);
    }

    [Theory]
    [InlineData(null, Url)]
    [InlineData("", Url)]
    // Bare name with no URL anywhere: nothing for dfshim to find the deployment by.
    [InlineData("MDEdit.application, Version=1.0.0.0, PublicKeyToken=c672f1c331a45dc5", null)]
    // Not a ClickOnce deployment name.
    [InlineData("MDEdit.exe, Version=1.0.0.0, PublicKeyToken=c672f1c331a45dc5", Url)]
    // No public key token: an unsigned identity ClickOnce would never produce.
    [InlineData("MDEdit.application, Version=1.0.0.0, Culture=neutral", Url)]
    [InlineData("MDEdit.application, PublicKeyToken=c672f1c331a45dc5", "file:///C:/x/MDEdit.application")]
    public void DeploymentIdentity_AnythingUnrecognized_RepairsNothing(string? fullName, string? location)
        => Assert.False(DefaultAppsGate.TryGetDeploymentIdentity(fullName, location, out _, out _));

    [Fact]
    public void ShouldPrompt_OnlyWhenRegisteredAndNeverAsked()
    {
        Assert.True(DefaultAppsGate.ShouldPrompt(alreadyAsked: false, registered: true));
        Assert.False(DefaultAppsGate.ShouldPrompt(alreadyAsked: true, registered: true));
        // Not registered (dev build, or no ClickOnce association): don't spend the one question.
        Assert.False(DefaultAppsGate.ShouldPrompt(alreadyAsked: false, registered: false));
    }

    [Fact]
    public void SettingsUri_Registered_LinksToMDEditsOwnPage()
        => Assert.Equal("ms-settings:defaultapps?registeredAppUser=MDEdit", DefaultAppsGate.SettingsUri(registered: true));

    [Fact]
    public void SettingsUri_NotRegistered_OpensGeneralPage()
        => Assert.Equal("ms-settings:defaultapps", DefaultAppsGate.SettingsUri(registered: false));
}
