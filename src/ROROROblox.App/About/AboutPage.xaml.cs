using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using ROROROblox.App.Localization;
using ROROROblox.App.Logging;

namespace ROROROblox.App.About;

/// <summary>
/// The About destination, hosted by the shell (F-013 — formerly <c>AboutWindow</c>). The shell's
/// title bar says "About"; the hero inside says who the product is, which is the same division of
/// labor the window had.
/// </summary>
internal partial class AboutPage : UserControl
{
    private const string RepoUrl = "https://github.com/estevanhernandez-stack-ed/ROROROblox";
    private const string IssuesUrl = "https://github.com/estevanhernandez-stack-ed/ROROROblox/issues";

    // The same invite and video the 626labs.dev RoRoRo pages use (626labs-hub, 2026-12-31). Help
    // questions go to the Discord's #issues; a support bundle still goes by email, never here.
    private const string DiscordUrl = "https://discord.gg/xe2AFGJQMn";
    private const string WalkthroughVideoUrl = "https://youtu.be/hXA3ou_kLHc";

    // Easter egg: clicking the version number 6 OR 7 times reveals "Koii 4 eva". The exact target
    // is randomized per construction so the click count is non-deterministic. A page is constructed
    // once per shell lifetime, so "per construction" means per shell — the egg survives navigating
    // away and back, which suits an egg.
    //
    // The counting moved to EasterEggCounter (2026-10-06) so it can be tested: the target used to be
    // Random.Shared at a field initialiser here, which no test could pin, leaving the exclusive
    // upper bound in Next(6, 8) — the whole of the 6-7 joke — guarded by nothing. What stays here is
    // the half a test cannot see: the fade and the visibility flip.
    private readonly EasterEggCounter _egg = EasterEggCounter.CreateRandom();

    public AboutPage()
    {
        InitializeComponent();
        var version = Distribution.AppVersion.Display(new Distribution.Win32DistributionMode());
        VersionText.Text = $"v{version}";

        // One source of truth (F-112): the same table the windows build their bindings from.
        ShortcutsList.ItemsSource = Input.KeyboardVocabulary.Shortcuts;

        // The descriptions resolve when read, so a live language switch needs the rows rebuilt.
        // Subscribe only while the page is in the tree; the shell keeps the page object alive.
        Loaded += (_, _) =>
        {
            TranslationSource.Instance.CultureChanged += OnUiCultureChanged;
            RefreshShortcuts();
        };
        Unloaded += (_, _) => TranslationSource.Instance.CultureChanged -= OnUiCultureChanged;
    }

    private void OnUiCultureChanged(object? sender, EventArgs e)
    {
        // The language switch is raised on the UI thread. If it ever is not, post rather than block:
        // a blocking Invoke throws on the caller when the dispatcher is shutting down (v1.39).
        if (Dispatcher.CheckAccess())
        {
            RefreshShortcuts();
        }
        else
        {
            _ = Dispatcher.BeginInvoke(RefreshShortcuts);
        }
    }

    private void RefreshShortcuts()
    {
        ShortcutsList.ItemsSource = null;
        ShortcutsList.ItemsSource = Input.KeyboardVocabulary.Shortcuts;
    }

    private void OnRepoClick(object sender, RoutedEventArgs e) => OpenUrl(RepoUrl);
    private void OnIssuesClick(object sender, RoutedEventArgs e) => OpenUrl(IssuesUrl);
    private void OnDiscordClick(object sender, RoutedEventArgs e) => OpenUrl(DiscordUrl);
    private void OnWalkthroughVideoClick(object sender, RoutedEventArgs e) => OpenUrl(WalkthroughVideoUrl);
    private void OnFeedbackClick(object sender, RoutedEventArgs e)
        => OpenUrl(FeedbackUrl.For(Distribution.AppVersion.Display(new Distribution.Win32DistributionMode())));

    private void OnLicenseClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = AppLogging.LogDirectory,
                UseShellExecute = true,
                Verb = "open",
            });
        }
        catch
        {
            // Best-effort.
        }
    }

    /// <summary>
    /// F-039's remaining half. The tour is the only documentation of six unlabelled row
    /// affordances, and it is shown exactly once — before the user has any accounts, i.e. before
    /// any of those affordances exist to look at. Wave 3 gave it a door in the Tools menu; this is
    /// the one the row also asked for, in the page a person opens when they want to know what
    /// something is. Owned by the shell window, so it opens above the surface that launched it.
    /// </summary>
    private void OnWelcomeTourClick(object sender, RoutedEventArgs e)
        => WelcomeWindow.ShowTour(Window.GetWindow(this));

    private void OnVersionClicked(object sender, MouseButtonEventArgs e)
    {
        if (!_egg.Click()) return;

        EasterEggMark.Visibility = Visibility.Visible;
        var fade = new DoubleAnimation
        {
            From = 0.0,
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(380),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        EasterEggMark.BeginAnimation(OpacityProperty, fade);
    }

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true,
            });
        }
        catch
        {
            // Best-effort.
        }
    }
}
