using System.Windows;
using System.Windows.Controls;
using ROROROblox.App.Plugins;

namespace ROROROblox.Tests.Rendering;

/// <summary>
/// The consent sheet shown for an install another plugin asked for (<c>RequestInstall</c>) names the asker
/// and ticks nothing. The sheet shown for a pasted link does neither: no "Requested by" line, and host.*
/// capabilities pre-ticked. Both halves are held on the real window, not on the row model alone.
/// </summary>
public class ConsentSheetRequestedByTests
{
    private static PluginManifest Manifest() => new()
    {
        SchemaVersion = PluginManifest.CurrentSchemaVersion,
        Id = "626labs.newcomer",
        Name = "Newcomer",
        Version = "1.0.0",
        ContractVersion = "1.0",
        Publisher = "626 Labs LLC",
        Description = "A plugin somebody asked for.",
        Capabilities = [PluginCapability.HostQueriesAccounts, PluginCapability.SystemPreventSleep],
    };

    private static (Visibility line, string text, bool[] ticks) Read(ConsentRequest? request)
        => WindowRenderHost.Run(() =>
        {
            var window = new ConsentSheet(Manifest(), null, request);
            var rows = ((IEnumerable<ConsentSheet.CapabilityRow>)window.CapabilityList.ItemsSource).ToArray();
            return (window.RequestedByText.Visibility, window.RequestedByText.Text, rows.Select(r => r.IsGranted).ToArray());
        }, "the consent sheet's requested-by line");

    [Fact]
    public void ARequestedInstall_ShowsRequestedByAndTheAskersName_WithEveryCapabilityUnticked()
    {
        var (line, text, ticks) = Read(new ConsentRequest("RoRoRo Library"));

        Assert.Equal(Visibility.Visible, line);
        Assert.Equal(ConsentSheet.RequestedByLine("RoRoRo Library"), text);
        Assert.Contains("RoRoRo Library", text);
        Assert.StartsWith("Requested by", text);
        Assert.Equal([false, false], ticks);
    }

    [Fact]
    public void APastedLinkInstall_ShowsNoRequestedByLine_AndKeepsItsDefaults()
    {
        var (line, _, ticks) = Read(null);

        Assert.Equal(Visibility.Collapsed, line);
        Assert.Equal([true, false], ticks);   // host.* pre-ticked, system.* not
    }
}
