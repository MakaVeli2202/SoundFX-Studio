using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Text;

namespace SoundFXStudio.Services;

public sealed class StudioUpdate
{
    const string Repo = "MakaVeli2202/SoundFX-Studio";
    const string Asset = "SoundFXStudio-Setup.exe";
    static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
        { MaxResponseContentBufferSize = 1024 * 1024 };
    static StudioUpdate() => Client.DefaultRequestHeaders.UserAgent.ParseAdd("SoundFXStudio/1");
    public static Version Current => Version.Parse(typeof(StudioUpdate).Assembly.GetName().Version!.ToString(3));
    public Version Target { get; }
    readonly string url, hash;
    readonly long size;
    private StudioUpdate(Version target, string url, string hash, long size)
        => (Target, this.url, this.hash, this.size) = (target, url, hash, size);

    public static async Task<StudioUpdate> Check(CancellationToken token)
        => Parse(await Client.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest", token));

    public static StudioUpdate Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString()!;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()
            || !Regex.IsMatch(tag, @"^v(0|[1-9][0-9]*)(\.(0|[1-9][0-9]*)){2}\z"))
            throw new InvalidDataException();
        var asset = root.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == Asset);
        var url = $"https://github.com/{Repo}/releases/download/{tag}/{Asset}";
        var size = asset.GetProperty("size").GetInt64();
        var digest = asset.GetProperty("digest").GetString()!;
        if (size is <= 0 or > 268435456 || asset.GetProperty("state").GetString() != "uploaded"
            || asset.GetProperty("browser_download_url").GetString() != url
            || !Regex.IsMatch(digest, @"^sha256:[a-f0-9]{64}\z")) throw new InvalidDataException();
        return new(Version.Parse(tag[1..]), url, digest[7..], size);
    }

    public async Task<string> Download(Action<int> progress, CancellationToken token)
    {
        var uri = new Uri(url);
        for (int i = 0; i < 4; i++)
        {
            using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                uri = response.Headers.Location ?? throw new InvalidDataException();
                if (uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo != "" ||
                    uri.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                    throw new InvalidDataException();
                continue;
            }
            response.EnsureSuccessStatusCode();
            using var stream = await response.Content.ReadAsStreamAsync(token);
            return await Stage(stream, progress, token);
        }
        throw new InvalidDataException();
    }

    public async Task<string> Stage(Stream input, Action<int> progress, CancellationToken token)
    {
        var path = Path.Combine(Path.GetTempPath(), $"SoundFX-{Guid.NewGuid():N}.exe");
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[131072];
            int count, last = -1;
            while ((count = await input.ReadAsync(buffer, token)) > 0)
            {
                if (output.Position + count > size) throw new InvalidDataException();
                sha.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), token);
                int percent = (int)(100 * output.Position / size);
                if (last != percent) progress(last = percent);
            }
            token.ThrowIfCancellationRequested();
            if (output.Position != size || !Convert.ToHexString(sha.GetHashAndReset()).Equals(hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
            return path;
        }
        catch { File.Delete(path); throw; }
    }

    public void InstallAfterExit(string path)
    {
        if (Target <= Current) throw new InvalidOperationException();
        using var reader = new StreamReader(typeof(StudioUpdate).Assembly.GetManifestResourceStream("Upgrade.ps1")!);
        var script = $"$parentId={Environment.ProcessId}; $target='{Target}'; $size={size}; $hash='{hash}'; $setup='{path.Replace("'", "''")}'\n" + reader.ReadToEnd();
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoProfile -NonInteractive -EncodedCommand " + encoded) { UseShellExecute = false, CreateNoWindow = true })
            ?? throw new InvalidOperationException();
    }
}
