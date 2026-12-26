using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ROROROblox.App.Localization;
using ROROROblox.App.Modals;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Tests.Rendering;

namespace ROROROblox.Tests;

/// <summary>
/// The launch warning as it lays out (launch-warning item 11): every line and every button whole, in English and
/// in French (the longest wording), for each reason, one account and a batch, in a frame no wider than the app's
/// 900 px. The release smoke cannot open this window (docs/ui-coverage.json says why), so this is where its
/// layout is held. Real window, app resources and brand theme, shown off-screen on the shared render host.
/// <para>Set <c>RORORO_CAPTURE_ONE_WINDOW</c> to a folder to also write each language's single-account
/// render there as a PNG.</para>
/// </summary>
[Collection("MutatesUiCulture")]
public class OneWindowLaunchWindowRenderTests
{
    private const double WidestAllowed = 900;

    private static readonly string[] Batch = ["TheLongestNameEver20", "Second", "Third", "Fourth"];

    public static TheoryData<string, OneWindowReason, string[]> Scenes()
    {
        var data = new TheoryData<string, OneWindowReason, string[]>();
        foreach (var culture in new[] { "en", "fr", "de", "es", "pt-BR", "pl", "ru", "tr", "id" })
        {
            foreach (var reason in Enum.GetValues<OneWindowReason>())
            {
                data.Add(culture, reason, ["TheLongestNameEver20"]);
                data.Add(culture, reason, ["WWWWWWWWWWWWWWWWWWWW"]); // 20 of the widest glyph
                data.Add(culture, reason, Batch);
            }
        }

        return data;
    }

    [WindowRenderTheory]
    [MemberData(nameof(Scenes))]
    public void EveryLineAndButtonIsWhole(string culture, OneWindowReason reason, string[] names)
        => Show(culture, reason, names, w =>
        {
            // The culture really applied: only English shows the English title.
            Assert.Equal(culture == "en", ((TextBlock)w.FindName("TitleText")).Text == "Only one Roblox window can open right now.");
            Assert.True(w.ActualWidth <= WidestAllowed, $"the window is {w.ActualWidth:F0}px wide");
            Assert.Empty(Clipped(w));
            Capture(w, culture, reason, names);

            // The line a failed recovery adds, and the frame growing to hold it.
            Click(w, reason == OneWindowReason.TurnedOff ? "TurnOnButton" : "RetryButton");
            WindowRenderHost.DrainQueue();
            w.UpdateLayout();
            Assert.Equal(Visibility.Visible, ((TextBlock)w.FindName("StatusLine")).Visibility);
            Assert.Empty(Clipped(w));
        });

    /// <summary>The control: the check has to see a line that does not wrap and a frame too narrow to hold a button.</summary>
    [WindowRenderFact]
    public void TheCheckSeesAnUnwrappedLine_AndATooNarrowFrame()
    {
        Show("fr", OneWindowReason.RobloxHoldsLock, ["Alt"], w =>
        {
            // A line longer than any frame, so the control does not depend on the window's width.
            var reasonText = (TextBlock)w.FindName("ReasonText");
            reasonText.Text = string.Join(' ', Enumerable.Repeat(reasonText.Text, 4));
            reasonText.TextWrapping = TextWrapping.NoWrap;
            w.UpdateLayout();
            Assert.NotEmpty(Clipped(w));
        });
        Show("fr", OneWindowReason.RobloxHoldsLock, ["Alt"], w =>
        {
            w.Width = 200;
            w.UpdateLayout();
            Assert.NotEmpty(Clipped(w));
        });
    }

    private static void Show(string culture, OneWindowReason reason, string[] names, Action<OneWindowLaunchWindow> inspect) =>
        WindowRenderHost.Run(() =>
        {
            var previous = TranslationSource.Instance.CurrentCulture;
            TranslationSource.Instance.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            OneWindowLaunchWindow? w = null;
            try
            {
                var fails = () => Task.FromResult(false);
                w = new OneWindowLaunchWindow(
                    new OneWindowAsk(reason, names, names.Length),
                    new OneWindowRecovery(fails, fails, fails, () => NameHolder.None))
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -10000,
                    Top = -10000,
                    ShowActivated = false,
                };
                w.Show();
                WindowRenderHost.DrainQueue();
                w.UpdateLayout();
                inspect(w);
                return true;
            }
            finally
            {
                w?.Close();
                TranslationSource.Instance.CurrentCulture = previous;
            }
        }, $"one-window warning layout [{culture} {reason} x{names.Length}]");

    private static void Click(Window w, string name) =>
        ((Button)w.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    /// <summary>
    /// What is not drawn whole, one sentence each. WPF gives an element a layout clip when it wants more room
    /// than its slot, which is what an unwrapped line or a squeezed button looks like; the bounds test catches
    /// one pushed past the edge of the frame.
    /// </summary>
    private static List<string> Clipped(Window w)
    {
        var root = (FrameworkElement)w.Content;
        var frame = new Rect(-0.5, -0.5, root.ActualWidth + 1, root.ActualHeight + 1);
        var problems = new List<string>();
        var seen = 0;

        void Walk(DependencyObject node)
        {
            if (node is FrameworkElement element)
            {
                if (!element.IsVisible) return;
                var what = element switch
                {
                    TextBlock t => $"TextBlock '{t.Text}'",
                    _ => $"{element.GetType().Name} {element.Name}",
                };
                if (System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(element) is not null)
                {
                    problems.Add($"{what} is clipped");
                }

                if (element is TextBlock or Button)
                {
                    seen++;
                    var bounds = element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
                    if (element.ActualWidth <= 0 || element.ActualHeight <= 0 || !frame.Contains(bounds))
                    {
                        problems.Add($"{what} is outside the frame ({bounds})");
                    }
                }
            }

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                Walk(VisualTreeHelper.GetChild(node, i));
            }
        }

        Walk(root);

        // The frame itself: a height that does not hold the content leaves the last row undrawn (F-113).
        root.Measure(new Size(root.ActualWidth + root.Margin.Left + root.Margin.Right, double.PositiveInfinity));
        var wanted = root.DesiredSize.Height - root.Margin.Top - root.Margin.Bottom;
        if (wanted > root.ActualHeight + 0.5)
        {
            problems.Add($"the content wants {wanted:F0}px of height and has {root.ActualHeight:F0}px");
        }

        root.InvalidateMeasure();
        w.UpdateLayout();

        Assert.True(seen >= 7, $"only {seen} lines and buttons found"); // four lines and three buttons at least
        return problems;
    }

    private static void Capture(Window w, string culture, OneWindowReason reason, string[] names)
    {
        var dir = Environment.GetEnvironmentVariable("RORORO_CAPTURE_ONE_WINDOW");
        if (string.IsNullOrWhiteSpace(dir) || reason != OneWindowReason.RobloxHoldsLock || names[0] != Batch[0]
            || names.Length != 1)
        {
            return;
        }

        // The window's own template root (background and content), so nothing is re-composed or offset.
        var client = (FrameworkElement)VisualTreeHelper.GetChild(w, 0);
        var width = client.ActualWidth;
        var height = client.ActualHeight;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(client);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(dir);
        using var stream = File.Create(Path.Combine(dir, $"one-window-{culture}.png"));
        encoder.Save(stream);
    }
}
