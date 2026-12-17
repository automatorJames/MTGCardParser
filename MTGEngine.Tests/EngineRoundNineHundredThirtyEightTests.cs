using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-eight, from harness playtests: under Stasis creatures stayed summoning sick for
/// good (sickness was cleared only in the untap step it skips); and bot misplays: Wirewood Symbiote untapping with nothing
/// tapped, Cabal Therapy flashed back at an empty hand, Treetop Village animated in the first main phase and held back.
/// </summary>
public sealed class EngineRoundNineHundredThirtyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        if (!sick)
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
        return game;
    }

    [Fact]
    public void Under_stasis_a_creature_stops_being_summoning_sick_on_its_controllers_next_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Stasis"), P1);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0, sick: true);
        Assert.True(game.State.Object(bear).EnteredThisTurn);
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.Contains(game.Log, x => x is StepSkipped { Step: Step.Untap });
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(game.State.Object(bear).EnteredThisTurn);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Wirewood_symbiote_untaps_only_with_something_tapped(bool tapped, bool pointless)
    {
        var game = Started();
        var symbiote = Put(game, Cards.Named("Wirewood Symbiote"), P0);
        var elf = Put(game, Cards.Named("Llanowar Elves"), P0);
        if (tapped)
            game.Emit(new Tapped(elf));
        var untap = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == symbiote);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, untap));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Cabal_therapy_finds_nothing_against_an_empty_hand(bool theyHoldACard, bool nothing)
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), P0);
        if (theyHoldACard)
            Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Hand);
        var therapy = Put(game, Cards.Named("Cabal Therapy"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == therapy)));
    }

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.BeginCombat, false)]
    public void Treetop_village_is_animated_at_the_beginning_of_combat_not_before(Step step, bool pointless)
    {
        var game = Started();
        var village = Put(game, Cards.Named("Treetop Village"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        game.Emit(new StepBegan(step, P0));
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == village && !x.Text.StartsWith("{T}: Add", StringComparison.Ordinal));
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, animate));
    }
}
