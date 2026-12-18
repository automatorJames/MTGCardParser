namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-three, from the per-card sweep (ConsoleUtility sweep).
/// </summary>
public sealed class EngineRoundNineHundredSixtyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Answers every pick with nothing, as a seat may send.</summary>
    sealed class Empty : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets => new DecisionResponse(Targets: []),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Fact]
    public void An_additional_cost_answered_with_nothing_is_still_paid()
    {
        // Altar's Reap was cast and drew two with nothing sacrificed.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Empty(), new Empty(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Basic("Swamp"), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        var reap = Put(game, Cards.Named("Altar's Reap"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == reap), P0);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    sealed class Watcher : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Omnivorous_flytrap_triggers_only_with_delirium(int types, bool triggers)
    {
        // With three card types in the graveyard, it triggered and asked for targets.
        var me = new Watcher();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Watcher(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        string[] cards = ["Grizzly Bears", "Forest", "Giant Growth", "Ornithopter"];
        foreach (var name in cards.Take(types))
            Put(game, name == "Forest" ? Cards.Basic("Forest") : Cards.Named(name), P0, Zone.Graveyard);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        var flytrap = Put(game, Cards.Named("Omnivorous Flytrap"), P0);
        game.CheckStateAndTriggers();
        Assert.Equal(triggers, game.State.Stack.Any(x => x.Source == flytrap));
        game.ResolveStack();
        Assert.Equal(triggers, (game.State.Object(bear).Counters?.GetValueOrDefault("+1/+1") ?? 0) + (game.State.Object(flytrap).Counters?.GetValueOrDefault("+1/+1") ?? 0) == 2);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Pentad_prisms_counters_count_toward_what_can_be_cast(int counters, bool castable)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Watcher(), new Watcher(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Forest"), P0);
        var prism = Put(game, Cards.Named("Pentad Prism"), P0);
        if (counters > 0)
            game.Emit(new CountersChanged(prism, "charge", counters));
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == bear);
        Assert.Equal(castable, cast is not null);
        if (cast is null)
            return;
        game.Take(cast, P0);
        Assert.Equal(Zone.Stack, game.State.Object(bear).Zone);
        Assert.Equal(0, game.State.Object(prism).Counters?.GetValueOrDefault("charge") ?? 0);
    }

    [Fact]
    public void A_cards_triggers_are_named_by_their_printed_triggers()
    {
        // Ordering Aethersnipe's two triggers offered "Aethersnipe (ability 1)" and "Aethersnipe (ability 3)".
        var card = Cards.Named("Aethersnipe");
        var names = card.Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>()
            .Select(x => Interpreter.TriggerText.TryGetValue(x.Effect, out var text) ? text : null).ToList();
        Assert.Contains("When this creature enters", names);
        Assert.Contains("Evoke", names);
    }

    [Fact]
    public void Battle_of_frost_and_fires_third_chapter_loots_for_each_big_spell_that_turn()
    {
        // Chapter III discarded at once, and drew two for only the first spell with mana value 5 or greater.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Watcher(), new Watcher(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 12; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        var saga = Put(game, Cards.Named("Battle of Frost and Fire"), P0);
        game.Emit(new CountersChanged(saga, "lore", 2, P0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var dragons = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Named("Shivan Dragon"), P0, Zone.Hand)).ToList();
        var before = game.Log.Count;
        game.Emit(new CountersChanged(saga, "lore", 1, P0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Empty(game.Log.Skip(before).OfType<Discarded>());
        for (var cast = 0; cast < 2; cast++)
        {
            // (One may have been the card discarded.)
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => dragons.Contains(x.Card)), P0);
            game.CheckStateAndTriggers();
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(4, game.Log.Skip(before).OfType<Drew>().Count(x => x.Player == P0 && x.Card is not null));
        Assert.Equal(2, game.Log.Skip(before).OfType<Discarded>().Count());
    }

    sealed class Yes : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Frostboil_snarl_asks_to_reveal_only_with_something_to_reveal(bool island)
    {
        var me = new Yes();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library, P0);
        if (island)
            Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        var snarl = Put(game, Cards.Named("Frostboil Snarl"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == snarl), P0);
        Assert.Equal(island, me.Seen.OfType<YesNo>().Any());
        Assert.Equal(!island, game.State.Object(snarl).Tapped);
    }
}
