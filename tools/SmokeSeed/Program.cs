using ROROROblox.Core;

namespace ROROROblox.SmokeSeed;

/// <summary>
/// <c>SmokeSeed &lt;empty folder&gt;</c>: fills the folder with a made-up RoRoRo profile for the release
/// smoke. Exit 0 seeded, 1 refused (nothing written), 2 failed part-way.
/// <para>
/// Named and internal, not top-level statements, for the reason MetricSmoke's entry point gives: a
/// global <c>Program</c> here would shadow the app's own in ROROROblox.Tests.
/// </para>
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: SmokeSeed <empty folder, as a full path>");
            return 1;
        }

        // AppDataRoot.Folder with nothing configured is the real data folder, whatever RORORO_DATA_DIR
        // says: this tool never calls Configure, so the variable cannot move what counts as "real".
        try
        {
            var result = await SmokeSeeder.SeedAsync(args[0], AppDataRoot.Folder, DateTimeOffset.UtcNow).ConfigureAwait(false);
            (result.Ok ? Console.Out : Console.Error).WriteLine(result.Message);
            return result.Ok ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Seeding failed part-way: {ex.GetType().Name}: {ex.Message}");
            return 2;
        }
    }
}
