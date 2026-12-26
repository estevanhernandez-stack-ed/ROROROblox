using System;
using System.Collections.Generic;
using ROROROblox.Core;
using ROROROblox.Core.Diagnostics;
using Xunit;

namespace ROROROblox.Tests;

public class MutexContestedWatcherTests
{
    private sealed class FakeMutex : IMutexHolder
    {
        public bool Held;
        public NameHolder Holder = NameHolder.None;
        public string MutexName => @"Local\fake";
        public bool IsHeld => Held;
        public bool IsHeldElsewhere() => Holder != NameHolder.None;
        public NameHolder HeldElsewhereBy() => Holder;
        public bool Acquire() { Held = true; return true; }
        public void Release() { Held = false; }
        public event System.EventHandler? MutexLost { add { } remove { } }
    }

    [Theory]
    [InlineData(NameHolder.None, false)]
    [InlineData(NameHolder.CompatibleTool, false)] // a shared lock: multi-instance works
    [InlineData(NameHolder.Roblox, true)]
    public void Poll_ContestedOnlyWhenRobloxHoldsTheName(NameHolder holder, bool contested)
    {
        var watcher = new MutexContestedWatcher(new FakeMutex { Holder = holder });
        var fires = new List<bool>();
        watcher.ContestedChanged += (_, c) => fires.Add(c);

        watcher.Poll();

        Assert.Equal(contested ? new[] { true } : Array.Empty<bool>(), fires);
    }

    [Fact]
    public void Poll_ContestedWhenNotHeldAndHeldElsewhere_FiresTrueOnce()
    {
        var mutex = new FakeMutex { Held = false, Holder = NameHolder.Roblox };
        var watcher = new MutexContestedWatcher(mutex);
        var fires = new List<bool>();
        watcher.ContestedChanged += (_, c) => fires.Add(c);

        watcher.Poll();
        watcher.Poll(); // still contested → no repeat (edge-triggered)

        Assert.Equal(new[] { true }, fires);
    }

    [Fact]
    public void Poll_WhileWeHoldIt_NeverContested()
    {
        var mutex = new FakeMutex { Held = true, Holder = NameHolder.Roblox }; // held-elsewhere ignored while we hold
        var watcher = new MutexContestedWatcher(mutex);
        var fires = new List<bool>();
        watcher.ContestedChanged += (_, c) => fires.Add(c);

        watcher.Poll();

        Assert.Empty(fires);
    }

    [Fact]
    public void Poll_ContestedThenFreed_FiresTrueThenFalse()
    {
        var mutex = new FakeMutex { Held = false, Holder = NameHolder.Roblox };
        var watcher = new MutexContestedWatcher(mutex);
        var fires = new List<bool>();
        watcher.ContestedChanged += (_, c) => fires.Add(c);

        watcher.Poll();                    // true
        mutex.Holder = NameHolder.None;
        watcher.Poll();                    // false (re-arm)
        mutex.Holder = NameHolder.Roblox;
        watcher.Poll();                    // true again

        Assert.Equal(new[] { true, false, true }, fires);
    }
}
