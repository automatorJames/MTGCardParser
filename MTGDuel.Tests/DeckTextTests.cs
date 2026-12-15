using MTGDuel.Server.Decks;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Reading pasted decklists however they're written (<see cref="DeckText"/>), against a small fixed set of names.</summary>
public sealed class DeckTextTests
{
    static readonly string[] Known = ["Lightning Bolt", "Mountain", "Counterspell", "Island", "Fire // Ice", "1996 World Champion", "Goblin Guide", "Kird Ape", "Ach! Hans, Run!"];

    static string Resolve(string name)
    {
        static string Loose(string s) => new(s.ToLowerInvariant().Replace(" // ", "/").Where(char.IsLetterOrDigit).ToArray());
        return Known.FirstOrDefault(x => Loose(x) == Loose(name) || (x.Contains(" // ") && Loose(x[..x.IndexOf(" // ")]) == Loose(name)));
    }

    static ParsedDeckText Read(string text, bool blank = true) => DeckText.Parse(text, Resolve, _ => ["Lightning Bolt"], blank);

    static int InMain(ParsedDeckText deck, string name) => deck.Main.Where(x => x.Name == name).Sum(x => x.Count);
    static int Side(ParsedDeckText deck, string name) => deck.Sideboard.Where(x => x.Name == name).Sum(x => x.Count);

    [Theory]
    [InlineData("4 Lightning Bolt")]
    [InlineData("4x Lightning Bolt")]
    [InlineData("4 x Lightning Bolt")]
    [InlineData("4X Lightning Bolt")]
    [InlineData("x4 Lightning Bolt")]
    [InlineData("Lightning Bolt x4")]
    [InlineData("Lightning Bolt x 4")]
    [InlineData("Lightning Bolt 4x")]
    [InlineData("Lightning Bolt (x4)")]
    [InlineData("Lightning Bolt (4)")]
    [InlineData("Lightning Bolt [4]")]
    [InlineData("Lightning Bolt *4")]
    [InlineData("Lightning Bolt - 4")]
    [InlineData("Lightning Bolt 4")]
    [InlineData("4 - Lightning Bolt")]
    [InlineData("4: Lightning Bolt")]
    [InlineData("- 4 Lightning Bolt")]
    [InlineData("• 4x Lightning Bolt")]
    [InlineData("* Lightning Bolt x4")]
    [InlineData("  4   Lightning   Bolt  ")]
    [InlineData("4 lightning bolt")]
    [InlineData("4 LIGHTNING BOLT")]
    [InlineData("4 Lightning Bolt (M10) 146")]
    [InlineData("4 Lightning Bolt (m10) 146 *F*")]
    [InlineData("4 Lightning Bolt [M10]")]
    [InlineData("4 Lightning Bolt [M10:146]")]
    [InlineData("4 Lightning Bolt #146")]
    [InlineData("4 Lightning Bolt | M10 | 146")]
    [InlineData("1) 4 Lightning Bolt")]
    [InlineData("4x \"Lightning Bolt\"")]
    public void ReadsACountAnywhere(string line)
    {
        var deck = Read(line);
        Assert.Empty(deck.Unknown);
        Assert.Equal(4, InMain(deck, "Lightning Bolt"));
    }

    [Theory]
    [InlineData("Lightning Bolt")]
    [InlineData("- Lightning Bolt")]
    [InlineData("Lightning Bolt (M10) 146")]
    public void ANameAloneIsOne(string line) => Assert.Equal(1, InMain(Read(line), "Lightning Bolt"));

    [Fact]
    public void ANameThatStartsWithANumberIsTheName()
    {
        Assert.Equal(1, InMain(Read("1996 World Champion"), "1996 World Champion"));
        Assert.Equal(2, InMain(Read("2 1996 World Champion"), "1996 World Champion"));
    }

    [Fact]
    public void SplitCardsAndPunctuationMatchLoosely()
    {
        var deck = Read("2 Fire/Ice\n1 Fire // Ice\n1 Fire\n3 Ach Hans Run\n4 Kird Ape");
        Assert.Equal(4, InMain(deck, "Fire // Ice"));
        Assert.Equal(3, InMain(deck, "Ach! Hans, Run!"));
        Assert.Empty(deck.Unknown);
    }

    [Fact]
    public void RepeatedLinesAddUp() => Assert.Equal(4, InMain(Read("2 Lightning Bolt\n2 Lightning Bolt"), "Lightning Bolt"));

    [Fact]
    public void SideboardHeadersAndPrefixes()
    {
        var deck = Read("Deck\n4 Lightning Bolt\n20 Mountain\nSideboard\n3 Counterspell\nSB: 2 Island");
        Assert.Equal(4, InMain(deck, "Lightning Bolt"));
        Assert.Equal(3, Side(deck, "Counterspell"));
        Assert.Equal(2, Side(deck, "Island"));
        foreach (var header in new[] { "Sideboard (15)", "SIDEBOARD:", "// Sideboard", "Sideboard - 3", "SB", "# Sideboard" })
            Assert.Equal(3, Side(Read($"4 Lightning Bolt\n{header}\n3 Counterspell"), "Counterspell"));
    }

    [Fact]
    public void CategoryHeadersAreSkipped()
    {
        var deck = Read("Creatures (4)\n4 Goblin Guide\n\nInstants (4)\n4 Lightning Bolt\n\nLands: 20\n20 Mountain");
        Assert.Empty(deck.Unknown);
        Assert.Empty(deck.Sideboard);
        Assert.Equal(28, deck.Main.Sum(x => x.Count));
    }

    [Fact]
    public void ArenaExportWithItsAboutSection()
    {
        var deck = Read("About\nName Burn\n\nDeck\n4 Lightning Bolt (M10) 146\n20 Mountain (ZEN) 240\n\nSideboard\n3 Counterspell (MH2) 267");
        Assert.Empty(deck.Unknown);
        Assert.Equal(24, deck.Main.Sum(x => x.Count));
        Assert.Equal(3, Side(deck, "Counterspell"));
    }

    [Fact]
    public void MtgoExportsSideboardIsAfterTheBlankLine()
    {
        var deck = Read("4 Lightning Bolt\n20 Mountain\n4 Goblin Guide\n\n3 Counterspell\n2 Island");
        Assert.Equal(28, deck.Main.Sum(x => x.Count));
        Assert.Equal(5, deck.Sideboard.Sum(x => x.Count));
        Assert.Single(deck.Notes);
    }

    [Fact]
    public void BlankLinesBetweenManyGroupsDontMakeASideboard()
    {
        var deck = Read("4 Goblin Guide\n\n4 Lightning Bolt\n\n20 Mountain");
        Assert.Empty(deck.Sideboard);
        Assert.Equal(28, deck.Main.Sum(x => x.Count));
    }

    [Fact]
    public void ABigSecondHalfIsntASideboard() => Assert.Empty(Read("4 Lightning Bolt\n\n20 Mountain").Sideboard);

    [Fact]
    public void ANetDeckFilesBlankLinesDontMakeASideboard() => Assert.Empty(Read("4 Lightning Bolt\n20 Mountain\n\n3 Counterspell", blank: false).Sideboard);

    [Fact]
    public void CommentsAndBlankNoiseAreIgnored()
    {
        var deck = Read("# Burn by someone\n// a comment\n-- another\n\n\n4 Lightning Bolt\n﻿\n");
        Assert.Empty(deck.Unknown);
        Assert.Equal(4, InMain(deck, "Lightning Bolt"));
    }

    [Fact]
    public void UnknownLinesKeepTheirCountAndSuggestions()
    {
        var deck = Read("4 Lightnig Bolt\n2 Mountain");
        var unknown = Assert.Single(deck.Unknown);
        Assert.Equal("Lightnig Bolt", unknown.Name);
        Assert.Equal(4, unknown.Count);
        Assert.Equal(1, unknown.Line);
        Assert.Equal(["Lightning Bolt"], unknown.Suggestions);
        Assert.Equal(2, InMain(deck, "Mountain"));
    }

    [Fact]
    public void UnknownInTheSideboardIsMarkedSo() => Assert.True(Assert.Single(Read("4 Lightning Bolt\nSideboard\n2 Nonsense Card").Unknown).Sideboard);
}
