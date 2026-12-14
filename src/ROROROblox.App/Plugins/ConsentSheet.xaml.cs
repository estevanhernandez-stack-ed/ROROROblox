using System.Windows;
using ROROROblox.App.Localization;

namespace ROROROblox.App.Plugins;

/// <summary>
/// Manifest consent modal — shown right after a plugin's bytes land on disk and right before
/// the consent record gets written. Two namespaces of capability live side by side:
/// <list type="bullet">
///   <item><c>host.*</c> — RoRoRo enforces these via the gRPC interceptor (item 12). Pre-checked.</item>
///   <item><c>system.*</c> — runs locally on the user's machine; RoRoRo can disclose but not sandbox.
///   Default unchecked so the user must affirmatively grant. Pattern matches Windows app-permission UX.</item>
/// </list>
/// Result: <see cref="GrantedCapabilities"/> is the user's selection; the caller passes that
/// to <see cref="ConsentStore.GrantAsync"/>. Cancel returns null from
/// <see cref="ShowAndAwaitDecisionAsync"/> so the caller can roll back the install dir.
/// </summary>
internal partial class ConsentSheet : Window
{
    private readonly List<CapabilityRow> _rows;

    public ConsentSheet(PluginManifest manifest, ConsentPrefill? prefill = null, ConsentRequest? request = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        InitializeComponent();

        HeaderTitle.Text = manifest.Name;
        HeaderVersion.Text = $"v{manifest.Version}";
        HeaderPublisher.Text = manifest.Publisher;
        HeaderDescription.Text = manifest.Description;

        // Another plugin asked for this install (RequestInstall): the sheet says who, and every row
        // arrives unticked. The line is hidden on every other path.
        if (request is not null)
        {
            RequestedByText.Text = RequestedByLine(request.RequestedBy);
            RequestedByText.Visibility = Visibility.Visible;
        }

        _rows = manifest.Capabilities.Select(c => new CapabilityRow(c, prefill, request is not null)).ToList();
        CapabilityList.ItemsSource = _rows;
    }

    /// <summary>The "Requested by {name}" line, in the current UI culture.</summary>
    internal static string RequestedByLine(string pluginName) => Loc.Format("Plugin_Consent_RequestedBy", pluginName);

    public IReadOnlyList<string> GrantedCapabilities { get; private set; } = Array.Empty<string>();

    /// <summary>
    /// Show modal-against-owner and return granted capabilities, or null if cancelled.
    /// Wraps DialogResult so the install flow stays async-friendly even though WPF
    /// modals are blocking.
    /// </summary>
    public static Task<IReadOnlyList<string>?> ShowAndAwaitDecisionAsync(
        Window? owner, PluginManifest manifest, ConsentPrefill? prefill = null, ConsentRequest? request = null)
    {
        var sheet = new ConsentSheet(manifest, prefill, request);
        if (owner is not null && owner.IsLoaded)
        {
            sheet.Owner = owner;
        }
        var ok = sheet.ShowDialog() == true;
        return Task.FromResult<IReadOnlyList<string>?>(ok ? sheet.GrantedCapabilities : null);
    }

    private void OnInstallClick(object sender, RoutedEventArgs e)
    {
        GrantedCapabilities = _rows.Where(r => r.IsGranted).Select(r => r.Id).ToList();
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    /// <summary>
    /// Per-capability row backing model. <c>host.*</c> pre-ticked (RoRoRo enforces);
    /// <c>system.*</c> defaults unchecked so the user must affirmatively grant.
    /// </summary>
    internal sealed class CapabilityRow
    {
        public CapabilityRow(string id, ConsentPrefill? prefill = null, bool requested = false)
        {
            Id = id;
            Display = PluginCapability.Display(id);
            IsHostEnforced = PluginCapability.IsHostEnforced(id);
            if (requested)
            {
                // Another plugin asked for this install. The person grants each capability with their
                // own click; the request pre-ticks nothing, host.* included.
                IsGranted = false;
            }
            else if (prefill is null)
            {
                IsGranted = IsHostEnforced; // host.* default-on, system.* default-off
            }
            else
            {
                // An update. What the installed version was granted arrives ticked; a capability the
                // installed version did not declare arrives unticked and marked, host.* or not, so
                // nothing is granted by the new version's say-so.
                IsNew = !prefill.Declared.Contains(id);
                IsGranted = !IsNew && prefill.Granted.Contains(id);
            }
        }

        /// <summary>True when the installed version did not declare this capability. Drives the "New in this version" mark.</summary>
        public bool IsNew { get; }

        public string Id { get; }
        public string Display { get; }
        public bool IsHostEnforced { get; }
        public bool IsGranted { get; set; }

        // NamespaceLabel is what actually tells the two namespaces apart. The colour tint in the
        // XAML is a second carrier and cannot be the only one: magenta-heat sets Cyan and Magenta
        // to the same value, so the tint collapses there and these sentences are all that is left.
        public string NamespaceLabel => IsHostEnforced
            ? Loc.Get("Plugin_Consent_HostEnforced")
            : Loc.Get("Plugin_Consent_SystemLocal");

        // NamespaceBrush lived here until v1.21 item 7 (F-087). It resolved CyanBrush/MagentaBrush
        // through TryFindResource with literal fallbacks; it is now a Style + DataTrigger on
        // IsHostEnforced in ConsentSheet.xaml, which is the governed path. The property is gone
        // rather than deprecated because a resolve-at-read-time brush cannot follow a theme change:
        // ThemeService.ApplySlot replaces the brush instance, so this would have handed back
        // whatever was current when the row was constructed.
    }
}

/// <summary>
/// What the consent sheet knows about the installed version when it is shown for an update:
/// the capabilities that version declared and the ones its user granted.
/// </summary>
internal sealed record ConsentPrefill(IReadOnlySet<string> Declared, IReadOnlySet<string> Granted);

/// <summary>
/// Marks a consent sheet as shown for an install another plugin asked for (<c>RequestInstall</c>):
/// <see cref="RequestedBy"/> is the asking plugin's name, shown on the sheet, and every capability
/// arrives unticked.
/// </summary>
internal sealed record ConsentRequest(string RequestedBy);
