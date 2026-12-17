namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and eleven, the choice audit's ability side: the last counted selections taken without a
/// choice are now asked. Zombie Assassin's "exile two cards from your graveyard and this creature" takes the two picked;
/// Bronzehide Lion returning as an aura attaches to the creature picked; Nicol Bolas, Dragon-God's "each opponent exiles
/// a card from their hand or a permanent they control" is the opponent's pick of either; Dyadrine removes counters from
/// the two creatures picked; Vannifar cloaks the card picked.
/// </summary>
public sealed class EngineRoundNineHundredElevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Picks the named objects first wherever it chooses objects; yes to everything.</summary>
    sealed class Agent(params string[] wanted) : IDecisionMaker
    {
        public List<ChooseTargets> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets asked)
                Asked.Add(asked);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsObject && wanted.Contains(state.Object(x.Object.Value)?.Card.Name) ? 0 : 1)
                    .Take(Math.Max(targets.Min, Math.Min(targets.Max, wanted.Length == 0 ? targets.Min : targets.Max)))),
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

    static Game Started(IDecisionMaker me, IDecisionMaker them = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me, them ?? new Agent(), 0);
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

    static CardDefinition Card(string name) => Cards.Vanilla(name, "{1}", 1, 1);

    static ActivateAbility Ability(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source);

    [Fact]
    public void Zombie_assassin_exiles_the_two_graveyard_cards_picked()
    {
        var game = Started(new Agent("Gone A", "Gone B"));
        var assassin = Put(game, Cards.Named("Zombie Assassin"), P0);
        var kept = Put(game, Card("Kept"), P0, Zone.Graveyard);
        var a = Put(game, Card("Gone A"), P0, Zone.Graveyard);
        var b = Put(game, Card("Gone B"), P0, Zone.Graveyard);
        Put(game, Card("Target"), P1);
        game.Take(Ability(game, assassin), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(kept).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(a).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(b).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(assassin).Zone);
    }

    [Fact]
    public void Bronzehide_lion_returns_attached_to_the_creature_picked()
    {
        var me = new Agent("Wanted Host");
        var game = Started(me);
        var lion = Put(game, Cards.Named("Bronzehide Lion"), P0);
        Put(game, Card("Other Host"), P0);
        var host = Put(game, Card("Wanted Host"), P0);
        game.MoveToZone(lion, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(lion).Zone);
        Assert.Equal(host, game.State.Object(lion).AttachedTo);
    }

    [Fact]
    public void Nicol_bolas_lets_the_opponent_pick_a_card_or_a_permanent()
    {
        var them = new Agent("Their Spare");
        var game = Started(new Agent(), them);
        var bolas = Put(game, Cards.Named("Nicol Bolas, Dragon-God"), P0);
        var spare = Put(game, Card("Their Spare"), P1);
        var precious = Put(game, Card("Their Precious"), P1);
        var inHand = Put(game, Card("Their Card"), P1, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bolas), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(spare).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(precious).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(inHand).Zone);
        Assert.Contains(them.Asked, x => x.Player == P1 && x.Candidates.Count == 3);
    }

    [Fact]
    public void Nicol_bolas_takes_the_lone_card_without_asking()
    {
        var them = new Agent();
        var game = Started(new Agent(), them);
        var bolas = Put(game, Cards.Named("Nicol Bolas, Dragon-God"), P0);
        var only = Put(game, Card("Their Only"), P1, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bolas), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(only).Zone);
        Assert.DoesNotContain(them.Asked, x => x.Player == P1);
    }

    [Fact]
    public void Vannifar_cloaks_the_card_picked()
    {
        var me = new Agent("Wanted");
        var game = Started(me);
        var vannifar = Put(game, Cards.Named("Vannifar, Evolved Enigma"), P0);
        var other = Put(game, Card("Other"), P0, Zone.Hand);
        var wanted = Put(game, Card("Wanted"), P0, Zone.Hand);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(other).Zone);
        Assert.NotEqual(Zone.Hand, game.State.Object(wanted).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(vannifar).Zone);
    }
}
