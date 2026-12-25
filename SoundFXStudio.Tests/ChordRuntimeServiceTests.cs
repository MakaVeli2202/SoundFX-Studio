using SoundFXStudio.Models;
using SoundFXStudio.Services;
using Xunit;

namespace SoundFXStudio.Tests;

public class ChordRuntimeServiceTests
{
    [Fact]
    public async Task SingleKey_NotPartOfChord_FiresOnKeyDown()
    {
        var config = BuildConfig(out var profile, out var actionA, out var _, out var _);
        config.Settings.SimultaneousPressTimeoutMs = 50;
        profile.Assignments.Add(new KeyAssignment { KeyId = "S", ActionId = actionA.Id, HotkeyText = "S" });

        var executions = new List<Guid>();
        var fired = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = CreateService(config, executions, fired);

        await service.HandleKeyDownAsync("S");
        await fired.Task.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(new[] { actionA.Id }, executions);
    }

    [Fact]
    public async Task TwoKeysHeldTogether_NoChord_FiresNothing()
    {
        var config = BuildConfig(out var profile, out var actionA, out var actionB, out var _);
        config.Settings.SimultaneousPressTimeoutMs = 50;
        profile.Assignments.Add(new KeyAssignment { KeyId = "A", ActionId = actionA.Id, HotkeyText = "A" });
        profile.Assignments.Add(new KeyAssignment { KeyId = "D", ActionId = actionB.Id, HotkeyText = "D" });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("A");
        await service.HandleKeyDownAsync("D");
        await service.HandleKeyUpAsync("D");
        await service.HandleKeyUpAsync("A");
        await Task.Delay(200);

        Assert.Empty(executions);
    }

    [Fact]
    public async Task SequentialDistinctKeys_NoOverlap_FireOwnActions()
    {
        var config = BuildConfig(out var profile, out var actionA, out var actionB, out var _);
        config.Settings.SimultaneousPressTimeoutMs = 50;
        profile.Assignments.Add(new KeyAssignment { KeyId = "A", ActionId = actionA.Id, HotkeyText = "A" });
        profile.Assignments.Add(new KeyAssignment { KeyId = "D", ActionId = actionB.Id, HotkeyText = "D" });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("A");
        await service.HandleKeyUpAsync("A");
        await Task.Delay(200);
        await service.HandleKeyDownAsync("D");
        await service.HandleKeyUpAsync("D");
        await Task.Delay(200);

        Assert.Equal(new[] { actionA.Id, actionB.Id }, executions);
    }

    [Fact]
    public async Task ChordableKey_Alone_FiresSingleAfterTimeout()
    {
        var config = BuildConfig(out var profile, out var actionA, out var actionB, out var _);
        config.Settings.ChordTimeoutMs = 50;
        profile.Assignments.Add(new KeyAssignment { KeyId = "A", ActionId = actionA.Id, HotkeyText = "A" });
        profile.KeyChords.Add(new KeyChord { Name = "A + D", ActionId = actionB.Id, Keys = { "A", "D" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("A");
        await service.HandleKeyUpAsync("A");
        await Task.Delay(200);

        Assert.Equal(new[] { actionA.Id }, executions);
    }

    [Fact]
    public async Task ChordableKey_Alone_WithNoSingleBinding_FiresNothing()
    {
        var config = BuildConfig(out var profile, out var _, out var actionB, out var _);
        config.Settings.ChordTimeoutMs = 50;
        profile.KeyChords.Add(new KeyChord { Name = "H + T", ActionId = actionB.Id, Keys = { "H", "T" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("H");
        await service.HandleKeyUpAsync("H");
        await Task.Delay(200);

        Assert.Empty(executions);
    }

    [Fact]
    public async Task Chord_WinsOverSingleKey_WhenBothPressed()
    {
        var config = BuildConfig(out var profile, out var actionA, out var actionB, out var _);
        profile.Assignments.Add(new KeyAssignment { KeyId = "S", ActionId = actionA.Id, HotkeyText = "S" });
        profile.KeyChords.Add(new KeyChord { Name = "S + W", ActionId = actionB.Id, Keys = { "S", "W" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("S");
        await service.HandleKeyDownAsync("W");
        await service.HandleKeyUpAsync("W");
        await service.HandleKeyUpAsync("S");

        Assert.Equal(new[] { actionB.Id }, executions);
    }

    [Fact]
    public async Task SequentialChord_TapFirstThenTapSecond_FiresChord()
    {
        var config = BuildConfig(out var profile, out var _, out var actionB, out var _);
        config.Settings.ChordTimeoutMs = 200;
        profile.KeyChords.Add(new KeyChord { Name = "A + D", ActionId = actionB.Id, Keys = { "A", "D" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("A");
        await service.HandleKeyUpAsync("A");
        await service.HandleKeyDownAsync("D");
        await service.HandleKeyUpAsync("D");

        Assert.Equal(new[] { actionB.Id }, executions);
    }

    [Fact]
    public async Task ThreeKeyChord_WinsOverTwoKeyChord_AndSingleKey()
    {
        var config = BuildConfig(out var profile, out var actionA, out var actionB, out var actionC);
        profile.Assignments.Add(new KeyAssignment { KeyId = "Q", ActionId = actionA.Id, HotkeyText = "Q" });
        profile.KeyChords.Add(new KeyChord { Name = "Q + E", ActionId = actionB.Id, Keys = { "Q", "E" } });
        profile.KeyChords.Add(new KeyChord { Name = "Q + E + R", ActionId = actionC.Id, Keys = { "Q", "E", "R" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("Q");
        await service.HandleKeyDownAsync("E");
        await service.HandleKeyDownAsync("R");
        await service.HandleKeyUpAsync("R");
        await service.HandleKeyUpAsync("E");
        await service.HandleKeyUpAsync("Q");

        Assert.Equal(new[] { actionC.Id }, executions);
    }

    [Fact]
    public async Task RealConfigAssignment_WithLayoutSuffixedKeyIdAndHotkeyText_FiresOnKeyDown()
    {
        var config = BuildConfig(out var profile, out var actionA, out var _, out var _);
        config.Settings.SimultaneousPressTimeoutMs = 50;
        profile.Assignments.Add(new KeyAssignment
        {
            KeyId = "A-3-1_75",
            HotkeyText = "A",
            ActionId = actionA.Id
        });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("A");
        await Task.Delay(200);

        Assert.Equal(new[] { actionA.Id }, executions);
    }

    [Fact]
    public async Task Chord_FiresOncePerPressCycle()
    {
        var config = BuildConfig(out var profile, out var _, out var actionB, out var _);
        profile.KeyChords.Add(new KeyChord { Name = "S + W", ActionId = actionB.Id, Keys = { "S", "W" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("S");
        await service.HandleKeyDownAsync("W");
        await service.HandleKeyUpAsync("W");
        await service.HandleKeyUpAsync("S");
        await service.HandleKeyDownAsync("S");
        await service.HandleKeyDownAsync("W");
        await service.HandleKeyUpAsync("W");
        await service.HandleKeyUpAsync("S");

        Assert.Equal(new[] { actionB.Id, actionB.Id }, executions);
    }

    [Fact]
    public async Task TwoSinglesPlusSharedChord_IAndC_FiresChord()
    {
        var config = BuildConfig(out var profile, out var actionI, out var actionC, out var actionChord);
        profile.Assignments.Add(new KeyAssignment { KeyId = "I", ActionId = actionI.Id, HotkeyText = "I" });
        profile.Assignments.Add(new KeyAssignment { KeyId = "C", ActionId = actionC.Id, HotkeyText = "C" });
        profile.KeyChords.Add(new KeyChord { Name = "I + C", ActionId = actionChord.Id, Keys = { "I", "C" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("I");
        await service.HandleKeyDownAsync("C");
        await service.HandleKeyUpAsync("C");
        await service.HandleKeyUpAsync("I");

        Assert.Equal(new[] { actionChord.Id }, executions);
    }

    [Fact]
    public async Task SameKeyDoubleTap_UsesDistinctChordAction()
    {
        var config = BuildConfig(out var profile, out var actionSingle, out var actionDouble, out var _);
        config.Settings.ChordTimeoutMs = 200;
        profile.Assignments.Add(new KeyAssignment { KeyId = "K", ActionId = actionSingle.Id, HotkeyText = "K" });
        profile.KeyChords.Add(new KeyChord { Name = "K + K", ActionId = actionDouble.Id, Keys = { "K", "K" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("K");
        await service.HandleKeyUpAsync("K");
        await Task.Delay(50);
        await service.HandleKeyDownAsync("K");
        await service.HandleKeyUpAsync("K");
        await Task.Delay(200);

        Assert.Equal(new[] { actionDouble.Id }, executions);
    }

    [Fact]
    public async Task Chord_FiresRegardlessOfPressOrder()
    {
        var config = BuildConfig(out var profile, out var _, out var actionB, out var _);
        profile.KeyChords.Add(new KeyChord { Name = "E + D", ActionId = actionB.Id, Keys = { "E", "D" } });

        var executions = new List<Guid>();
        var service = CreateService(config, executions);

        await service.HandleKeyDownAsync("D");
        await service.HandleKeyDownAsync("E");
        await service.HandleKeyUpAsync("E");
        await service.HandleKeyUpAsync("D");

        Assert.Equal(new[] { actionB.Id }, executions);
    }

    private static ChordRuntimeService CreateService(AppConfig config, List<Guid> executions, TaskCompletionSource? fired = null)
    {
        return new ChordRuntimeService(
            () => config,
            token => config.Profiles.SelectMany(profile => profile.Assignments).FirstOrDefault(assignment =>
                string.IsNullOrWhiteSpace(assignment.ChordKey)
                && (string.Equals(assignment.KeyId, token, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(assignment.HotkeyText, token, StringComparison.OrdinalIgnoreCase))),
            assignment =>
            {
                if (assignment.ActionId is Guid actionId)
                {
                    executions.Add(actionId);
                    fired?.TrySetResult();
                }

                return Task.CompletedTask;
            },
            actionId =>
            {
                executions.Add(actionId);
                return Task.CompletedTask;
            });
    }

    private static AppConfig BuildConfig(out Profile profile, out ActionDefinition actionA, out ActionDefinition actionB, out ActionDefinition actionC)
    {
        var config = new AppConfig();
        profile = new Profile { Name = "Default" };
        config.Profiles.Add(profile);
        config.ActiveProfileId = profile.Id;

        actionA = new ActionDefinition { Name = "Action A", Type = ActionType.Sound };
        actionB = new ActionDefinition { Name = "Action B", Type = ActionType.Sound };
        actionC = new ActionDefinition { Name = "Action C", Type = ActionType.Sound };
        config.Actions.Add(actionA);
        config.Actions.Add(actionB);
        config.Actions.Add(actionC);

        return config;
    }
}
