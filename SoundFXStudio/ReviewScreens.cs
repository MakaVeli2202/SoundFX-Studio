using System.IO;
using System.Windows;
using System.Windows.Controls;
using SoundFXStudio.Infrastructure;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SoundFXStudio;

internal static class ReviewScreens
{
    private sealed class Fixture : ObservableObject, IStudioNavigation
    {
        private string _page = "", _section = "";
        public string CurrentPage { get => _page; set => SetProperty(ref _page, value); }
        public string SettingsSection { get => _section; set => SetProperty(ref _section, value); }
        public string CurrentInputDevice => "Studio microphone";
        public string CurrentOutputDevice => "USB headphones";
        public string IsSoundboardActiveText => "Off";
        public Brush IsSoundboardActiveColor => Brushes.LightSteelBlue;
        public string StatusText => "Preview   ·   Sample devices";
        public string[] KeyboardLayoutOptions => ["Automatic", "English US", "English UK", "German"];
        public string KeyboardLayout { get; set; } = "Automatic";
        public string EffectiveKeyboardLayout => "English US";
        public object[] Categories => [new { Name = "All sounds" }];
        public string SelectedCategoryFilter { get; set; } = "All sounds";
        public System.Collections.ObjectModel.ObservableCollection<object> SoundsView { get; } = new();
        public string SearchText { get; set; } = "";
        public double KeyboardWindowScale { get; set; }
        public int MasterVolumePercent { get; set; }
        public double FormantShift { get; set; }
    }

    private static void Click(Window window, string name)
    {
        var button = (Button)window.FindName(name);
        if (!button.IsEnabled) throw new InvalidOperationException(name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    internal static void Capture()
    {
        Directory.CreateDirectory("screens");
        foreach (var (width, height) in new[] { (1366, 900), (1024, 720) })
        {
            var window = new MainWindow(reviewOnly: true);
            var view = (FrameworkElement)window.Content;
            var size = new Size(width, height);
            var state = new Fixture { KeyboardWindowScale = 1, MasterVolumePercent = 80, FormantShift = 1 };
            window.DataContext = state;
            window.KeybindHoldModeCombo.SelectedIndex = 0;
            foreach (var (combo, label) in new[] { (window.SpeakersComboBox, state.CurrentOutputDevice),
                (window.MicrophoneComboBox, state.CurrentInputDevice), (window.VoiceChangerPresetCombo, "Natural") })
            {
                combo.ItemsSource = new[] { new { Name = label } };
                combo.SelectedIndex = 0;
            }
            window.PresetSummaryText.Text = "Clean voice";
            var hashes = new HashSet<string>();
            foreach (var section in new[] { "Home", "Effects", "SoundLibrary", "LibrarySamples", "General", "UpdateCurrent", "UpdateError", "UpdateAvailable", "UpdateProgress", "UpdateVerified", "UpdateCanceled", "Audio", "Keybinds", "Tools", "Calibration", "Advanced", "Editor" })
            {
                var page = section == "LibrarySamples" ? "SoundLibrary" : section is "Home" or "Effects" or "SoundLibrary" ? section : "Settings";
                if (section.StartsWith("Update"))
                {
                    if (state.SettingsSection != "General") throw new InvalidOperationException();
                    var tag = section == "UpdateCurrent" ? "v1.0.10" : "v9.0.0";
                    var json = System.Text.Json.JsonSerializer.Serialize(new {
                        tag_name = tag, draft = false, prerelease = false,
                        assets = new[] { new { name = "SoundFXStudio-Setup.exe", state = "uploaded", size = 123,
                            digest = "sha256:" + new string('a',64),
                            browser_download_url = $"https://github.com/MakaVeli2202/SoundFX-Studio/releases/download/{tag}/SoundFXStudio-Setup.exe" } }
                    });
                    window.CheckRelease = _ => Task.FromResult(Services.StudioUpdate.Parse(section == "UpdateError" ? "{}" : json));
                    if (section == "UpdateCanceled") Click(window, "UpdateCancel");
                    else if (section == "UpdateProgress") window.UpdateDisplay("Downloading v9.0.0 · 52%", "", true);
                    else
                    {
                        if (section == "UpdateVerified")
                        {
                            window.Fetch = (_, _, _) => Task.FromResult(Path.GetTempFileName());
                            window.UpdateAction.IsEnabled = true;
                        }
                        Click(window, "UpdateAction");
                    }
                    var expected = section switch {
                        "UpdateCurrent" => "Up to date", "UpdateError" => "unavailable",
                        "UpdateAvailable" => "9.0.0 available", "UpdateProgress" => "52%",
                        "UpdateVerified" => "verified", _ => "Canceled"
                    };
                    if (!window.UpdateStatus.Text.Contains(expected)) throw new InvalidOperationException(section);
                }
                else if (section != "Editor")
                {
                    if (section == "LibrarySamples")
                    {
                        foreach (var (name, category, key) in new[] { ("Applause", "Crowd", "F1"), ("Doorbell", "Home", "F2"), ("Rain", "Ambience", "F3") })
                            state.SoundsView.Add(new { Name = name, Category = category, AssignedKeyLabel = key, ImagePath = (string?)null });
                    }
                    Click(window, "Nav" + page);
                    if (page == "Settings") Click(window, "SettingsSection" + section + "Button");
                    if (state.CurrentPage != page || (page == "Settings" && state.SettingsSection != section))
                        throw new InvalidOperationException($"Navigation failed at {section}");
                }
                if (section == "Editor")
                {
                    var folder = Directory.CreateTempSubdirectory("SoundFX-review-");
                    var config = new Services.ConfigService(appFolder: folder.FullName);
                    var editor = new Views.Dialogs.KeyboardCalibrationWindow(config);
                    view = (FrameworkElement)editor.Content;
                    view.Measure(size);
                    view.Arrange(new Rect(size));
                    view.UpdateLayout();
                    editor.ApplyZoom();
                    editor.UpdateOverlayPreview();
                    if (editor.PreviewKeyUnit != 34 || editor.PreviewOffsetY < 250)
                        throw new InvalidOperationException("Fresh profile did not load the keyboard artwork alignment");
                    Click(editor, "ZoomIn");
                    if (editor.ZoomLevel <= 100) throw new InvalidOperationException("Zoom failed");
                    Click(editor, "FitPreview");
                    if (editor.ZoomLevel != 100) throw new InvalidOperationException("Fit failed");
                    var original = editor.PreviewOffsetX;
                    Click(editor, "NudgeRight");
                    if (editor.PreviewOffsetX <= original || editor.AlignmentState.Text != "Unsaved changes")
                        throw new InvalidOperationException("Nudge failed");
                    var target = editor.PreviewOffsetX;
                    Click(editor, "SaveAlignment");
                    if (editor.AlignmentState.Text != "Alignment saved" ||
                        Math.Abs(config.Load().Settings.KeyboardCalibration.OffsetX - target) > 0.001)
                        throw new InvalidOperationException("Saved offsets did not round-trip");
                    Click(editor, "NudgeLeft");
                    if (editor.PreviewOffsetX >= target || editor.AlignmentState.Text != "Unsaved changes")
                        throw new InvalidOperationException("Reverse nudge failed");
                    Click(editor, "SaveAlignment");
                    if (Math.Abs(config.Load().Settings.KeyboardCalibration.OffsetX - editor.PreviewOffsetX) > 0.001)
                        throw new InvalidOperationException("Second save failed");
                    folder.Delete(true);
                }
                view.Measure(size);
                view.Arrange(new Rect(size));
                view.UpdateLayout();
                var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                image.Render(view);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                var bytes = stream.ToArray();
                var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
                if (bytes.Length < 15000 || !hashes.Add(hash))
                    throw new InvalidOperationException($"Empty or duplicate screen {section} at {width}");
                File.WriteAllBytes($"screens/{width}-{section}.png", bytes);
            }
        }
    }
}
