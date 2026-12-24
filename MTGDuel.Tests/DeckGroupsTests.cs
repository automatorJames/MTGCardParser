using MTGDuel.Server.Decks;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>The setup screen's named groups of decks.</summary>
public sealed class DeckGroupsTests : IDisposable
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), "deckgroups-" + Guid.NewGuid().ToString("N"));
    DeckGroups Groups => new(Path.Combine(_folder, "deck-groups.json"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void A_group_is_kept_changed_and_deleted()
    {
        Assert.Empty(Groups.All());
        var made = Groups.Save(null, new DeckGroupInput(" DSK Curated ", ["one", "two", "One"]));
        Assert.Equal(("DSK Curated", 2), (made.Name, made.DeckIds.Count));
        // Read again from the file, as after a restart.
        Assert.Equal(["one", "two"], Assert.Single(Groups.All()).DeckIds);
        Groups.Save(made.Id, new DeckGroupInput("Curated", ["two"]));
        Assert.Equal(("Curated", "two"), (Groups.All().Single().Name, Groups.All().Single().DeckIds.Single()));
        Assert.True(Groups.Delete(made.Id));
        Assert.False(Groups.Delete(made.Id));
        Assert.Empty(Groups.All());
        Assert.Null(Groups.Save(made.Id, new DeckGroupInput("Curated", ["two"])));
    }

    [Fact]
    public void Two_groups_cant_share_a_name_and_each_needs_one()
    {
        Groups.Save(null, new DeckGroupInput("Curated", ["one"]));
        Assert.Throws<ArgumentException>(() => Groups.Save(null, new DeckGroupInput("curated", ["two"])));
        Assert.Throws<ArgumentException>(() => Groups.Save(null, new DeckGroupInput(" ", ["two"])));
    }

    [Fact]
    public void A_renamed_deck_stays_in_its_groups()
    {
        Groups.Save(null, new DeckGroupInput("Curated", ["one", "two"]));
        Groups.Save(null, new DeckGroupInput("Other", ["two"]));
        Groups.Renamed("one", "uno");
        Assert.Equal(["uno", "two"], Groups.All()[0].DeckIds);
        Assert.Equal(["two"], Groups.All()[1].DeckIds);
    }
}
