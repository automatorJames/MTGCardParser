using static MTGEngine.Tests.Held;

namespace MTGEngine.Tests;

/// <summary>"As this creature enters, choose believe or doubt", "choose mirran or phyrexian", "choose ncr or legion": a choice among the card's own words, each naming the bulleted mode that's the permanent's ability while it's the one chosen (Phenomenon Investigators, Mirrodin Besieged, Battle of Hoover Dam).</summary>
public sealed class HeldChoiceWordTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void PhenomenonInvestigatorsBelievingMakesAHorrorWhenACreatureDies(int pick, bool believe)
    {
        // "• Believe — whenever a nontoken creature you control dies, create a 2/2 black horror enchantment creature token."
        var game = Started(new HeldAgent(one: _ => pick));
        var investigators = Cast(game, Cards.Named("Phenomenon Investigators"));
        Assert.Equal(Zone.Battlefield, Where(game, investigators));
        Assert.Equal(believe ? "Believe" : "Doubt", game.State.Object(investigators).Chosen("ChoiceWord"));

        var bear = Put(game, Bear(), 0);
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);

        Assert.Equal(believe ? 1 : 0, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Horror")));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void MirrodinBesiegedMakesAMyrForEachArtifactSpellOnlyWhenMirranIsChosen(int pick, int myr)
    {
        // "• Mirran — whenever you cast an artifact spell, create a 1/1 colorless myr artifact creature token."
        var game = Started(new HeldAgent(one: _ => pick));
        Cast(game, Cards.Named("Mirrodin Besieged"));

        Cast(game, new CardDefinition("Trinket", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null, [], [], []));

        Assert.Equal(myr, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Myr")));
    }
}
