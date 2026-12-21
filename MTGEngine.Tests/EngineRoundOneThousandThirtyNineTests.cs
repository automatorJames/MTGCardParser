using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyNineTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>Picks the most X offered, and the first of everything else.</summary>
    sealed class Greedy : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber { Prompt: "Choose X" } number => new DecisionResponse(Number: number.Max),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            _ => _rest.Decide(state, decision),
        };
    }

    // Batch 1039: both players cast one spell and the werewolves transformed back: "if a player cast two or more spells last
    // turn" is one player's spells.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void A_werewolf_transforms_back_only_after_one_player_cast_two(bool oneCastsBoth, bool triggers)
    {
        var game = Start();
        var ironfang = Put(game, Cards.Named("Village Ironsmith // Ironfang"), P1, Zone.Battlefield);
        game.Emit(new Transformed(ironfang));
        foreach (var caster in new[] { P0, oneCastsBoth ? P0 : P1 })
        {
            Put(game, Cards.Basic("Mountain"), caster, Zone.Battlefield);
            var bolt = Put(game, Cards.Named("Lightning Bolt"), caster, Zone.Hand);
            game.Emit(new PriorityGiven(caster));
            game.Take(game.LegalActions(caster).OfType<CastSpell>().First(x => x.Card == bolt), caster);
            Settle(game);
        }
        var before = game.Log.Count;
        game.PlayTurn(P1);
        Assert.Equal(triggers, game.Log.Skip(before).OfType<Triggered>().Any(x => x.Item.Source == ironfang));
    }

    // Batch 1039: Search at 2 life flashed back Faithless Looting with Mana Confluence and Cephalid Coliseum and died.
    [Theory]
    [InlineData(2, true)]
    [InlineData(20, false)]
    public void A_cast_whose_pain_would_kill_finds_nothing(int life, bool nothing)
    {
        var game = Start();
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Library);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        foreach (var land in new[] { "Mana Confluence", "Cephalid Coliseum", "City of Brass" })
            game.Emit(new Untapped(Put(game, Cards.Named(land), P0, Zone.Battlefield)));
        var looting = Put(game, Cards.Named("Faithless Looting"), P0, Zone.Graveyard);
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));
        game.Emit(new PriorityGiven(P0));
        var flashback = game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == looting);

        Assert.Equal(3, ManaPayment.LeastPain(game.State, P0, ManaCost.Parse("{2}{R}")));
        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, flashback));
    }

    // Batch 1039: Bridge from Below's "exile this card" (an opponent's creature died) resolved before its "create a 2/2 zombie"
    // (its own did), so no Zombie.
    [Fact]
    public void Bridge_from_below_makes_its_zombie_before_exiling_itself()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(3));
        var bridge = Put(game, Cards.Named("Bridge from Below"), P0, Zone.Graveyard);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.MoveToZone(mine, Zone.Graveyard);
        game.MoveToZone(theirs, Zone.Graveyard);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bridge).Zone);
        Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && x.IsToken && x.Card.Subtypes.Contains("Zombie"));
    }

    // Batch 1039: Frost Titan's "tap target permanent. It doesn't untap during its controller's next untap step" tapped
    // Karn, the Great Creator (nothing) over the tapped The One Ring.
    [Fact]
    public void Frost_titan_locks_the_tapped_one_ring_not_a_planeswalker()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(3));
        var karn = Put(game, Cards.Named("Karn, the Great Creator"), P1, Zone.Battlefield);
        var ring = Put(game, Cards.Named("The One Ring"), P1, Zone.Battlefield);
        game.Emit(new Tapped(ring));
        var titan = Put(game, Cards.Named("Frost Titan"), P0, Zone.Hand);
        game.MoveToZone(titan, Zone.Battlefield);
        Settle(game);

        Assert.False(game.State.Object(karn).Tapped);
    }
}
