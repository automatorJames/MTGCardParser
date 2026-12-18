namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-seven, from a Sonnet subagent playtest: Mana Confluence's "{t}, pay 1 life: add one
/// mana of any color" wasn't counted toward what could be cast (a life payment with the tap wasn't a cost payment spent), so
/// a hand of black spells sat uncast while turn after turn passed; and Ichorid asked every upkeep whether to exile a black
/// creature card from a graveyard with none; Balance's choice read "Choose exactly 4", not saying the picks are kept; and the
/// bot paid 2 life at 4 for Watery Grave to enter untapped.
/// </summary>
public sealed class EngineRoundNineHundredFortySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public List<string> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo yesNo)
            {
                Asked.Add(yesNo.Prompt);
                return new DecisionResponse(Yes: false);
            }
            return decision switch
            {
                ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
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
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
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

    [Theory]
    // An untapped Confluence: Dark Ritual cast, for 1 life.
    [InlineData(false, true)]
    // Tapped: nothing to cast it with.
    [InlineData(true, false)]
    public void Mana_confluence_pays_with_a_life(bool tapped, bool castable)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        var confluence = Put(game, Cards.Named("Mana Confluence"), P0);
        if (tapped)
            game.Emit(new Tapped(confluence));
        var ritual = Put(game, Cards.Named("Dark Ritual"), P0, Zone.Hand);
        var life = game.State.Player(P0).Life;
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == ritual);
        Assert.Equal(castable, cast is not null);
        if (cast is null)
            return;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(ritual).Zone);
        Assert.Equal(life - 1, game.State.Player(P0).Life);
        Assert.True(game.State.Object(confluence).Tapped);
    }

    [Theory]
    // Another black creature card in the graveyard: asked, and Ichorid returns.
    [InlineData(true, true)]
    // None: nothing to ask.
    [InlineData(false, false)]
    public void Ichorid_asks_only_with_another_black_creature_card_to_exile(bool fodder, bool asked)
    {
        var me = new Recorder();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me, new Agent(), 0);
        var ichorid = Put(game, Cards.Named("Ichorid"), P0, Zone.Graveyard);
        if (fodder)
            Put(game, Cards.Named("Stinkweed Imp"), P0, Zone.Graveyard);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(asked, me.Asked > 0);
        Assert.Equal(fodder ? Zone.Battlefield : Zone.Graveyard, game.State.Object(ichorid).Zone);
    }

    sealed class Recorder : IDecisionMaker
    {
        public int Asked { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo)
            {
                Asked++;
                return new DecisionResponse(Yes: true);
            }
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Fact]
    public void Balances_choice_says_what_is_chosen_is_kept()
    {
        var prompts = new List<string>();
        var me = new Prompted(prompts);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me, new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Basic("Island"), P1);
        var balance = Put(game, Cards.Named("Balance"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == balance), P0);
        Settle(game);
        Assert.Contains("Choose 1 to keep", prompts);
        Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == "Plains");
    }

    sealed class Prompted(List<string> prompts) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => Record(targets.Prompt, DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)))),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };

        DecisionResponse Record(string prompt, DecisionResponse response)
        {
            prompts.Add(prompt);
            return response;
        }
    }

    [Theory]
    // At 20 life, 2 for an untapped land.
    [InlineData(20, false)]
    // At 4, not half of what's left: it enters tapped.
    [InlineData(4, true)]
    public void The_bot_pays_for_an_untapped_shock_land_only_with_life_to_spare(int life, bool tapped)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)),
            new MTGEngine.Agents.Heuristics.HeuristicAgent(1), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test", null));
        // (Something to cast with it: with nothing, the 2 life isn't paid at all, round 975.)
        Put(game, Cards.Named("Savannah Lions"), P0, Zone.Hand);
        var grave = Put(game, Cards.Named("Watery Grave"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == grave), P0);
        Settle(game);
        Assert.Equal(tapped, game.State.Object(grave).Tapped);
        Assert.Equal(tapped ? life : life - 2, game.State.Player(P0).Life);
    }
}
