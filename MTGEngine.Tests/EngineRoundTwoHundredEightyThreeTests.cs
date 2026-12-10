using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-three: pure engine-tail mechanisms (no override batch) —
/// conditional <c>LetVariable(EntersBattlefield)</c> with cast-cost bindings (Dralnu's Pet, Scarlet Spider, Ben Reilly),
/// graveyard casting with <c>RemoveCounters</c> additional cost and accurate counter-count checking (Quilled Greatwurm),
/// Layer 1 static <c>BecomeCopy</c> with recorded object choice (Metamorphic Alteration),
/// static <c>Optional(Sequence([PlayCard, SpendManaAsThough]))</c> for exiled-with cards (Null Summoner),
/// and delayed cast-this-turn trigger folding for <c>EffectEvent.PlayCard</c> (Havengul Lich).
/// </summary>
public sealed class EngineRoundTwoHundredEightyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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

    sealed class ScriptAgent : IDecisionMaker
    {
        public Func<GameState, ChooseTargets, DecisionResponse> OnTargets { get; set; }
        public bool Yes { get; set; } = true;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when OnTargets is not null => OnTargets(state, targets),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: Yes),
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 8));
    }

    static CardDefinition Bear(string name = "Bear", string cost = "{1}{G}", int power = 2, int toughness = 2) => Cards.Vanilla(name, cost, power, toughness);

    // ---- 1. Dralnu's Pet: Conditional(WasCastWith(Kicked), LetVariable(EntersBattlefield)) ----

    [Fact]
    public void DralnusPetKickedEntersWithFlyingAndCountersEqualToDiscardedManaValue()
    {
        var game = Started();
        Flush(game);
        var fodder = Put(game, Bear("Fodder", "{2}{G}{G}", 4, 4), 0, Zone.Hand);
        var pet = Put(game, Cards.Named("Dralnu's Pet"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == pet), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(fodder).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(pet).Zone);
        Assert.Equal(4, game.State.Object(pet).CountersOf("+1/+1"));
        Assert.True(Characteristics.Of(game.State, game.State.Object(pet)).HasKeyword("Flying"));
    }

    // ---- 2. Scarlet Spider, Ben Reilly: Conditional(WasCastWith(WebSlinging), LetVariable(EntersBattlefield)) ----

    [Fact]
    public void ScarletSpiderWebSlingingEntersWithCountersEqualToReturnedCreatureManaValue()
    {
        var game = Started();
        Flush(game);
        var tapped = Put(game, Bear("Tapped Ally", "{1}{G}{G}", 3, 3), 0);
        game.Emit(new Tapped(tapped));
        var spider = Put(game, Cards.Named("Scarlet Spider, Ben Reilly"), 0, Zone.Hand);

        var webSling = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spider && x.Alternative != -1);
        game.Take(webSling, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(tapped).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(spider).Zone);
        Assert.Equal(3, game.State.Object(spider).CountersOf("+1/+1"));
    }

    // ---- 3. Quilled Greatwurm: MayPlayFrom with RemoveCounters additional cost ----

    [Fact]
    public void QuilledGreatwurmCastFromGraveyardRequiresAndRemovesSixCounters()
    {
        var game = Started();
        Flush(game);
        var a = Put(game, Bear("A"), 0);
        var b = Put(game, Bear("B"), 0);
        game.Emit(new CountersChanged(a, "+1/+1", 3));
        game.Emit(new CountersChanged(b, "+1/+1", 2));
        var wurm = Put(game, Cards.Named("Quilled Greatwurm"), 0, Zone.Graveyard);

        // Only 5 counters total: cannot cast from graveyard.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == wurm);

        // With 6th counter: castable, and removes 6 counters.
        game.Emit(new CountersChanged(b, "+1/+1", 2)); // total 7
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == wurm);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(wurm).Zone);
        Assert.Equal(1, game.State.Object(a).CountersOf("+1/+1") + game.State.Object(b).CountersOf("+1/+1"));
    }

    // ---- 4. Metamorphic Alteration: StaticAbility[BecomeCopy] ----

    [Fact]
    public void MetamorphicAlterationMakesEnchantedCreatureACopyOfChosenCreatureEvenAfterChosenLeaves()
    {
        ObjectId bearId = default;
        ObjectId angelId = default;
        var agent = new ScriptAgent
        {
            OnTargets = (state, targets) => targets.Prompt == "Choose" && targets.Candidates.Contains(TargetRef.Of(angelId))
                ? DecisionResponse.Of([TargetRef.Of(angelId)])
                : targets.Candidates.Contains(TargetRef.Of(bearId))
                    ? DecisionResponse.Of([TargetRef.Of(bearId)])
                    : DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
        };
        var game = Started(agent);
        Flush(game);
        bearId = Put(game, Bear("Grizzly"), 0);
        angelId = Put(game, Cards.Named("Serra Angel"), 1);
        var alteration = Put(game, Cards.Named("Metamorphic Alteration"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == alteration), P0);
        Settle(game);

        var bearChars = Characteristics.Of(game.State, game.State.Object(bearId));
        Assert.Equal(4, bearChars.Power);
        Assert.Equal(4, bearChars.Toughness);
        Assert.True(bearChars.HasKeyword("Flying"));
        Assert.True(bearChars.HasKeyword("Vigilance"));

        // Chosen creature leaves: enchanted creature remains a copy of what it last was.
        game.MoveToZone(angelId, Zone.Graveyard);
        var stillCopy = Characteristics.Of(game.State, game.State.Object(bearId));
        Assert.Equal(4, stillCopy.Power);
        Assert.True(stillCopy.HasKeyword("Flying"));

        // Alteration leaves: enchanted creature reverts to a 2/2 Bear.
        game.MoveToZone(alteration, Zone.Graveyard);
        var reverted = Characteristics.Of(game.State, game.State.Object(bearId));
        Assert.Equal(2, reverted.Power);
        Assert.Equal(2, reverted.Toughness);
        Assert.False(reverted.HasKeyword("Flying"));
    }

    // ---- 5. Null Summoner: StaticAbility[Optional] with Threshold + AnyMana ----

    [Fact]
    public void NullSummonerAllowsCastingExiledCardWithAnyManaOnlyWithThreshold()
    {
        var game = Started();
        Flush(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var summoner = Put(game, Cards.Named("Null Summoner"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == summoner), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        // Without threshold (< 7 cards in graveyard), cannot cast the exiled card.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);

        // Fill graveyard to 7 cards and give only {U} (not {R}) to verify AnyMana works.
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Swamp"), 0, Zone.Graveyard);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.Blue, 1));

        var castBolt = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == bolt);
        Assert.NotNull(castBolt);
        game.Take(castBolt, P0);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
    }

    // ---- 6. Havengul Lich: delayed cast-this-turn trigger grants activated abilities ----

    [Fact]
    public void HavengulLichCastsCreatureFromGraveyardAndGainsItsActivatedAbilities()
    {
        var game = Started();
        Flush(game);
        var lich = Put(game, Cards.Named("Havengul Lich"), 0);
        var elf = Put(game, Cards.Named("Llanowar Elves"), 0, Zone.Graveyard);

        // Activate Havengul Lich's {1} ability targeting Llanowar Elves.
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == lich);
        game.Take(activate, P0);
        Settle(game);

        // Cast Llanowar Elves from graveyard this turn.
        var castElf = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == elf);
        Assert.NotNull(castElf);
        game.Take(castElf, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(elf).Zone);
        // Havengul Lich now has Llanowar Elves's "{T}: Add {G}" activated ability until end of turn.
        var lichAbilities = Characteristics.AbilitiesOf(game.State, game.State.Object(lich));
        Assert.True(lichAbilities.OfType<ActivatedAbility>().Count() >= 2);
    }
}
