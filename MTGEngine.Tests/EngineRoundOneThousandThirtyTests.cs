using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyTests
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

    // Sweep backlog row 4: Cone of Cold's 20, "until your next turn, creatures your opponents control enter tapped", was skipped.
    [Fact]
    public void Cone_of_colds_opposing_creatures_enter_tapped_until_your_next_turn()
    {
        var game = Start();
        var cone = Put(game, Cards.Named("Cone of Cold"), P0, Zone.Stack);
        // It is the 20's alone: a step of that row, and nothing the spell does on another roll.
        static IEnumerable<Effect> Steps(Effect effect) => effect is Sequence sequence ? sequence.Steps.SelectMany(Steps) : [effect];
        var rows = game.State.Object(cone).Card.Abilities.OfType<SpellAbility>().SelectMany(x => Steps(x.Effect)).ToList();
        Assert.DoesNotContain(rows, x => x is Lasting);
        var twenty = rows.OfType<Conditional>().Single(x => x.If is DieResult { Low: 20 });
        var lasting = Steps(twenty.Then).OfType<Lasting>().Single(x => x.Effect is EntersBattlefield);
        Interpreter.Execute(lasting, new EffectContext(game, P0, cone, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        game.MoveToZone(cone, Zone.Graveyard);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));

        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Hand);
        game.MoveToZone(theirs, Zone.Battlefield);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.MoveToZone(mine, Zone.Battlefield);
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.False(game.State.Object(mine).Tapped);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        var later = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Hand);
        game.MoveToZone(later, Zone.Battlefield);
        Assert.False(game.State.Object(later).Tapped);
    }

    // Batch 1030: the bot sacrificed its Knight to the opponent's Desecration Demon, already tapped, on its own turn: the
    // sacrifice tapped nothing and only grew the Demon.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Bot_doesnt_feed_a_tapped_desecration_demon(bool tapped, bool yes)
    {
        var game = Start();
        var demon = Put(game, Cards.Named("Desecration Demon"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        if (tapped)
            game.Emit(new Tapped(demon));
        var ask = new YesNo(P1, "You may: At the beginning of each combat, any opponent may sacrifice a creature of their choice. if a player does, tap this creature and put a +1/+1 counter on it") { Source = demon };

        var answer = new MTGEngine.Agents.Heuristics.HeuristicAgent(1, yesChance: 1).Decide(game.State, ask);

        Assert.Equal(yes, answer.Yes);
    }

    // Batch 1030: under Fires of Invention, Bonecrusher Giant was offered free, but Stomp (mana value 2) wasn't.
    [Fact]
    public void Fires_of_invention_offers_an_adventure_free_by_its_own_mana_value()
    {
        var game = Start();
        Put(game, Cards.Named("Fires of Invention"), P0, Zone.Battlefield);
        for (var n = 0; n < 2; n++)
            game.Emit(new Tapped(Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield)));
        var giant = Put(game, Cards.Named("Bonecrusher Giant // Stomp"), P0, Zone.Hand);

        var actions = game.LegalActions(P0);

        Assert.Contains(actions, x => x is CastSpell { Free: true, Alternative: Game.BackFaceCast } c && c.Card == giant);
        Assert.DoesNotContain(actions, x => x is CastSpell { Free: true, Alternative: not Game.BackFaceCast } c && c.Card == giant);
    }

    // Batch 1030: stuck on two lands with none in hand, Search held Expedition Map and cast Relic of Progenitus.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Search_short_of_lands_casts_what_finds_one(bool landInHand, bool onlyMap)
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var map = Put(game, Cards.Named("Expedition Map"), P0, Zone.Hand);
        Put(game, Cards.Named("Relic of Progenitus"), P0, Zone.Hand);
        if (landInHand)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 2, Seed: 1, Parallelism: 1));

        var candidates = search.Candidates(game.State, options);

        Assert.Contains(candidates, i => options[i] is CastSpell c && c.Card == map);
        Assert.Equal(onlyMap, candidates.All(i => options[i] is CastSpell c && c.Card == map));
    }

    sealed class Agrees : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            _ => new DecisionResponse(),
        };
    }

    // Checkpoint r1030 (abilitycheck): Nick Fury, Spymaster's "it enters tapped and attacking" bound "it" to the creature
    // attacking alone, and was skipped; the card put onto the battlefield is what enters tapped and attacking.
    [Fact]
    public void Nick_furys_creature_enters_tapped_attacking_and_indestructible()
    {
        var game = Start(new Agrees());
        var fury = Put(game, Cards.Named("Nick Fury, Spymaster"), P0, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [fury], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(fury, TargetRef.Of(P1))));
        var trigger = game.State.Object(fury).Card.Abilities.OfType<TriggeredAbility>().Single();
        var before = game.Log.Count;

        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, fury, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)) with { TriggerSubject = TargetRef.Of(fury) });

        var entered = game.State.Object(bears);
        Assert.Equal(Zone.Battlefield, entered.Zone);
        Assert.True(entered.Tapped);
        Assert.True(entered.Attacking);
        Assert.True(Characteristics.Of(game.State, entered).HasKeyword("Indestructible"));
        Assert.DoesNotContain(game.Log.Skip(before), x => x is EffectSkipped);
    }
}
