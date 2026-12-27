using Dwarf3MediaManager.Core.Models;

namespace Dwarf3MediaManager.Core.Tests;

public class UpsertSessionTests
{
    private static Session Scanned(int shotsStacked) => new()
    {
        DedupKey = "key",
        SourcePath = "source",
        ImportedPath = "imported",
        ShotsStacked = shotsStacked,
    };

    [Fact]
    public async Task Upsert_keeps_user_fields_and_updates_scanned_ones()
    {
        using var album = new TempAlbum();
        await album.Repository.UpsertSessionAsync(Scanned(1));
        var id = (await album.Repository.GetAllSessionsAsync()).Single().Id;
        await album.Repository.SetRatingAsync(id, 4);
        await album.Repository.SetTagsAsync(id, "favorite;reprocess");
        await album.Repository.SetHeroImageAsync(id, "hero.jpg");

        await album.Repository.UpsertSessionAsync(Scanned(2));

        var session = (await album.Repository.GetAllSessionsAsync()).Single();
        Assert.Equal(2, session.ShotsStacked);
        Assert.Equal(4, session.Rating);
        Assert.Equal("favorite;reprocess", session.TagsRaw);
        Assert.Equal("hero.jpg", session.HeroImagePath);
    }
}
