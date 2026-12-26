using System.IO;
using System.Text.RegularExpressions;

namespace ROROROblox.Tests;

/// <summary>
/// Every call to <c>MainViewModel.LaunchAccountAsync</c> says what it does about the one-window state. The
/// compiler enforces that a mode is passed (the parameter has no default); this reads the source for what the
/// compiler cannot: a <c>Checked</c> from a path that never checked would launch into an open window unasked.
/// </summary>
public class OneWindowEntryFenceTests
{
    /// <summary>The methods that may pass <c>Checked</c>, each with the check that stands in front of it.</summary>
    private static readonly IReadOnlyDictionary<string, string> CheckedAllowed = new Dictionary<string, string>
    {
        ["DispatchBatchAsync"] = "a batch asks once before its first launch",
        ["ReleaseBatchAsync"] = "the tail of a batch that already asked",
        ["LaunchForRecycleAsync"] = "Recycle checks before it stops the client",
    };

    private const int CallFloor = 15;

    private sealed record Call(string Method, string Arguments);

    private static readonly Regex Comment = new(@"^[ \t]*//.*$|(?<=[;{}),][ \t]*)//.*$", RegexOptions.Multiline);

    // A member at class indentation: the name before its first parenthesis.
    private static readonly Regex Member = new(
        @"^    (?:public|private|internal|protected)\b[^=\r\n]*?\b(\w+)(?:<[^>\r\n]*>)?\(", RegexOptions.Multiline);

    private static readonly Regex LaunchCall = new(@"(?<!Task<int> )\bLaunchAccountAsync\s*\(");

    private static List<Call> CallsIn(string source)
    {
        var code = Comment.Replace(source, string.Empty);
        var members = Member.Matches(code);
        var calls = new List<Call>();
        foreach (Match m in LaunchCall.Matches(code))
        {
            var start = m.Index + m.Length;
            var depth = 1;
            var end = start;
            for (; end < code.Length; end++)
            {
                if (code[end] == '(') depth++;
                else if (code[end] == ')' && --depth == 0) break;
            }

            var owner = members.LastOrDefault(x => x.Index < m.Index)?.Groups[1].Value ?? "?";
            calls.Add(new Call(owner, code[start..end]));
        }

        return calls;
    }

    private static List<string> Problems(IEnumerable<Call> calls)
    {
        var problems = new List<string>();
        foreach (var call in calls)
        {
            if (!call.Arguments.Contains("OneWindowMode.", StringComparison.Ordinal))
            {
                problems.Add($"{call.Method}: passes no OneWindowMode ({call.Arguments})");
            }
            else if (call.Arguments.Contains("OneWindowMode.Checked", StringComparison.Ordinal)
                     && !CheckedAllowed.ContainsKey(call.Method))
            {
                problems.Add($"{call.Method}: passes Checked and is not a method that checks first");
            }
        }

        return problems;
    }

    private static string ViewModelSource()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.GetFiles(dir, "ROROROblox.slnx").Any()) dir = Path.GetDirectoryName(dir);
        Assert.False(dir is null, "Could not locate ROROROblox.slnx.");
        return File.ReadAllText(Path.Combine(dir!, "src", "ROROROblox.App", "ViewModels", "MainViewModel.cs"));
    }

    [Fact]
    public void EveryLaunchCall_PassesAMode_AndOnlyAPathThatCheckedPassesChecked()
    {
        var calls = CallsIn(ViewModelSource());

        Assert.True(calls.Count >= CallFloor, $"only {calls.Count} LaunchAccountAsync calls found; the reader is missing some.");
        Assert.Empty(Problems(calls));
        // A stale row in the allow-list would be a hole waiting for a method of that name.
        foreach (var method in CheckedAllowed.Keys)
        {
            Assert.Contains(calls, c => c.Method == method && c.Arguments.Contains("OneWindowMode.Checked", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void TheMode_HasNoDefault()
    {
        var source = ViewModelSource();
        Assert.Contains("Task<int> LaunchAccountAsync(AccountSummary? summary, OneWindowMode oneWindow,", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFence_Finds_AMissingMode_AndAnUncheckedChecked()
    {
        const string source = """
            public sealed class Sample
            {
                public Sample()
                {
                    Command = new RelayCommand(p => LaunchAccountAsync(Row(p)));
                }

                private async Task<int> LaunchAccountAsync(AccountSummary? summary, OneWindowMode oneWindow)
                {
                    // LaunchAccountAsync(commented) is not a call.
                    return 0;
                }

                private async Task<(int, int)> StartMainAsync()
                {
                    await LaunchAccountAsync(main, OneWindowMode.Checked);
                }

                private Task ReleaseBatchAsync() => LaunchAccountAsync(row, OneWindowMode.Checked, new LaunchTarget.Home());
            }
            """;

        var calls = CallsIn(source);

        Assert.Equal(["Sample", "StartMainAsync", "ReleaseBatchAsync"], calls.Select(c => c.Method));
        Assert.Collection(Problems(calls),
            p => Assert.StartsWith("Sample: passes no OneWindowMode", p),
            p => Assert.StartsWith("StartMainAsync: passes Checked", p));
    }
}
