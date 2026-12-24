using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and six (override batch 195):
/// Farideh, Devil's Chosen; Psychic Surgery; Invoke Prejudice;
/// Imodane, the Pyrohammer; North Star; and Aurelia's Fury.
/// </summary>
public sealed class EngineRoundThreeHundredSixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, int? xChoice = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: xChoice is { } x ? Math.Clamp(x, asked.Min, asked.Max) : asked.Max),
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

    static CardDefinition Creature(string name, string cost, int power, int toughness)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], ["Beast"], power, toughness, null, [], [], [.. mana.Colored.Keys]);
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
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void FaridehGainsFlyingAndMenaceAndDrawsOnHighDieRoll()
    {
        var game = Started();
        var farideh = Put(game, Cards.Named("Farideh, Devil's Chosen"), 0);
        var handBefore = game.State.Player(P0).Hand.Count;
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

        // "If any of those results was 10 or higher": of ten d20 one is (ten d6 never show it, whatever they add up to).
        Interpreter.Execute(new RollDice(new PlayerSelector(PlayerKind.You), new Fixed(10), 20), ctx);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(farideh));
        Assert.True(traits.HasKeyword("Flying"));
        Assert.True(traits.HasKeyword("Menace"));
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void PsychicSurgeryExilesFromTopTwoWhenOpponentShuffles()
    {
        var game = Started();
        Put(game, Cards.Named("Psychic Surgery"), 0);
        var libBefore = game.State.Player(P1).Library.Count;

        game.Shuffle(P1);
        Settle(game);

        Assert.Equal(libBefore - 1, game.State.Player(P1).Library.Count);
        Assert.Equal(1, game.State.Objects.Values.Count(o => o.Zone == Zone.Exile && o.Owner == P1));
    }

    [Fact]
    public void InvokePrejudiceCountersCreatureSpellNotSharingColorWithYourCreatures()
    {
        var game = Started();
        Put(game, Cards.Named("Invoke Prejudice"), 0);
        Put(game, Creature("Blue Bird", "{U}", 1, 1), 0);

        var greenBear = Put(game, Creature("Green Bear", "{1}{G}", 2, 2), 1, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 2)); // exact mana to cast, none left to pay {2}
        game.Take(new CastSpell(greenBear), P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(greenBear).Zone);
    }

    [Fact]
    public void ImodaneDealsSameDamageToOpponentsOnSingleCreatureBurnSpell()
    {
        var game = Started();
        Put(game, Cards.Named("Imodane, the Pyrohammer"), 0);
        var giant = Put(game, Creature("Hill Giant", "{3}{R}", 4, 4), 1);
        var lifeBefore = game.State.Player(P1).Life;

        var bolt = Put(game, new CardDefinition(
            "Creature Bolt", ManaCost.Parse("{R}"), [], ["Instant"], [], null, null, null,
            [new SpellAbility(new DealDamage(new Self(), [new DamagePortion(new Fixed(3), new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")])))]))],
            [], [Color.Red]), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Take(new CastSpell(bolt), P0);
        Settle(game);

        Assert.Equal(3, game.State.Object(giant).Damage);
        Assert.Equal(lifeBefore - 3, game.State.Player(P1).Life);
    }

    [Fact]
    public void NorthStarLetsYouSpendAnyManaForOneSpellThisTurn()
    {
        var game = Started();
        var star = Put(game, Cards.Named("North Star"), 0);
        var blue1 = Put(game, Creature("Blue One", "{U}{U}", 2, 2), 0, Zone.Hand);
        var blue2 = Put(game, Creature("Blue Two", "{U}{U}", 2, 2), 0, Zone.Hand);

        game.Emit(new ManaAdded(P0, Color.Green, 4));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == star);
        game.Take(activate, P0);
        Settle(game);

        // With {G}{G}, P0 can cast Blue One ({U}{U}) thanks to North Star.
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), c => c.Card == blue1);
        game.Take(new CastSpell(blue1), P0);
        Settle(game);

        // After one spell, North Star's effect is consumed; Blue Two cannot be cast with {G}{G}.
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), c => c.Card == blue2);
    }

    [Fact]
    public void AureliasFuryDealsDamageTapsCreatureAndBarsPlayerFromNoncreatureSpells()
    {
        ObjectId giant = default;
        var game = Started(new EagerAgent(pickTargets: t => [TargetRef.Of(giant), TargetRef.Of(P1)], xChoice: 2));
        giant = Put(game, Creature("Hill Giant", "{3}{R}", 3, 3), 1);
        var lifeBefore = game.State.Player(P1).Life;

        var fury = Put(game, Cards.Named("Aurelia's Fury"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new ManaAdded(P0, Color.White, 2));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == fury);
        game.Take(cast, P0);
        Settle(game);

        Assert.True(game.State.Object(giant).Tapped);
        Assert.True(game.State.Player(P1).Life < lifeBefore);

        // P1 cannot cast noncreature spells this turn.
        var instant = Put(game, new CardDefinition("Test Instant", ManaCost.Parse("{W}"), [], ["Instant"], [], null, null, null,
            [new SpellAbility(new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))], [], [Color.White]), 1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.White, 1));
        Assert.DoesNotContain(game.LegalActions(P1).OfType<CastSpell>(), c => c.Card == instant);
    }
}
