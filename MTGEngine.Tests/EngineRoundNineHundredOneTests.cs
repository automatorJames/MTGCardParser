using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and one, from harness playtests. Quirion Dryad's "a spell that's white, blue, black, or red"
/// was lowered as a spell of all four colors, so it never grew (override batch 645, with Questing Druid). Deep Analysis's
/// "flashback—{1}{u}, pay 3 life" could be cast with less than 3 life: a life cost wrapped as "pay" is now judged as the
/// life it is. And Ill-Gotten Gains' "returns up to three cards from their graveyard" is each player's choice (round 899's
/// counted choice from a graveyard reaches it inside "each player").
/// </summary>
public sealed class EngineRoundNineHundredOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(Func<ChooseTargets, IEnumerable<TargetRef>> pick = null) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseTargets targets when pick is not null && targets.Prompt != "Choose a target" => DecisionResponse.Of(pick(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == targets.Player).DefaultIfEmpty(targets.Candidates[0]).Take(Math.Max(targets.Min, 1))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), second ?? new Agent(), 0);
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

    static int Counters(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    // 1. Quirion Dryad.

    [Theory]
    [InlineData("{U}", 1)]
    [InlineData("{W}{U}", 1)]
    [InlineData("{G}", 0)]
    public void Quirion_dryad_grows_for_a_spell_of_any_of_its_four_colors(string cost, int grows)
    {
        var game = Started();
        var dryad = Put(game, Cards.Named("Quirion Dryad"), P0);
        var spell = Put(game, Cards.Vanilla("Spell", cost, 1, 1), P0, Zone.Hand);
        foreach (var color in new[] { Color.White, Color.Blue, Color.Green })
            game.Emit(new ManaAdded(P0, color, 1));
        game.Take(new CastSpell(spell), P0);
        Settle(game);
        Assert.Equal(grows, Counters(game, dryad));
    }

    // 2. Deep Analysis's flashback life.

    [Theory]
    [InlineData(20, true)]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Deep_analysis_flashback_needs_three_life(int life, bool offered)
    {
        var game = Started();
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        var analysis = Put(game, Cards.Named("Deep Analysis"), P0, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        Assert.Equal(offered, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == analysis));
    }

    [Fact]
    public void Deep_analysis_flashback_pays_the_three_life()
    {
        var game = Started();
        var analysis = Put(game, Cards.Named("Deep Analysis"), P0, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == analysis), P0);
        Settle(game);
        Assert.Equal(17, game.State.Player(P0).Life);
        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
        Assert.Equal(Zone.Exile, game.State.Object(analysis).Zone);
    }

    // 3. Ill-Gotten Gains.

    [Fact]
    public void Ill_gotten_gains_returns_the_cards_each_player_picks()
    {
        var wanted = new List<ObjectId>();
        var caster = new Agent(pick: targets => targets.Candidates.Where(x => x.IsObject && wanted.Contains(x.Object.Value)));
        var game = Started(caster);
        var gains = Put(game, Cards.Named("Ill-Gotten Gains"), P0, Zone.Hand);
        var graveyard = Enumerable.Range(0, 5).Select(i => Put(game, Cards.Vanilla($"Old {i}", "{1}", 1, 1), P0, Zone.Graveyard)).ToList();
        wanted.AddRange(graveyard.Skip(2));
        game.Emit(new ManaAdded(P0, Color.Black, 4));
        game.Take(new CastSpell(gains), P0);
        Settle(game);
        Assert.All(wanted, id => Assert.Equal(Zone.Hand, game.State.Object(id).Zone));
        Assert.All(graveyard.Take(2), id => Assert.Equal(Zone.Graveyard, game.State.Object(id).Zone));
        Assert.Contains(caster.Asked.OfType<ChooseTargets>(), x => x.Player == P0 && x.Max == 3);
    }
}
