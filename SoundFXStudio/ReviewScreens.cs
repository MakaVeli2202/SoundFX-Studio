using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SoundFXStudio;

internal static class ReviewScreens
{
    private sealed class Fixture
    {
        public string CurrentPage { get; set; } = "";
        public string SettingsSection { get; set; } = "";
        public string SearchText { get; set; } = "";
        public double KeyboardWindowScale { get; set; }
        public int MasterVolumePercent { get; set; }
        public double FormantShift { get; set; }
    }

    internal static void Capture()
    {
        Directory.CreateDirectory("screens");
        foreach (var (width, height) in new[] { (1366, 900), (1024, 720) })
        {
            var window = new MainWindow(reviewOnly: true);
            var view = (FrameworkElement)window.Content;
            var size = new Size(width, height);
            var hashes = new HashSet<string>();
            foreach (var section in new[] { "Home", "Effects", "SoundLibrary", "General", "Audio", "Keybinds", "Tools", "Advanced" })
            {
                var page = section is "Home" or "Effects" or "SoundLibrary" ? section : "Settings";
                view.DataContext = new Fixture { CurrentPage = page, SettingsSection = section, SearchText = "",
                    KeyboardWindowScale = 1.0, MasterVolumePercent = 80, FormantShift = 1.0 };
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
