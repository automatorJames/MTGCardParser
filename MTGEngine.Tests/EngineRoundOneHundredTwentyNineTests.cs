namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-nine: replacements of counters put that say who puts them ("if you would put
/// one or more counters on a permanent or player", "if an opponent would …, they put half that many"), tokens created
/// in place of others or along with them ("that many 4/4 white angel creature tokens are created instead", "those
/// tokens plus a 1/1 white soldier creature token"), casting only before or after a point of the turn, the most common
/// color among permanents, and the number of times a creature has mutated.
/// </summary>
public sealed class EngineRoundOneHundredTwentyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Lands(Game game, string basic, int count, int player = 0)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), player);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Counters(Game game, ObjectId id) => game.State.Object(id).CountersOf("+1/+1");

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Fact]
    public void DoublingSeasonDoublesCountersOnItsControllersPermanents()
    {
        // "If an effect would put one or more counters on a permanent you control, it puts twice that many of those counters on that permanent instead."
        var game = Started();
        Put(game, Cards.Named("Doubling Season"), 0);
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 1);
        game.Emit(new CountersChanged(cub, "+1/+1", 1));
        game.Emit(new CountersChanged(ox, "+1/+1", 1));
        Assert.Equal(2, Counters(game, cub));
        Assert.Equal(1, Counters(game, ox));
        game.Emit(new CountersChanged(cub, "charge", 3));
        Assert.Equal(6, game.State.Object(cub).CountersOf("charge"));
    }

    [Fact]
    public void VorinclexDoublesItsControllersCountersAndHalvesAnOpponents()
    {
        // "If you would put one or more counters on a permanent or player, put twice that many of each of those kinds of counters on that permanent or player instead."
        // "If an opponent would put one or more counters on a permanent or player, they put half that many of each of those kinds of counters on that permanent or player instead, rounded down."
        var game = Started();
        Put(game, Cards.Named("Vorinclex, Monstrous Raider"), 0);
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 1);
        game.Emit(new CountersChanged(cub, "+1/+1", 1));
        Assert.Equal(2, Counters(game, cub));
        game.Emit(new CountersChanged(ox, "+1/+1", 3));
        Assert.Equal(1, Counters(game, ox));
        game.Emit(new CountersChanged(ox, "+1/+1", 1));
        Assert.Equal(1, Counters(game, ox));
        // The opponent poisoned by nobody in particular gets half; Vorinclex's controller would get twice as many.
        game.Emit(new PoisonChanged(P1, 2));
        Assert.Equal(1, game.P1().Poison);
    }

    [Fact]
    public void TheOneWhoPutsTheCountersIsWhoeverCarriesOutTheEffect()
    {
        // Vorinclex's controller puts counters on an opponent's creature: twice as many, not half.
        var game = Started();
        Put(game, Cards.Named("Vorinclex, Monstrous Raider"), 0);
        var ox = Put(game, Ox, 1);
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Last: [TargetRef.Of(ox)]);
        Interpreter.Execute(new PutCounters(new Reference(null, "it"), new CounterSpec("+1/+1", new Fixed(1))), ctx);
        Assert.Equal(2, Counters(game, ox));
        Interpreter.Execute(new PutCounters(new Reference(null, "it"), new CounterSpec("+1/+1", new Fixed(2))), ctx with { Controller = P1 });
        Assert.Equal(3, Counters(game, ox));
    }

    [Fact]
    public void DocSamsonAddsOneCounter()
    {
        // "If you would put one or more counters on a permanent you control, put that many plus one of each of those kinds of counters on that permanent instead."
        var game = Started();
        Put(game, Cards.Named("Doc Samson, Super Psychiatrist"), 0);
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 1);
        game.Emit(new CountersChanged(cub, "+1/+1", 2));
        game.Emit(new CountersChanged(ox, "+1/+1", 2));
        Assert.Equal(3, Counters(game, cub));
        Assert.Equal(2, Counters(game, ox));
    }

    [Fact]
    public void DivineVisitationMakesAngelsOfCreatureTokens()
    {
        // "If one or more creature tokens would be created under your control, that many 4/4 white Angel creature tokens with flying and vigilance are created instead."
        var game = Started();
        Put(game, Cards.Named("Divine Visitation"), 0);
        Lands(game, "Swamp", 6);
        Cast(game, Cards.Named("Chittering Witch"));
        var tokens = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        var angel = Assert.Single(tokens);
        Assert.Contains("Angel", angel.Card.Subtypes);
        Assert.Equal((4, 4), (Traits(game, angel.Id).Power, Traits(game, angel.Id).Toughness));
        Assert.True(Traits(game, angel.Id).HasKeyword("Flying"));
        // A token that isn't a creature is created as it is.
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Name == "Treasure");
        // And the other player's creature tokens are their own.
        game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Rat"], Power: new Fixed(1), Toughness: new Fixed(1)), P1);
        Assert.Contains(game.BattlefieldOf(1), x => x.IsToken && x.Card.Subtypes.Contains("Rat"));
    }

    [Fact]
    public void QueenAllenalAddsOneSoldierToTheTokensOfAnEffect()
    {
        // "If one or more creature tokens would be created under your control, those tokens plus a 1/1 white Soldier creature token are created instead."
        var game = Started();
        Put(game, Cards.Named("Queen Allenal of Ruadach"), 0);
        Lands(game, "Mountain", 1);
        Lands(game, "Island", 4);
        Cast(game, Cards.Named("Shock"));
        Cast(game, Cards.Named("Notorious Throng"));
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Faerie")));
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Soldier")));
        // A token that isn't a creature brings no soldier.
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Soldier")));
    }

    [Fact]
    public void BerserkIsCastOnlyBeforeTheCombatDamageStep()
    {
        // "Cast this spell only before the combat damage step."
        var game = Started();
        Lands(game, "Forest", 1);
        Put(game, Cub, 0);
        var berserk = Put(game, Cards.Named("Berserk"), 0, Zone.Hand);
        Assert.True(CanCast(game, berserk));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Assert.True(CanCast(game, berserk));
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        Assert.False(CanCast(game, berserk));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.False(CanCast(game, berserk));
    }

    [Fact]
    public void RapidFireIsCastOnlyBeforeBlockersAreDeclared()
    {
        // "Cast this spell only before blockers are declared."
        var game = Started();
        Lands(game, "Plains", 4);
        Put(game, Cub, 0);
        var fire = Put(game, Cards.Named("Rapid Fire"), 0, Zone.Hand);
        Assert.True(CanCast(game, fire));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Assert.True(CanCast(game, fire));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Assert.False(CanCast(game, fire));
    }

    [Fact]
    public void GohamDjinnShrinksWhileBlackIsTheMostCommonColor()
    {
        // "This creature gets -2/-2 as long as black is the most common color among all permanents or is tied for most common."
        var game = Started();
        var djinn = Put(game, Cards.Named("Goham Djinn"), 0);
        var printed = game.State.Object(djinn).Card.Power.Value;
        Assert.Equal(printed - 2, Traits(game, djinn).Power);
        Put(game, Cub, 1);
        Assert.Equal(printed - 2, Traits(game, djinn).Power);
        Put(game, Cub, 1);
        Assert.Equal(printed, Traits(game, djinn).Power);
    }

    [Fact]
    public void PorcuparrotDealsDamageForEachTimeItMutated()
    {
        // "{T}: This creature deals X damage to any target, where X is the number of times this creature has mutated."
        var game = Started();
        var parrot = Put(game, Cards.Named("Porcuparrot"), 0);
        Lands(game, "Mountain", 3);
        var second = Put(game, Cards.Named("Porcuparrot"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == second && x.Alternative == -30), P0);
        Settle(game);
        Activate(game, parrot);
        Assert.Equal(19, game.P1().Life);
    }

    [Fact]
    public void FaeburrowElderAddsOneManaOfEachColorAmongItsControllersPermanents()
    {
        // "{T}: For each color among permanents you control, add one mana of that color."
        var game = Started();
        var elder = Put(game, Cards.Named("Faeburrow Elder"), 0);
        Put(game, Cards.Vanilla("Blue Fish", "{U}", 1, 1), 0);
        Put(game, Cards.Vanilla("Red Imp", "{R}", 1, 1), 1);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == elder), P0);
        var pool = game.P0().Pool;
        // The elder is green and white; the fish is blue; the other player's imp doesn't count.
        Assert.Equal((1, 1, 1, 0, 0), (pool.Of(Color.Green), pool.Of(Color.White), pool.Of(Color.Blue), pool.Of(Color.Red), pool.Of(Color.Black)));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Doubling Season", "Vorinclex, Monstrous Raider", "Doc Samson, Super Psychiatrist", "Innkeeper's Talent", "Divine Visitation", "Queen Allenal of Ruadach", "Quina, Qu Gourmet", "Draconic Visitor",
                     "Berserk", "Rapid Fire", "Jabari's Influence", "Goham Djinn", "Porcuparrot", "Insatiable Hemophage",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
