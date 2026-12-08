using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-one: the engine gaps round 160 left — extra turns known as such, the first card
/// drawn revealed by a permanent, which creatures were devoured, spend rules for activating abilities, a held rule
/// against countering some card types — with override batch 70; and, found on the way, "add {r} or {g}" adding both
/// outside payment, Domri's +1 rule held as the planeswalker's own, and counters removed as a cost ("remove all",
/// "remove any number of") taking one and counted from what was left.
/// </summary>
public sealed class EngineRoundOneHundredSixtyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static ActivateAbility Ability(Game game, ObjectId source, bool last = false)
    {
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
        return last ? offered.MaxBy(x => x.Index) : offered.MinBy(x => x.Index);
    }

    static void Activate(Game game, ObjectId source, bool last = false)
    {
        game.Take(Ability(game, source, last), P0);
        Settle(game);
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int Pool(Game game) => game.State.Player(P0).Pool.Total;

    static ObjectId Walker(Game game, string name)
    {
        var walker = Put(game, Cards.Named(name), 0);
        game.Emit(new CountersChanged(walker, "loyalty", 10 - game.State.Object(walker).CountersOf("loyalty")));
        return walker;
    }

    // --- Mana of one kind or another -----------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DomriAddsOneManaAndHoldsCreatureSpellsUncounterableForTheTurn(bool activated)
    {
        // "[+1]: Add {R} or {G}. Creature spells you cast this turn can't be countered." The mana is one of the two, and
        // the rule is the +1's for the turn, not Domri's own while it's on the battlefield.
        var game = Started();
        var domri = Walker(game, "Domri, Anarch of Bolas");
        if (activated)
        {
            Activate(game, domri);
            Assert.Equal(1, Pool(game));
        }
        Flush(game);
        var bear = CastOnly(game, Bear());

        game.CounterSpell(bear);

        Assert.Equal(activated ? Zone.Stack : Zone.Graveyard, Where(game, bear));
    }

    // --- Extra turns ---------------------------------------------------------------------------------------------------

    /// <summary>Attacks with every creature it may; records who was declared.</summary>
    sealed class Attacker : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(Blocks: []),
            };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MedomaiCantAttackDuringExtraTurns(bool extra)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Attacker(), new Attacker(), 0);
        var medomai = Put(game, Cards.Named("Medomai the Ageless"), 0);

        game.PlayTurn(P0, extra);

        Assert.Equal(!extra, game.Log.OfType<AttackersDeclared>().Any(x => x.Attackers.Contains(medomai)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UginsNexusSkipsExtraTurns(bool nexus)
    {
        // "If a player would begin an extra turn, that player skips that turn instead": the turn order's turn comes next.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        if (nexus)
            Put(game, Cards.Named("Ugin's Nexus"), 0);
        game.ExtraTurns.Enqueue(P1);

        game.Run(1);

        var first = game.Log.OfType<TurnBegan>().First();
        Assert.Equal(nexus ? P0 : P1, first.Player);
        Assert.Equal(!nexus, first.Extra);
    }

    [Fact]
    public void UginsNexusIsExiledInsteadOfGoingToTheGraveyardAndGivesAnExtraTurn()
    {
        // "If this would be put into a graveyard from the battlefield, instead exile it and take an extra turn after this one."
        var game = Started();
        var nexus = Put(game, Cards.Named("Ugin's Nexus"), 0);

        game.Destroy(nexus);
        Settle(game);

        Assert.Equal(Zone.Exile, Where(game, nexus));
        Assert.Equal([P0], game.ExtraTurns);
    }

    [Fact]
    public void SageOfHoursTakesAnExtraTurnForEachFiveCounters()
    {
        // "Remove all +1/+1 counters from this creature: For each five counters removed this way, take an extra turn after this one."
        var game = Started();
        var sage = Put(game, Cards.Named("Sage of Hours"), 0);
        game.Emit(new CountersChanged(sage, "+1/+1", 11));

        Activate(game, sage);

        Assert.Equal(0, game.State.Object(sage).CountersOf("+1/+1"));
        Assert.Equal(2, game.ExtraTurns.Count(x => x == P0));
    }

    // --- Counters removed as a cost ------------------------------------------------------------------------------------

    [Theory]
    [InlineData(3, 26)]
    [InlineData(0, 20)]
    public void EssenceBottleRemovesEveryCounterEvenNone(int counters, int life)
    {
        // "{t}, remove all elixir counters from this artifact: You gain 2 life for each elixir counter removed this way."
        var game = Started();
        var bottle = Put(game, Cards.Named("Essence Bottle"), 0);
        if (counters > 0)
            game.Emit(new CountersChanged(bottle, "elixir", counters));

        Activate(game, bottle, last: true);

        Assert.Equal(0, game.State.Object(bottle).CountersOf("elixir"));
        Assert.Equal(life, Life(game, P0));
    }

    [Fact]
    public void BottomlessVaultAddsAManaForEachCounterRemoved()
    {
        // "{t}, remove any number of storage counters from this land: Add {B} for each storage counter removed this way."
        var game = Started();
        var vault = Put(game, Cards.Named("Bottomless Vault"), 0);
        game.Emit(new CountersChanged(vault, "storage", 3));
        game.Emit(new Untapped(vault));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == vault).MaxBy(x => x.Index), P0);

        Assert.Equal(0, game.State.Object(vault).CountersOf("storage"));
        Assert.Equal(3, game.State.Player(P0).Pool.Of(Color.Black));
    }

    // --- Devoured ------------------------------------------------------------------------------------------------------

    [Fact]
    public void VoraciousDragonCountsTheGoblinsItDevoured()
    {
        // "Devour 1. When this creature enters, it deals damage to any target equal to twice the number of Goblins it devoured."
        var game = Started();
        Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1, "Goblin"), 0);
        Put(game, Cards.Vanilla("Goblin Two", "{R}", 1, 1, "Goblin"), 0);
        Put(game, Bear(), 0);
        Flush(game);
        Flush(game);

        CastOnly(game, Cards.Named("Voracious Dragon"));
        Settle(game);

        Assert.Equal(16, Life(game, P1));
    }

    // --- The first card drawn, revealed --------------------------------------------------------------------------------

    [Theory]
    [InlineData("Rowen", 3)]
    [InlineData("Primitive Etchings", 2)]
    public void TheFirstCardDrawnIsRevealedAndDrawsAnotherIfItFits(string name, int hand)
    {
        // Rowen: "whenever you reveal a basic land card this way, draw a card" — a Forest does; Primitive Etchings'
        // creature card doesn't come. The second card drawn this turn is not revealed.
        var game = Started();
        Put(game, Cards.Named(name), 0);

        game.Draw(P0, 1);
        Settle(game);
        game.Draw(P0, 1);
        Settle(game);

        Assert.Equal(hand, Hand(game, P0));
        Assert.Single(game.Log.OfType<Revealed>(), x => x.By is not null);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void KeranosRevealsOnlyOnItsControllersTurns(bool yours, int hand)
    {
        var game = Started();
        Put(game, Cards.Named("Keranos, God of Storms"), 0);
        if (!yours)
            game.Emit(new TurnBegan(game.State.Turn + 1, P1));

        game.Draw(P0, 1);
        Settle(game);

        Assert.Equal(hand, Hand(game, P0));
    }

    // --- Spending mana as though it were any color ---------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AgathasSoulCauldronLetsCreatureAbilitiesTakeAnyColor(bool cauldron)
    {
        // "You may spend mana as though it were mana of any color to activate abilities of creatures you control":
        // Shivan Dragon's {R} paid with {U}.
        var game = Started();
        if (cauldron)
            Put(game, Cards.Named("Agatha's Soul Cauldron"), 0);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 0);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));

        Assert.Equal(cauldron, Ability(game, dragon) is not null);
    }
}
