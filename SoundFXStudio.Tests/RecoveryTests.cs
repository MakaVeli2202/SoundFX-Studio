using NAudio.Wave;
using SoundFXStudio.Models;
using SoundFXStudio.Services.DSP;
using System.Text.Json;
using Xunit;

namespace SoundFXStudio.Tests;

public class RecoveryTests
{
    [Fact]
    public void PreserveUnknownConfigSettingsAndPresets()
    {
        const string input = """{"Future":1,"Settings":{"Gaming":{"Spatial":true}}}""";
        var config = JsonSerializer.Deserialize<AppConfig>(input)!;
        var saved = JsonSerializer.SerializeToElement(config);
        Assert.Equal(1, saved.GetProperty("Future").GetInt32());
        Assert.True(saved.GetProperty("Settings").GetProperty("Gaming").GetProperty("Spatial").GetBoolean());
        var preset = JsonSerializer.Deserialize<VoiceChangerPreset>("""{"Name":"Custom","Extra":123}""")!;
        Assert.Equal("Custom", preset.Name);
        Assert.Equal(123, JsonSerializer.SerializeToElement(preset).GetProperty("Extra").GetInt32());
    }

    [Theory]
    [InlineData(36, 51, 417, 276, 54)]
    [InlineData(37, 37, 488, 220, 48)]
    public void MigrateOnlyOriginalKeyboardTarget(int x, int left, int top, int width, int height)
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("SoundFX-geometry-");
        try
        {
            var service = new SoundFXStudio.Services.ConfigService(appFolder: folder.FullName);
            var config = new AppConfig();
            var target = config.Settings.KeyboardCalibration;
            target.OpenKeyboardButtonX = x;
            target.OpenKeyboardButtonY = 488;
            target.OpenKeyboardButtonWidth = 220;
            target.OpenKeyboardButtonHeight = 48;
            service.Save(config);
            var result = service.Load().Settings.KeyboardCalibration;
            Assert.Equal(left, result.OpenKeyboardButtonX);
            Assert.Equal(top, result.OpenKeyboardButtonY);
            Assert.Equal(width, result.OpenKeyboardButtonWidth);
            Assert.Equal(height, result.OpenKeyboardButtonHeight);
        }
        finally { folder.Delete(true); }
    }

    private sealed class Signal(int channels) : ISampleProvider
    {
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(48000, channels);
        public int Read(float[] buffer, int offset, int count)
        {
            buffer.AsSpan(offset, channels).Fill(1.5f);
            return channels;
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(6)]
    public void BoundActiveOutputRespectShortReadsAndPreserveBypass(int channels)
    {
        var chain = new DSPChain();
        var provider = new EffectSampleProvider(new Signal(channels), chain);
        var data = Enumerable.Repeat(3f, 20).ToArray();
        Assert.Equal(channels, provider.Read(data, 2, 16));
        Assert.All(data.Skip(2).Take(channels), x => Assert.Equal(1f, x));
        Assert.Equal(3f, data[1]);
        Assert.Equal(3f, data[2 + channels]);
        chain.IsEnabled = false;
        provider.Read(data, 2, 16);
        Assert.Equal(1.5f, data[2]);
    }
}
