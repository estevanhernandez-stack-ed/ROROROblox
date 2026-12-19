using System.IO;

namespace ROROROblox.Core;

/// <summary>
/// The last step of a temp-then-move save, retried. On Windows the move can fail for a moment when antivirus,
/// the indexer or a backup tool still holds the destination: three <c>UnauthorizedAccessException</c>s from
/// <c>File.Move(tmp, path, overwrite: true)</c> in one night with Defender on (decision ZfHZBcB560F78HJDYI3c).
/// Ported from Ur OCR's <c>Storage/AtomicFile.cs</c> (v0.5.1, 2026-12-13), with two changes: only the move
/// is retried, because every site here has already written and flushed its temp file in its own way; and a
/// missing file or folder is not retried, because waiting cannot bring it back.
/// <para>
/// Up to <see cref="Attempts"/> tries, 10, 20, 40 … 640 ms apart: about 1.3 s before the last one, whose
/// exception reaches the caller unchanged. Every RoRoRo save outside the allow-list in
/// <c>AtomicFileFenceTests</c> goes through here.
/// </para>
/// </summary>
public static class AtomicFile
{
    internal const int Attempts = 8;

    /// <summary>Moves <paramref name="tempPath"/> over <paramref name="path"/>, retrying a held destination.</summary>
    public static void Move(string tempPath, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(tempPath, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < Attempts && IsTransient(ex))
            {
                Thread.Sleep(DelayAfter(attempt));
            }
        }
    }

    /// <summary>
    /// <see cref="Move"/> for an async save: the wait between tries does not hold a thread. Not cancellable: a
    /// save either lands or throws, as the bare move did.
    /// </summary>
    public static async Task MoveAsync(string tempPath, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(tempPath, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < Attempts && IsTransient(ex))
            {
                await Task.Delay(DelayAfter(attempt)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>10 ms after the first failed try, doubling to 640 ms.</summary>
    internal static TimeSpan DelayAfter(int attempt) => TimeSpan.FromMilliseconds(10 << Math.Min(attempt - 1, 6));

    /// <summary>A held or refused destination. A missing source or folder is an IOException too, and is not.</summary>
    internal static bool IsTransient(Exception ex) =>
        ex is UnauthorizedAccessException
        || (ex is IOException && ex is not FileNotFoundException && ex is not DirectoryNotFoundException);
}
