using ROROROblox.Core.Diagnostics;
using System.IO;
using ROROROblox.App.ViewModels;
using ROROROblox.Core;
using ROROROblox.Core.StreamerMode;

namespace ROROROblox.Tests;

/// <summary>A streamer-identity provider a test can flip: off until asked, masks every account when on.</summary>
internal sealed class ToggleStreamerIdentity : IStreamerIdentityProvider
{
    public bool IsActive { get; private set; }

    public event EventHandler? Changed;

    public DisplayIdentity ForAccount(Guid accountId, string realName, string realAvatarUrl)
        => IsActive ? new($"Masked{accountId.ToString("N")[..6]}", string.Empty) : new(realName, realAvatarUrl);

    public DisplayIdentity ForFriend(long robloxUserId, string realName, string realAvatarUrl)
        => IsActive ? new($"MaskedFriend{robloxUserId}", string.Empty) : new(realName, realAvatarUrl);

    public Task SetActiveAsync(bool active)
    {
        IsActive = active;
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    public Task InitializeAsync(IReadOnlyCollection<(Guid accountId, StreamerIdentity identity)> accountIdentities) => Task.CompletedTask;

    public Task RerollAsync(string identityKey) => Task.CompletedTask;

    public Task RerollAllAsync() => Task.CompletedTask;
}

/// <summary>#359: text composed while streamer mode was off must not survive turning it on.</summary>
public class StreamerBannerMaskTests
{
    [Fact]
    public async Task AddWithStreamerModeOff_ThenTurnItOn_TheBannerNoLongerNamesTheAccount()
    {
        var streamer = new ToggleStreamerIdentity();
        var (vm, _, _, path) = MainViewModelTests.Build(
            cookieCapture: new StubCapture(new CookieCaptureResult.Success("FAKE-COOKIE", 555, "RealPersonName")),
            streamerIdentity: streamer);
        try
        {
            await vm.AddAccountAsync();
            Assert.Contains("RealPersonName", vm.StatusBanner);

            await streamer.SetActiveAsync(true);

            Assert.DoesNotContain("RealPersonName", vm.StatusBanner);
        }
        finally { Delete(path); }
    }

    [Fact]
    public async Task ReauthAsADifferentAccount_WithStreamerModeOn_DoesNotPrintThatAccountsName()
    {
        var streamer = new ToggleStreamerIdentity();
        await streamer.SetActiveAsync(true);
        var (vm, store, _, path) = MainViewModelTests.Build(
            cookieCapture: new StubCapture(new CookieCaptureResult.Success("FAKE-COOKIE", 999, "IntruderRealName")),
            streamerIdentity: streamer);
        try
        {
            var row = new AccountSummary(await store.AddAsync("RowRealName", "", "c")) { RobloxUserId = 111 };
            row.AttachIdentityProvider(streamer);
            vm.Accounts.Add(row);

            await vm.ReauthenticateAsync(row);

            Assert.Contains(row.RenderName, vm.StatusBanner);
            Assert.DoesNotContain("IntruderRealName", vm.StatusBanner);
        }
        finally { Delete(path); }
    }

    [Fact]
    public async Task StreamerModeTurnedOnAtTheFlaggedAsk_TheFollowProgressBannerDoesNotNameTheFollowedAccount()
    {
        var streamer = new ToggleStreamerIdentity();
        var (vm, store, _, path) = MainViewModelTests.Build(
            new MainViewModelTests.RecordingSuccessLauncher(), streamerIdentity: streamer);
        try
        {
            var (_, alt) = await FlaggedLaunchTests.SeedAsync(vm, store, mainInGame: false);
            var friend = new AccountSummary(await store.AddAsync("FollowedRealName", "", "c3")) { RobloxUserId = 333 };
            vm.Accounts.Add(friend);
            foreach (var row in vm.Accounts) { row.AttachIdentityProvider(streamer); }
            alt.IsSelected = true;
            friend.IsSelected = false;
            vm.ApplyPresence(new AccountPresenceEventArgs(friend.Id, UserPresenceType.InGame, 7, "Game",
                DateTimeOffset.UtcNow, new ServerInstance(7, "job-7")));
            vm.AnchorWait = TimeSpan.FromMilliseconds(20);
            var banners = new List<string>();
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.StatusBanner)) { banners.Add(vm.StatusBanner); }
            };
            vm.FlaggedLaunchPrompt = _ =>
            {
                streamer.SetActiveAsync(true).GetAwaiter().GetResult(); // the tray menu, while the dialog is up
                return new FlaggedLaunchChoice.FollowAccount(333);
            };

            await vm.SquadLaunchAsync(new LaunchTarget.PrivateServer(5, "code", PrivateServerCodeKind.LinkCode))
                .WaitAsync(TimeSpan.FromSeconds(30));

            Assert.Contains(banners, b => b.Contains(friend.RenderName));
            Assert.DoesNotContain(banners, b => b.Contains("FollowedRealName"));
        }
        finally { Delete(path); }
    }

    private static void Delete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
    }

    private sealed class StubCapture(CookieCaptureResult result) : ICookieCapture
    {
        public Task<CookieCaptureResult> CaptureAsync() => Task.FromResult(result);
    }
}
