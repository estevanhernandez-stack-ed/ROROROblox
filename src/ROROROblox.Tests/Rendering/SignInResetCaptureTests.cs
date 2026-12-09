using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ROROROblox.App.Notices;
using ROROROblox.Core.Diagnostics;
using ROROROblox.Core.Feeds;
using Xunit;

namespace ROROROblox.Tests.Rendering;

/// <summary>
/// Opt-in captures of the Roblox line for Roblox's refused sign-in (1.43.1, item 3): the notice as the window draws it in the
/// brand theme, for the states the reset and its opt-in produce. Off unless <c>RORORO_CAPTURE_SIGNIN_RESET=1</c>; the PNGs
/// go to <c>docs/cart-runs/2026-12-09-roblox-signin-reset/captures/</c>. The notice is handed to the line whole (the way
/// the drift scene is), so no Roblox process, log or launch is involved.
/// </summary>
public class SignInResetCaptureTests
{
    private sealed class OptInFactAttribute : FactAttribute
    {
        public OptInFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("RORORO_CAPTURE_SIGNIN_RESET") != "1")
            {
                Skip = "Opt-in capture: set RORORO_CAPTURE_SIGNIN_RESET=1 to write the PNGs under docs/cart-runs/2026-12-09-roblox-signin-reset/captures/.";
            }
        }
    }

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public SignInResetCaptureTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private static RobloxLineState Line(SignInLineState state, int openGames = 0, bool offerOptIn = false, bool gentleSpent = false) =>
        RobloxNoticeResolver.Resolve(new RobloxLineInputs(
            ContestedText: "",
            Status: RobloxStatusReading.None,
            KnownIssueText: "",
            DriftText: "",
            Update: RobloxUpdateState.Unknown,
            HoldBannerShowing: false,
            HasMultipleAccounts: true,
            Compact: false,
            SignIn: state,
            SignInAccountName: "NovaFake",
            SignInOpenGames: openGames,
            SignInOfferAutomatic: offerOptIn,
            SignInGentleSpent: gentleSpent));

    [OptInFact]
    public void WriteTheRobloxLineCaptures_ForTheRefusedSignInStates()
    {
        var dir = Path.Combine(RepoRoot(), "docs", "cart-runs", "2026-12-09-roblox-signin-reset", "captures");
        Directory.CreateDirectory(dir);

        var scenes = new (string File, RobloxLineState State)[]
        {
            ("refused-no-game-open.png", Line(SignInLineState.Refused, openGames: 0)),
            ("refused-3-games-open.png", Line(SignInLineState.Refused, openGames: 3)),
            ("refused-again-3-games-open.png", Line(SignInLineState.Refused, openGames: 3, gentleSpent: true)),
            ("reset-clicked-with-opt-in.png", Line(SignInLineState.Reset, offerOptIn: true)),
            ("still-refused.png", Line(SignInLineState.StillRefused)),
        };

        foreach (var (file, state) in scenes)
        {
            var png = ThemedWindowRender.Inspect(
                MainWindowOneAccountFitsTests.BuiltIn("brand"),
                $"Roblox line capture, {file}",
                () => RobloxLineRenderTests.BuildScene(new RobloxLineRenderTests.LineScene { Synthetic = state, Accounts = 1 }, compact: false),
                content =>
                {
                    var strip = RobloxLineRenderTests.Strip(content);
                    var w = (int)Math.Ceiling(strip.ActualWidth);
                    var h = (int)Math.Ceiling(strip.ActualHeight);
                    Assert.True(w > 0 && h > 0, $"{file}: the notice strip is zero sized");
                    var visual = new DrawingVisual();
                    using (var dc = visual.RenderOpen())
                    {
                        dc.DrawRectangle(
                            content.TryFindResource("BgBrush") as Brush ?? throw new InvalidOperationException("BgBrush did not resolve."),
                            null, new Rect(0, 0, w, h));
                        dc.DrawRectangle(new VisualBrush(strip) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top },
                            null, new Rect(0, 0, strip.ActualWidth, strip.ActualHeight));
                    }

                    var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(visual);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var stream = new MemoryStream();
                    encoder.Save(stream);
                    return stream.ToArray();
                });

            var path = Path.Combine(dir, file);
            File.WriteAllBytes(path, png);
            _output.WriteLine($"{path} ({png.Length} bytes)");
        }
    }

    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.GetFiles(dir, "ROROROblox.slnx").Any())
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        return dir!;
    }
}
