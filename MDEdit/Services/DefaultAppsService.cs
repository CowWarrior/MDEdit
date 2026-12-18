using System.Diagnostics;
using System.Runtime.InteropServices;
using MDEdit.Editing;
using Microsoft.Win32;

namespace MDEdit.Services;

/// <summary>
/// Registers MDEdit as a <em>candidate</em> handler for <c>.md</c>, <c>.markdown</c> and
/// <c>.txt</c>, and opens Windows' Default apps settings so the user can choose. Never writes a
/// default itself.
/// </summary>
/// <remarks>
/// <b>The open command is ClickOnce's</b> — the pubxml's <c>FileAssociation</c> items register
/// the <see cref="ProgId"/> with an update-proof <c>dfshim</c> command, and when ClickOnce skips
/// that (it does whenever the extension already exists; see <see cref="EnsureProgId"/>) this class
/// writes the identical entries. Everything else written here refers to that ProgID <em>by name only</em>
/// (<c>OpenWithProgids</c>, <c>Capabilities\FileAssociations</c>, <c>RegisteredApplications</c>),
/// so there is no path anywhere for an update to make stale. That is the whole design: the previous
/// <c>FileAssociationService</c> wrote the running exe's version-specific path, which broke on every
/// update and overwrote ClickOnce's command — don't reintroduce a path here.
/// <para>
/// <see cref="EnsureRegistered"/> runs on every launch, so anything removed self-heals; it writes
/// only values that differ, so an ordinary launch touches nothing and sends no shell notification.
/// It does nothing when the ProgID's command isn't ClickOnce's and can't be repaired (a dev build,
/// which has no deployment identity), so MDEdit never advertises itself on top of a stale command.
/// </para>
/// <para>
/// <c>.txt</c> is deliberately not in the pubxml: a ClickOnce association is fixed at publish time
/// and asks nobody, and <c>.txt</c> nearly always has an owner already. Here it is only a
/// candidate, which takes nothing until the user picks MDEdit in Settings.
/// </para>
/// </remarks>
internal static class DefaultAppsService
{
    public const string ProgId = "MDEdit.Document";
    private static readonly string[] Extensions = [".md", ".markdown", ".txt"];

    private const string CapabilitiesPath = @"Software\MDEdit\Capabilities";

    /// <summary>
    /// Ensures MDEdit is registered as a candidate handler. Returns whether it is registered —
    /// false when there's no update-proof ProgID to point at. Never throws: a registry failure
    /// must not stop the editor starting.
    /// </summary>
    public static bool EnsureRegistered()
    {
        try
        {
            bool changed = false;
            if (!EnsureProgId(ref changed)) return false;

            foreach (var ext in Extensions)
            {
                using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ext}\OpenWithProgids");
                if (!key.GetValueNames().Contains(ProgId))
                {
                    key.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
                    changed = true;
                }
            }

            using (var caps = Registry.CurrentUser.CreateSubKey(CapabilitiesPath))
            {
                changed |= SetIfDifferent(caps, "ApplicationName", "MDEdit");
                changed |= SetIfDifferent(caps, "ApplicationDescription", "Markdown editor");
                using var assoc = caps.CreateSubKey("FileAssociations");
                foreach (var ext in Extensions)
                    changed |= SetIfDifferent(assoc, ext, ProgId);
            }

            using (var apps = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
                changed |= SetIfDifferent(apps, DefaultAppsGate.RegisteredAppName, CapabilitiesPath);

            if (changed) SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Makes sure <see cref="ProgId"/> carries ClickOnce's update-proof command, writing it when
    /// ClickOnce didn't. Returns false — register nothing — when it is missing and can't be repaired.
    /// </summary>
    /// <remarks>
    /// <b>Why a repair exists:</b> ClickOnce silently skips a manifest file association when the
    /// extension's key already exists in <c>HKCU\Software\Classes</c> — not only when it has a default,
    /// but when it exists at all, which VS Code (and most editors) cause by adding their own
    /// <c>OpenWithProgids</c>. Confirmed 2026-11-25 on the owner's machine: three reinstalls created no
    /// ProgID until the <c>.md</c>/<c>.markdown</c> keys were deleted outright. So on most machines a
    /// Markdown user installs MDEdit onto, the pubxml association never happens.
    /// <para>
    /// The repair writes exactly what ClickOnce writes, copied from a working install: a handler class
    /// under <c>CLSID</c> (<c>InProcServer32 = dfshim.dll</c>, with <c>AppId</c>,
    /// <c>DeploymentProviderUrl</c> and <c>IconFile</c>) and the ProgID pointing at it by GUID, with the
    /// same three values. Still update-proof — nothing names a version folder — and still a candidate
    /// only; no extension default is written. This mirrors undocumented ClickOnce internals, and
    /// ClickOnce's uninstall won't remove what it didn't write; the leftovers are harmless, and a
    /// reinstall (same AppId) reuses them, since the handler class is looked up by AppId first.
    /// </para>
    /// <para>
    /// Only possible when launched through ClickOnce, whose launcher supplies the deployment identity
    /// (<see cref="DefaultAppsGate.TryGetDeploymentIdentity"/>); a dev build gets nothing, as before.
    /// A ProgID left by the removed <c>FileAssociationService</c> — a stale exe path — is replaced.
    /// </para>
    /// </remarks>
    private static bool EnsureProgId(ref bool changed)
    {
        using (var command = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ProgId}\shell\open\command"))
        {
            if (DefaultAppsGate.IsUpdateProofCommand(command?.GetValue(null) as string)) return true;
        }

        if (!DefaultAppsGate.TryGetDeploymentIdentity(
                Environment.GetEnvironmentVariable("ClickOnce_UpdatedApplicationFullName"),
                Environment.GetEnvironmentVariable("ClickOnce_UpdateLocation"),
                out var appId, out var providerUrl))
            return false;

        var handler = FindHandlerClass(appId) ?? Guid.NewGuid();
        var handlerKey = handler.ToString("B");

        using (var clsid = Registry.CurrentUser.CreateSubKey($@"Software\Classes\CLSID\{handlerKey}"))
        {
            clsid.SetValue(null, "Shell Icon Handler For Markdown Document");
            clsid.SetValue("AppId", appId);
            clsid.SetValue("DeploymentProviderUrl", providerUrl);
            clsid.SetValue("IconFile", @"Resources\AppIcon.ico");
            using var server = clsid.CreateSubKey("InProcServer32");
            server.SetValue(null, "dfshim.dll");
            server.SetValue("ThreadingModel", "Apartment");
        }

        // Replaced whole: a stale ProgID's DefaultIcon also names a version folder.
        Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{ProgId}", throwOnMissingSubKey: false);
        using (var progId = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}"))
        {
            progId.SetValue(null, "Markdown Document");
            progId.SetValue("AppId", appId);
            progId.SetValue("Guid", handlerKey);
            progId.SetValue("DeploymentProviderUrl", providerUrl);
            using (var shell = progId.CreateSubKey("shell")) shell.SetValue(null, "open");
            using (var command = progId.CreateSubKey(@"shell\open\command")) command.SetValue(null, DefaultAppsGate.OpenCommand(handler));
            using (var icon = progId.CreateSubKey(@"shellex\IconHandler")) icon.SetValue(null, handlerKey);
        }

        changed = true;
        return true;
    }

    /// <summary>
    /// The dfshim handler class already registered for this deployment, if any — ClickOnce's own from
    /// an earlier install, or one an earlier repair wrote — so repeated repairs don't pile up classes.
    /// </summary>
    private static Guid? FindHandlerClass(string appId)
    {
        using var classes = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID");
        if (classes is null) return null;

        foreach (var name in classes.GetSubKeyNames())
        {
            if (!Guid.TryParse(name, out var guid)) continue;
            using var key = classes.OpenSubKey(name);
            if (key?.GetValue("AppId") as string != appId) continue;
            using var server = key.OpenSubKey("InProcServer32");
            if (string.Equals(server?.GetValue(null) as string, "dfshim.dll", StringComparison.OrdinalIgnoreCase))
                return guid;
        }
        return null;
    }

    /// <summary>Opens Windows' Default apps settings — MDEdit's own page when registered.</summary>
    public static void OpenSettings(bool registered)
        => Process.Start(new ProcessStartInfo(DefaultAppsGate.SettingsUri(registered)) { UseShellExecute = true });

    private static bool SetIfDifferent(RegistryKey key, string name, string value)
    {
        if (key.GetValue(name) as string == value) return false;
        key.SetValue(name, value);
        return true;
    }

    private const int SHCNE_ASSOCCHANGED = 0x08000000;
    private const int SHCNF_IDLIST = 0x0000;

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, int uFlags, IntPtr dwItem1, IntPtr dwItem2);
}
