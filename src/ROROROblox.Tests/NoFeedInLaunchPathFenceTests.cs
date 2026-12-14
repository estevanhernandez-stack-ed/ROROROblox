using System.Text.RegularExpressions;

namespace ROROROblox.Tests;

/// <summary>
/// No launch path waits on a feed (v1.41 spec section 9). The coordinator, the status client and the pulse
/// service are told things from a launch (the gate reports what it saw, a failed launch asks for an early
/// read) and never asked: a launch that awaited one would wait on a third party's page to open a game.
/// A source fence, because the property is "this call is not an await", which no runtime test can prove.
/// <para>
/// It scans every method of the view model whose name says launch, batch, pre-warm, squad, recycle, rejoin
/// or follow, and the whole of <c>RobloxLauncher.cs</c>. The positive controls pin that the scan reached the
/// two bodies where the feeds ARE touched, so a refactor that moves them cannot leave the fence blind.
/// </para>
/// </summary>
public class NoFeedInLaunchPathFenceTests
{
    private static readonly Regex LaunchMethod = new(
        @"(?m)^[ \t]+(?:private|internal|public|protected)(?: static)?(?: async)?[ \t]+[\w<>\[\]?,. ]+?[ \t]+(\w*(?:Launch|Batch|PreWarm|Squad|Recycle|Rejoin|Follow)\w*)\(",
        RegexOptions.Compiled);

    // An await whose operand, anywhere up to the statement's end, names a feed.
    private static readonly Regex AwaitOnAFeed = new(
        @"await\b[^;]*?(?<![A-Za-z0-9])_?(?:robloxfeeds|gamepulse|irobloxstatusapi|igamepulse)\w*",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string Code(params string[] relative)
    {
        var root = XamlStyleScanner.FindRepoRoot();
        Assert.NotNull(root);
        var path = Path.Combine(new[] { root!, "src" }.Concat(relative).ToArray());
        Assert.True(File.Exists(path), $"{path} is gone; this fence is blind.");
        return string.Join('\n', SettingsReachabilityTests.WithoutComments(path, File.ReadAllLines(path)));
    }

    /// <summary>Every launch-named method of <paramref name="code"/>, name to body (signature included).</summary>
    internal static Dictionary<string, string> LaunchMethods(string code)
    {
        var found = new Dictionary<string, string>();
        foreach (Match m in LaunchMethod.Matches(code))
        {
            var open = code.IndexOf('{', m.Index);
            var arrow = code.IndexOf("=>", m.Index, StringComparison.Ordinal);
            int end;
            if (arrow >= 0 && (open < 0 || arrow < open))
            {
                end = code.IndexOf(';', arrow);
            }
            else
            {
                var depth = 0;
                end = open;
                for (; end < code.Length; end++)
                {
                    if (code[end] == '{') depth++;
                    else if (code[end] == '}' && --depth == 0) break;
                }
            }

            Assert.True(end > m.Index, $"couldn't find the end of {m.Groups[1].Value}.");
            found[m.Groups[1].Value] = code[m.Index..(end + 1)];
        }

        return found;
    }

    [Fact]
    public void NoLaunchMethodOfTheViewModel_AwaitsAFeed()
    {
        var methods = LaunchMethods(Code("ROROROblox.App", "ViewModels", "MainViewModel.cs"));

        // The floor: the methods the spec means are all in the scan, and each body was read to its end.
        Assert.True(methods.Count >= 10, $"only {methods.Count} launch-named methods found; the scan is blind.");
        foreach (var name in new[] { "LaunchAccountAsync", "DispatchBatchAsync", "DecidePreWarmAsync", "WaitForPreWarmAsync", "ReleaseBatchAsync", "SquadLaunchAsync", "RecycleAccountAsync", "LaunchAllCoreAsync" })
        {
            Assert.True(methods.ContainsKey(name), $"{name} is not in the scan.");
        }

        Assert.Contains("OnPropertyChanged(nameof(HasCompactRows))", methods["LaunchAccountAsync"], StringComparison.Ordinal);
        Assert.Contains("return PreWarmDecision.LaunchAllNow;", methods["DecidePreWarmAsync"], StringComparison.Ordinal);

        // The two places a launch touches the feeds, as plain calls.
        Assert.Contains("RequestEarlyStatusRead()", methods["LaunchAccountAsync"], StringComparison.Ordinal);
        Assert.Contains("ReportUpdateState(state)", methods["DecidePreWarmAsync"], StringComparison.Ordinal);

        var offenders = methods
            .Where(kv => AwaitOnAFeed.IsMatch(kv.Value))
            .Select(kv => kv.Key)
            .ToList();
        Assert.True(offenders.Count == 0,
            $"A launch method awaits a feed: {string.Join(", ", offenders)}. A launch never waits on Roblox's status "
            + "page, the update coordinator or the game pulse; call it without await, or move the read off the launch path.");
    }

    [Fact]
    public void RobloxLauncher_ReferencesNoneOfTheThreeFeedTypes()
    {
        var code = Code("ROROROblox.Core", "RobloxLauncher.cs");

        foreach (var type in new[] { "RobloxFeeds", "IRobloxStatusApi", "IGamePulseService" })
        {
            Assert.DoesNotContain(type, code, StringComparison.Ordinal);
        }
    }

    // The refused-sign-in read (1.43.1) is fired from the attach and exit handlers and never from a launch.
    // A launch method may write down that it happened (RecordSignInDispatch) and read the stored file's
    // metadata; it may not name the detector or the check seam.
    private static readonly string[] SignInCheckNames =
    {
        "RefusedSignIn", "RefusedSignInLogCheck", "SignInCheckDelay", "SignInCheckTask", "ScheduleSignInCheckAfterAttach", "CheckSignInAtShortExit", "RunSignInCheck",
    };

    private static List<string> NamingTheSignInCheck(IEnumerable<KeyValuePair<string, string>> methods) =>
        methods
            .Where(kv => SignInCheckNames.Any(n => kv.Value.Contains(n, StringComparison.Ordinal)))
            .Select(kv => kv.Key)
            .ToList();

    [Fact]
    public void NoLaunchMethodOfTheViewModel_NamesTheRefusedSignInCheck()
    {
        var code = Code("ROROROblox.App", "ViewModels", "MainViewModel.cs");
        var methods = LaunchMethods(code);

        Assert.True(methods.Count >= 10, $"only {methods.Count} launch-named methods found; the scan is blind.");
        // The launch DOES touch the record (allowed): the scan reached the body where the dispatch is written down.
        Assert.Contains("RecordSignInDispatch(summary.Id, target)", methods["LaunchAccountAsync"], StringComparison.Ordinal);

        var offenders = NamingTheSignInCheck(methods);
        Assert.True(offenders.Count == 0,
            $"A launch method names the refused-sign-in check: {string.Join(", ", offenders)}. The check runs from "
            + "OnProcessAttached and OnProcessExited only; a launch never waits on a log read.");

        // Positive control: the non-launch handlers DO name it, so the names above are the right ones.
        Assert.Contains("ScheduleSignInCheckAfterAttach", code, StringComparison.Ordinal);
        Assert.Contains("RefusedSignInLogCheck", code, StringComparison.Ordinal);
    }

    [Fact]
    public void RobloxLauncher_NamesNeitherTheRefusedSignInDetectorNorItsSeam()
    {
        var code = Code("ROROROblox.Core", "RobloxLauncher.cs");

        foreach (var name in SignInCheckNames)
        {
            Assert.DoesNotContain(name, code, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheSignInFence_CanFail()
    {
        // A launch-shaped method that calls the check must be caught by the same scan.
        const string poisoned =
            "    private async Task LaunchPoisonedAsync()\n    {\n        var x = RefusedSignIn.AnyLogShowsRefusedRedeem(d, a, b);\n    }\n";
        var methods = LaunchMethods(poisoned);

        Assert.Contains("LaunchPoisonedAsync", methods.Keys);
        Assert.Equal(new[] { "LaunchPoisonedAsync" }, NamingTheSignInCheck(methods).ToArray());

        const string seam =
            "    internal Task LaunchOtherAsync() => Task.Run(() => RefusedSignInLogCheck(a, b));\n";
        Assert.Equal(new[] { "LaunchOtherAsync" }, NamingTheSignInCheck(LaunchMethods(seam)).ToArray());
    }

    // The client-log watch (Roadmap Now 1) is told about attaches and exits by the two process handlers and
    // reads on its own loop. A launch may ask what was last read (StateFor, IsCheckPending: memory). It may
    // not start a read, wait on one, or reach the reader's parts.
    private static readonly string[] ClientLogReadNames =
    {
        "ClientLogFollower", "ClientLogSignals", "LandingFold", ".Poll(", ".ReadNew(", "LastExitRead", "ClientLogs.OnAttached", "ClientLogs.OnExited", "TryReadLastLineTime",
    };

    private static readonly Regex AwaitOnTheClientLog = new(@"await\b[^;]*?ClientLog", RegexOptions.Compiled);

    private static List<string> ReadingTheClientLog(IEnumerable<KeyValuePair<string, string>> methods) =>
        methods
            .Where(kv => ClientLogReadNames.Any(n => kv.Value.Contains(n, StringComparison.Ordinal)) || AwaitOnTheClientLog.IsMatch(kv.Value))
            .Select(kv => kv.Key)
            .ToList();

    [Fact]
    public void NoLaunchMethodOfTheViewModel_ReadsOrAwaitsTheClientLog()
    {
        var code = Code("ROROROblox.App", "ViewModels", "MainViewModel.cs");
        var methods = LaunchMethods(code);

        Assert.True(methods.Count >= 10, $"only {methods.Count} launch-named methods found; the scan is blind.");

        var offenders = ReadingTheClientLog(methods);
        Assert.True(offenders.Count == 0,
            $"A launch method reads or awaits the client log: {string.Join(", ", offenders)}. The watch is fed from "
            + "OnProcessAttached and OnProcessExited and reads on its own loop; a launch may read ClientLogs.StateFor or "
            + "ClientLogs.IsCheckPending, which are memory, and nothing else of it.");

        // Positive control: the two handlers DO feed it, by these names, and neither is a launch-named method.
        Assert.Contains("ClientLogs.OnAttached(", code, StringComparison.Ordinal);
        Assert.Contains("ClientLogs.OnExited(", code, StringComparison.Ordinal);
        Assert.Contains("new ClientLogWatch(() => SignInLogDirectory", code, StringComparison.Ordinal);
    }

    [Fact]
    public void RobloxLauncher_NamesNoPartOfTheClientLogWatch()
    {
        var code = Code("ROROROblox.Core", "RobloxLauncher.cs");

        foreach (var name in new[] { "ClientLog", "LandingFold", "LandingState" })
        {
            Assert.DoesNotContain(name, code, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheClientLogFence_CanFail_AndLetsAMemoryReadThrough()
    {
        const string awaiting =
            "    private async Task LaunchPoisonedAsync()\n    {\n        await Task.Run(() => ClientLogs.Poll());\n    }\n";
        Assert.Equal(new[] { "LaunchPoisonedAsync" }, ReadingTheClientLog(LaunchMethods(awaiting)).ToArray());

        const string waitingOnTheExitRead =
            "    private async Task RecyclePoisonedAsync()\n    {\n        await ClientLogs\n            .LastExitRead!;\n    }\n";
        Assert.Equal(new[] { "RecyclePoisonedAsync" }, ReadingTheClientLog(LaunchMethods(waitingOnTheExitRead)).ToArray());

        const string readingAFile =
            "    internal bool LaunchOtherAsync() => new ClientLogFollower(path).ReadNew().Count > 0;\n";
        Assert.Equal(new[] { "LaunchOtherAsync" }, ReadingTheClientLog(LaunchMethods(readingAFile)).ToArray());

        // Allowed: what the watch last read, from memory.
        const string askingMemory =
            "    private bool LaunchAllowedAsync(Guid id)\n    {\n        return ClientLogs.IsCheckPending(id) || ClientLogs.StateFor(id).Kind != LandingKind.None;\n    }\n";
        var allowed = LaunchMethods(askingMemory);
        Assert.Contains("LaunchAllowedAsync", allowed.Keys);
        Assert.Empty(ReadingTheClientLog(allowed));
    }

    // The plugin update check (1.45 item 6). The scheduler is told the window was shown and a Plugins window
    // opened, and reads on its own timer. A launch may not name it, its reader, its probe or its store: a
    // launch that waited on a plugin author's server would wait on a third party to open a game.
    private static readonly string[] PluginUpdateNames =
    {
        "PluginUpdateScheduler", "PluginUpdateEvaluator", "IPluginUpdateReader", "ManifestProbe", "PluginUpdateStore", "PluginUpdates",
        "NotePluginsWindowOpened", "NoteWindowVisible",
    };

    private static List<string> NamingThePluginUpdateCheck(IEnumerable<KeyValuePair<string, string>> methods) =>
        methods
            .Where(kv => PluginUpdateNames.Any(n => kv.Value.Contains(n, StringComparison.Ordinal)))
            .Select(kv => kv.Key)
            .ToList();

    [Fact]
    public void NoLaunchMethodOfTheViewModel_NamesThePluginUpdateCheck()
    {
        var code = Code("ROROROblox.App", "ViewModels", "MainViewModel.cs");
        var methods = LaunchMethods(code);

        Assert.True(methods.Count >= 10, $"only {methods.Count} launch-named methods found; the scan is blind.");

        var offenders = NamingThePluginUpdateCheck(methods);
        Assert.True(offenders.Count == 0,
            $"A launch method names the plugin update check: {string.Join(", ", offenders)}. The scheduler is told "
            + "the window was shown (SetMainWindowVisible) and reads on its own timer; a launch never touches it.");

        // Positive control: the one non-launch method that DOES tell it, by the name the scan looks for.
        Assert.Contains("PluginUpdates?.NoteWindowVisible(visible)", code, StringComparison.Ordinal);
    }

    [Fact]
    public void RobloxLauncher_NamesNoPartOfThePluginUpdateCheck()
    {
        var code = Code("ROROROblox.Core", "RobloxLauncher.cs");

        foreach (var name in PluginUpdateNames)
        {
            Assert.DoesNotContain(name, code, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ThePluginUpdateScheduler_ArmsItsTimerOnlyAfterTheWindowIsShown_AndNothingStartupAwaitsIt()
    {
        var scheduler = Code("ROROROblox.App", "Plugins", "PluginUpdateScheduler.cs");
        var app = Code("ROROROblox.App", "App.xaml.cs");

        // Positive control on the timer body: the timer is created in one place, after the shown flag, behind the switch.
        var arm = scheduler.IndexOf("private async Task ArmIfAllowedAsync", StringComparison.Ordinal);
        Assert.True(arm >= 0, "the arming method moved; this fence is blind.");
        var body = scheduler[arm..];
        var timer = body.IndexOf("_time.CreateTimer(", StringComparison.Ordinal);
        Assert.True(timer > 0, "the timer is no longer created in ArmIfAllowedAsync.");
        Assert.True(body.IndexOf("_enabled()", StringComparison.Ordinal) is > 0 and var enabledAt && enabledAt < timer, "the switch is not read before the timer is created.");
        Assert.True(body.IndexOf("!_shown", StringComparison.Ordinal) is > 0 and var shownAt && shownAt < timer, "the shown flag is not checked before the timer is created.");
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Matches(scheduler, @"CreateTimer\(").Count);

        // Startup hands it over (a property set) and never awaits it, and arms nothing itself.
        Assert.DoesNotMatch(@"await\s+[^;(]*PluginUpdate", app);
        Assert.DoesNotMatch(@"await\s+[^;(]*NotePluginsWindowOpened", app);
        Assert.DoesNotContain("NoteWindowVisible", app, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePluginUpdateFence_CanFail()
    {
        const string poisoned =
            "    private async Task LaunchPoisonedAsync()\n    {\n        await _pluginUpdateScheduler.NotePluginsWindowOpened();\n    }\n";
        Assert.Equal(new[] { "LaunchPoisonedAsync" }, NamingThePluginUpdateCheck(LaunchMethods(poisoned)).ToArray());

        const string tolerated =
            "    private void LaunchAllowedAsync()\n    {\n        var x = 1;\n    }\n";
        Assert.Empty(NamingThePluginUpdateCheck(LaunchMethods(tolerated)));
    }

    [Theory]
    [InlineData("await RobloxFeeds.SomethingAsync();")]
    [InlineData("var x = await _robloxFeeds!.ReadAsync().ConfigureAwait(true);")]
    [InlineData("await _gamePulse\n    .AskAsync();")]
    [InlineData("await Task.WhenAll(a, IGamePulseService.Foo());")]
    public void TheAwaitPattern_CatchesTheShapesItIsFor(string statement)
        => Assert.Matches(AwaitOnAFeed, statement);

    [Theory]
    [InlineData("_robloxFeeds?.RequestEarlyStatusRead();")]
    [InlineData("await _updateProbe.GetUpdateStateAsync().ConfigureAwait(true);")]
    [InlineData("await Task.Delay(100); _robloxFeeds?.ReportUpdateState(state);")]
    public void TheAwaitPattern_LeavesPlainCallsAlone(string statement)
        => Assert.DoesNotMatch(AwaitOnAFeed, statement);
}
