namespace ROROROblox.App.Plugins;

/// <summary>
/// Seam between the plugin host's <c>RequestInstall</c> RPC and the Plugins window. A plugin hands the
/// host one install link; the host runs the same install a pasted link gets, with RoRoRo's own consent
/// sheet in front of it. The call completes when the person has answered the sheet or the install has
/// failed, never before (design 2026-12-11-plugin-update-notices, section 13).
/// </summary>
public interface IPluginInstallRequests
{
    /// <summary>
    /// Runs one install request. Never throws for an install that fails or is refused: the answer is the
    /// outcome. <paramref name="requestingPluginId"/> is the caller, so the sheet can name it.
    /// </summary>
    Task<PluginInstallResult> RequestInstallAsync(string requestingPluginId, string url);
}

/// <summary>
/// The answer to a <c>RequestInstall</c> call. <see cref="Detail"/> is a short English reason from the
/// fixed set in <see cref="PluginInstallDetails"/>: it is built from constants, so it can never carry
/// the address (a pasted address can hold a secret in its query string).
/// </summary>
public sealed record PluginInstallResult(string Outcome, string Detail)
{
    public static PluginInstallResult Installed() => new(PluginInstallOutcomes.Installed, string.Empty);

    public static PluginInstallResult Failed(string detail) => new(PluginInstallOutcomes.Failed, detail);
}

/// <summary>The five answers of <c>InstallResult.outcome</c>.</summary>
public static class PluginInstallOutcomes
{
    public const string Installed = "installed";
    public const string Declined = "declined";
    public const string AlreadyInstalled = "already-installed";
    public const string NeedsNewerRoRoRo = "needs-newer-rororo";
    public const string Failed = "failed";
}

/// <summary>
/// Every <c>InstallResult.detail</c> the host can send. Constants on purpose: nothing from an exception
/// message or from the request goes into a detail, so no address can leak through it.
/// </summary>
public static class PluginInstallDetails
{
    public const string AnotherInstallWaiting = "another install is waiting for you";
    public const string WindowBusy = "RoRoRo is busy with another plugin action";
    public const string NoAddress = "the request holds no address";
    public const string NotHttps = "the address must start with https://";
    public const string ManifestUnreadable = "RoRoRo could not read the plugin's manifest";
    public const string ManifestInvalid = "the plugin's manifest is not valid";
    public const string InstallFailed = "the install did not complete";
    public const string NoWindow = "the Plugins window could not open";
    public const string NotWired = "this RoRoRo cannot take install requests";
    public const string NeedsNewerRoRoRo = "the plugin needs a newer RoRoRo";
    public const string AlreadyInstalled = "a plugin with this id is already installed";
}

/// <summary>
/// What the coordinator drives once the Plugins window is open: <see cref="PluginsViewModel"/> in the app,
/// a stub in tests. Always called on the UI thread.
/// </summary>
internal interface IPluginInstallSurface
{
    Task<PluginInstallResult> InstallRequestedAsync(string requestedBy, string url);
}
