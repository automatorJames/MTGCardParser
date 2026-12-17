using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-three, bot misplays from harness playtests: spells cast at an empty graveyard or
/// hand (Shallow Grave, Krosan Reclamation, Lat-Nam's Legacy), Whipcorder tapping a creature already tapped, Mother of Runes
/// shielding with nothing threatening, Gemstone Mine's counter spent on mana that empties.
/// </summary>
public sealed class EngineRoundNineHundredTwentyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new ManaAdded(P0, Color.Black, 3));
        game.Emit(new ManaAdded(P0, Color.Green, 3));
        game.Emit(new ManaAdded(P0, Color.Blue, 3));
        game.Emit(new ManaAdded(P0, Color.White, 3));
        return game;
    }

    static CastSpell Cast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card);

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Shallow_grave_finds_nothing_without_a_creature_card_in_the_graveyard(bool creature, bool nothing)
    {
        var game = Started();
        Put(game, Cards.Basic("Island"), P0, Zone.Graveyard);
        if (creature)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Graveyard);
        var grave = Put(game, Cards.Named("Shallow Grave"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, Cast(game, grave)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Krosan_reclamation_finds_nothing_at_empty_graveyards(bool card, bool nothing)
    {
        var game = Started();
        if (card)
            Put(game, Cards.Basic("Island"), P1, Zone.Graveyard);
        var reclamation = Put(game, Cards.Named("Krosan Reclamation"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, Cast(game, reclamation)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Lat_nams_legacy_finds_nothing_with_no_other_card_in_hand(bool other, bool nothing)
    {
        var game = Started();
        var legacy = Put(game, Cards.Named("Lat-Nam's Legacy"), P0, Zone.Hand);
        if (other)
            Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, Cast(game, legacy)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Whipcorder_with_only_tapped_creatures_to_tap_is_pointless(bool tapped, bool pointless)
    {
        var game = Started();
        var whip = Put(game, Cards.Named("Whipcorder"), P0);
        var theirs = Put(game, Cards.Vanilla("Dryad", "{1}{G}", 1, 3), P1);
        if (tapped)
            game.Emit(new Tapped(theirs));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == whip);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, activate));
    }

    [Fact]
    public void Mother_of_runes_with_nothing_threatening_is_pointless()
    {
        var game = Started();
        var mother = Put(game, Cards.Named("Mother of Runes"), P0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mother);
        Assert.True(Restraint.Pointless(game.State, P0, activate));
    }

    [Fact]
    public void Gemstone_mines_counter_for_nothing_is_a_ritual_for_nothing()
    {
        var game = Started();
        game.Emit(new PoolEmptied(P0));
        var mine = Put(game, Cards.Named("Gemstone Mine"), P0);
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mine);
        Assert.True(Restraint.RitualForNothing(game.State, P0, activate));
    }
}
