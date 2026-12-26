using SoundFXStudio.Services;
using Xunit;
using System.Text.Json;

public class UpdateTests
{
    static string Metadata(string tag = "v1.0.11", int count = 1) => JsonSerializer.Serialize(new {
        tag_name = tag, draft = false, prerelease = false,
        assets = Enumerable.Repeat(new { name = "SoundFXStudio-Setup.exe", state = "uploaded", size = 3,
            digest = "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            browser_download_url = $"https://github.com/MakaVeli2202/SoundFX-Studio/releases/download/{tag}/SoundFXStudio-Setup.exe"
        }, count)
    });

    [Theory]
    [InlineData("v1.0.11-beta")]
    [InlineData("v1.01.11")]
    [InlineData("v1.0")]
    [InlineData("v1.0.11", 0)]
    [InlineData("v1.0.11", 2)]
    public void RejectTagOrCount(string tag, int count = 1)
        => Assert.ThrowsAny<Exception>(() => StudioUpdate.Parse(Metadata(tag,count)));

    [Theory]
    [InlineData("draft\":false","draft\":true")]
    [InlineData("prerelease\":false","prerelease\":true")]
    [InlineData("MakaVeli2202","someone")]
    [InlineData("uploaded","new")]
    [InlineData("Setup.exe","wrong.exe")]
    [InlineData("sha256:","")]
    [InlineData("size\":3","size\":0")]
    public void RejectBadMetadata(string from,string to)
        => Assert.ThrowsAny<Exception>(() => StudioUpdate.Parse(Metadata().Replace(from,to)));

    [Theory]
    [InlineData("ab")]
    [InlineData("abd")]
    [InlineData("abcd")]
    public async Task RejectBadPayload(string content)
        => await Assert.ThrowsAsync<InvalidDataException>(() => StudioUpdate.Parse(Metadata()).Stage(
            new MemoryStream(System.Text.Encoding.ASCII.GetBytes(content)), _ => {}, default));

    [Fact]
    public async Task StageAndCancel()
    {
        var update = StudioUpdate.Parse(Metadata());
        var path = await update.Stage(new MemoryStream("abc"u8.ToArray()), _ => {}, default);
        try { Assert.Equal("abc", File.ReadAllText(path)); }
        finally { File.Delete(path); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => update.Stage(new MemoryStream(), _ => {}, new CancellationToken(true)));
    }
}
