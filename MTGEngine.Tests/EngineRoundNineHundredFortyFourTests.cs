using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-four, from Sonnet subagent playtests: Curse of the Pierced Heart's upkeep trigger
/// dealt no damage ("that player or a planeswalker that player controls" found neither); Drain Life gained more life than
/// the creature's toughness; and the bot animated Mishra's Factory, didn't attack with it, then pumped it for nothing.
/// </summary>
public sealed class EngineRoundNineHundredFortyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // The opponent where a player is among the choices (the curse's player), else the first.
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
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

    static void Lands(Game game, string basic, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), P0);
    }

    [Fact]
    public void Curse_of_the_pierced_heart_deals_its_damage_each_upkeep_of_the_enchanted_player()
    {
        var game = Started();
        Lands(game, "Mountain", 2);
        var curse = Put(game, Cards.Named("Curse of the Pierced Heart"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == curse), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(curse).Zone);
        var life = game.State.Player(P1).Life;
        var from = game.Log.Count;
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.True(life - 1 == game.State.Player(P1).Life, string.Join("\n", game.Log.Skip(from).Select(e => e.ToString())));
        // Not at its controller's own upkeep.
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(life - 1, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    /// <summary>Aims at one chosen target, X as much as can be paid.</summary>
    sealed class Aiming(TargetRef at) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(at) => DecisionResponse.Of([at]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Theory]
    // X = 3 at a 2-toughness creature: 2 life, not 3.
    [InlineData(true, 2)]
    // X = 3 at the player: all 3.
    [InlineData(false, 3)]
    public void Drain_life_gains_no_more_than_the_creatures_toughness(bool atCreature, int gained)
    {
        var bearId = new ObjectId(0);
        Aiming agent = null;
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)),
            new Proxy(() => agent), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        Lands(game, "Swamp", 5);
        bearId = Put(game, Cards.Named("Grizzly Bears"), P1);
        agent = new Aiming(atCreature ? TargetRef.Of(bearId) : TargetRef.Of(P1));
        var drain = Put(game, Cards.Named("Drain Life"), P0, Zone.Hand);
        game.Emit(new LifeChanged(P0, -10, "test", null));
        var before = game.State.Player(P0).Life;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == drain), P0);
        Settle(game);
        Assert.Equal(before + gained, game.State.Player(P0).Life);
        if (!atCreature)
            Assert.Equal(17, game.State.Player(P1).Life);
    }

    sealed class Proxy(Func<IDecisionMaker> inner) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => inner()!.Decide(state, decision);
    }

    [Fact]
    public void Mishras_factory_isnt_tapped_to_pump_an_assembly_worker_out_of_the_fight()
    {
        var game = Started();
        var factory = Put(game, Cards.Named("Mishra's Factory"), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        Lands(game, "Mountain", 1);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == factory && x.Text.Contains("becomes", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.True(Characteristics.Of(game.State, game.State.Object(factory)).IsCreature);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bear]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        var pump = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == factory).ToList();
        Assert.Contains(pump, x => x.Text.Contains("+1/+1"));
        Assert.All(pump.Where(x => x.Text.Contains("+1/+1")), x => Assert.True(Restraint.Pointless(game.State, P0, x)));
    }

    [Fact]
    public void Rainbow_vales_mana_counts_toward_what_can_be_cast()
    {
        var game = Started();
        Put(game, Cards.Named("Rainbow Vale"), P0);
        Lands(game, "Forest", 1);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bears);
        // The Vale only where it's needed: a {G} spell is paid by the Forest.
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{G}"));
        Assert.NotNull(plan);
        Assert.DoesNotContain(plan, x => game.State.Object(x.Source.Id).Card.Name == "Rainbow Vale");
    }
}
