namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-one, from Sonnet subagent playtests and the IR lints (tools/irlint.py).
/// </summary>
public sealed class EngineRoundNineHundredSixtyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(bool yes = true) : IDecisionMaker
    {
        public List<YesNo> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo asked)
                Asked.Add(asked);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    static Game InMain(IDecisionMaker me = null, Step step = Step.Main1)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Wastes"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me ?? new Agent(), new Agent(), 0);
        game.Emit(new StepBegan(step, P0));
        return game;
    }

    [Fact]
    public void Sanctum_of_ugin_makes_colorless_mana_only()
    {
        // Sanctum of Ugin paid Rakshasa Deathdealer's {B}.
        var game = InMain();
        Put(game, Cards.Named("Sanctum of Ugin"), P0);
        var black = Put(game, Cards.Vanilla("Shade", "{B}", 1, 1), P0, Zone.Hand);
        var colorless = Put(game, Cards.Vanilla("Golem", "{1}", 1, 1), P0, Zone.Hand);
        var castable = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.DoesNotContain(black, castable);
        Assert.Contains(colorless, castable);
    }

    [Theory]
    [InlineData(2, 2, false)]
    [InlineData(4, 0, true)]
    public void Knight_of_the_ebon_legion_counts_one_players_loss(int mine, int theirs, bool grows)
    {
        // Each player lost 2: no player lost 4, but the Knight got a counter.
        var game = InMain(step: Step.Main2);
        var knight = Put(game, Cards.Named("Knight of the Ebon Legion"), P0);
        game.Emit(new LifeChanged(P0, -mine, "test"));
        if (theirs > 0)
            game.Emit(new LifeChanged(P1, -theirs, "test"));
        game.Emit(new StepBegan(Step.End, P0));
        game.ResolveStack();
        Assert.Equal(grows ? 1 : 0, game.State.Object(knight).CountersOf("+1/+1"));
    }

    [Fact]
    public void Dance_with_devils_tokens_carry_their_dies_trigger()
    {
        // The quoted ability was granted in a separate step, not put on the tokens (TokenAbilities in the lowering).
        var game = InMain();
        var devils = Put(game, Cards.Named("Dance with Devils"), P0, Zone.Hand);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == devils), P0);
        game.ResolveStack();
        var tokens = game.State.Battlefield.Where(x => x.Card.Name.Contains("Devil")).ToList();
        Assert.Equal(2, tokens.Count);
        game.MoveToZone(tokens[0].Id, Zone.Graveyard, P0);
        game.ResolveStack();
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == tokens[0].Id);
    }

    [Fact]
    public void Elephant_resurgence_tokens_count_creature_cards_in_the_graveyard()
    {
        var game = InMain();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Graveyard);
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        var resurgence = Put(game, Cards.Named("Elephant Resurgence"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == resurgence), P0);
        game.ResolveStack();
        var mine = game.State.Battlefield.Single(x => x.Card.Name.Contains("Elephant") && x.Controller == P0);
        Assert.Equal(3, Characteristics.Of(game.State, mine).Power);
    }

    [Fact]
    public void Conduit_of_ruin_puts_the_found_card_on_top_and_still_resolves()
    {
        // The found Ulamog went to hand and the Conduit spell itself was put on top of the library.
        var game = InMain();
        var ulamog = Put(game, Cards.Named("Ulamog, the Infinite Gyre"), P0, Zone.Library);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        var conduit = Put(game, Cards.Named("Conduit of Ruin"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == conduit), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(conduit).Zone);
        Assert.Equal(ulamog, game.State.Player(P0).Library[0]);
    }

    [Fact]
    public void Growth_spiral_doesnt_ask_with_no_land_card_in_hand()
    {
        // It drew Omnath and asked about a land card the hand didn't have.
        var me = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Grizzly Bears"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Island"), P0);
        var spiral = Put(game, Cards.Named("Growth Spiral"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spiral), P0);
        game.ResolveStack();
        Assert.DoesNotContain(me.Asked, x => x.Prompt.Contains("land card", StringComparison.OrdinalIgnoreCase));
        // With a land card in hand, it asks.
        Put(game, Cards.Basic("Forest"), P0, Zone.Hand);
        var again = Put(game, Cards.Named("Growth Spiral"), P0, Zone.Hand);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).Select(x => x.Id).ToList())
            game.Emit(new Untapped(land));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == again), P0);
        game.ResolveStack();
        Assert.Contains(me.Asked, x => x.Prompt.Contains("land card", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_ciphered_copy_isnt_asked_to_be_encoded()
    {
        // Hidden Strings' copy, cast from the encoded card, asked "Cipher: exile … encoded on a creature you control?".
        var me = new Agent();
        var game = InMain(me);
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Swamp"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        var slice = Put(game, Cards.Named("Shadow Slice"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == slice), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(slice).Zone);
        game.Emit(new DamageDealt(bear, TargetRef.Of(P1), 2, true));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(14, game.State.Player(P1).Life);
        Assert.Single(me.Asked, x => x.Prompt.StartsWith("Cipher", StringComparison.Ordinal));
    }

    [Fact]
    public void Hypergenesis_repeats_while_one_player_still_puts_cards()
    {
        // The opponent with nothing to put isn't asked; the caster puts all three, one each time round, and the repeat ends.
        var game = InMain();
        foreach (var card in game.State.InZone(Zone.Hand, P0).Concat(game.State.InZone(Zone.Hand, P1)).ToList())
            game.MoveToZone(card.Id, Zone.Library, card.Owner);
        var bears = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand)).ToList();
        var genesis = Put(game, Cards.Named("Hypergenesis"), P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(genesis, P0, game.State.Object(genesis).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == genesis), P0);
        game.ResolveStack();
        Assert.All(bears, x => Assert.Equal(Zone.Battlefield, game.State.Object(x).Zone));
    }
}
