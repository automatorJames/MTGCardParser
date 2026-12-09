using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-five: override batch 150 — cards exiled with a permanent, and playing them. Duplicant
/// has the power, toughness and creature types of the last creature card exiled with it (a new characteristic-taking
/// static); Hauken's Insight plays a land or casts a spell from among the cards exiled with it free, once during each of
/// your turns, a land played under the permission using it up; Kylox's total power of the sacrificed creatures counts them
/// as they last were; Triple Triad lets you play your exiled card and each other one with lesser mana value.
/// </summary>
public sealed class EngineRoundTwoHundredFiftyFiveTests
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

    /// <summary>A new turn of <paramref name="player"/>'s, through its upkeep's triggers, then its first main phase.</summary>
    static void Upkeep(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Upkeep, player));
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, player));
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static bool FreeCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && x.Free);

    static ObjectId Linked(Game game, ObjectId source, CardDefinition card, int owner = 0)
    {
        var exiled = Put(game, card, owner, Zone.Exile);
        game.Emit(new ExiledWith(new ExileLink(source, game.State.Object(source).ZoneChangeCount, exiled, game.State.Object(exiled).ZoneChangeCount)));
        return exiled;
    }

    [Fact]
    public void DuplicantTakesThePrintedPowerToughnessAndCreatureTypesOfTheCreatureItExiled()
    {
        var game = Started();
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 1, "Ogre", "Warrior"), 1);
        game.Emit(new CountersChanged(ogre, "+1/+1", 2, P1));
        var duplicant = Put(game, Cards.Named("Duplicant"), 0);
        Settle(game);

        // Exiled with its imprint ability: the card's own 3/1 (its counters gone), its creature types, and still a shapeshifter.
        Assert.Equal(Zone.Exile, Where(game, ogre));
        var traits = Traits(game, duplicant);
        Assert.Equal((3, 1), (traits.Power, traits.Toughness));
        Assert.Contains("Ogre", traits.Subtypes);
        Assert.Contains("Warrior", traits.Subtypes);
        Assert.Contains("Shapeshifter", traits.Subtypes);
        Assert.Contains("Artifact", traits.Types);

        // The card leaves exile: Duplicant is itself again.
        game.MoveToZone(ogre, Zone.Graveyard, P1);
        traits = Traits(game, duplicant);
        Assert.Equal((2, 4), (traits.Power, traits.Toughness));
        Assert.DoesNotContain("Ogre", traits.Subtypes);
        Assert.Contains("Shapeshifter", traits.Subtypes);
    }

    [Fact]
    public void DuplicantFollowsTheLastCreatureCardExiledWithItAndIgnoresOtherCards()
    {
        var game = Started();
        var duplicant = Put(game, Cards.Named("Duplicant"), 0);

        // A noncreature card exiled with it: no change.
        Linked(game, duplicant, Cards.Named("Divination"), 1);
        Assert.Equal((2, 4), (Traits(game, duplicant).Power, Traits(game, duplicant).Toughness));

        Linked(game, duplicant, Cards.Vanilla("Giant", "{4}{R}", 5, 5, "Giant"), 1);
        var elf = Linked(game, duplicant, Cards.Vanilla("Elf", "{G}", 1, 1, "Elf", "Druid"), 1);
        var traits = Traits(game, duplicant);
        Assert.Equal((1, 1), (traits.Power, traits.Toughness));
        Assert.Contains("Elf", traits.Subtypes);
        Assert.DoesNotContain("Giant", traits.Subtypes);

        // The last one gone, the one before it is the last still exiled with it.
        game.MoveToZone(elf, Zone.Graveyard, P1);
        traits = Traits(game, duplicant);
        Assert.Equal((5, 5), (traits.Power, traits.Toughness));
        Assert.Contains("Giant", traits.Subtypes);
    }

    [Fact]
    public void DuplicantUnderHumilityKeepsTheCreatureTypesItTookAndTheNewerSettingOfPowerAndToughnessWins()
    {
        // Duplicant's effect began to apply in layer 4 (creature types), so it goes on applying in layer 7b though Humility
        // takes the ability away in layer 6 (613.6); in 7b, the newer of the two sets the power and toughness.
        var game = Started();
        var duplicant = Put(game, Cards.Named("Duplicant"), 0);
        Linked(game, duplicant, Cards.Vanilla("Ogre", "{2}{R}", 3, 2, "Ogre"), 1);
        Put(game, Cards.Named("Humility"), 0);
        var traits = Traits(game, duplicant);
        Assert.Contains("Ogre", traits.Subtypes);
        Assert.Contains("Shapeshifter", traits.Subtypes);
        Assert.Equal((1, 1), (traits.Power, traits.Toughness));

        // Humility first, then Duplicant: Duplicant's setting is the newer.
        game = Started();
        Put(game, Cards.Named("Humility"), 0);
        duplicant = Put(game, Cards.Named("Duplicant"), 0);
        Linked(game, duplicant, Cards.Vanilla("Ogre", "{2}{R}", 3, 2, "Ogre"), 1);
        traits = Traits(game, duplicant);
        Assert.Contains("Ogre", traits.Subtypes);
        Assert.Equal((3, 2), (traits.Power, traits.Toughness));
    }

    [Fact]
    public void HaukensInsightCastsAFaceDownCardItExiledFreeOnceEachOfYourTurns()
    {
        var game = Started();
        var insight = Put(game, Cards.Named("Jacob Hauken, Inspector // Hauken's Insight"), 0);
        game.Emit(new Transformed(insight));
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        Upkeep(game, P0);

        // Its upkeep trigger exiled the top card face down, linked to it: cast free this turn.
        Assert.Equal(Zone.Exile, Where(game, divination));
        Assert.True(FreeCast(game, divination));
        var bolt = Linked(game, insight, Cards.Named("Lightning Bolt"));
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == divination && x.Free), P0);
        Settle(game);
        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);

        // Once each turn: not a second card this turn, nor during an opponent's turn.
        Assert.False(FreeCast(game, bolt));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.False(FreeCast(game, bolt));
        // Your next turn, again.
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.True(FreeCast(game, bolt));
    }

    [Fact]
    public void HaukensInsightLandPlayUsesTheOncePermission()
    {
        var game = Started();
        var insight = Put(game, Cards.Named("Jacob Hauken, Inspector // Hauken's Insight"), 0);
        game.Emit(new Transformed(insight));
        var land = Linked(game, insight, Cards.Basic("Island"));
        var bolt = Linked(game, insight, Cards.Named("Lightning Bolt"));
        // A card exiled by something else isn't playable.
        var other = Put(game, Cards.Named("Shock"), 0, Zone.Exile);
        Assert.False(FreeCast(game, other));
        Assert.True(FreeCast(game, bolt));

        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Assert.Equal(Zone.Battlefield, Where(game, land));
        Assert.False(FreeCast(game, bolt));
    }

    [Fact]
    public void KyloxExilesByTheSacrificedCreaturesPowerAsTheyLastWereAndCastsInstantsAndSorceries()
    {
        var game = Started();
        var kylox = Put(game, Cards.Named("Kylox, Visionary Inventor"), 0);
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P0));
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        // From the top: Lightning Bolt, Divination, Forest, Grizzly Bears, then the fifth card stays.
        var fifth = Put(game, Cards.Named("Shock"), 0, Zone.Library);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var life = game.State.Player(P1).Life;

        game.Emit(new AttackersDeclared(P0, [kylox]));
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, kylox));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, elves));
        // X is 3 + 1: the bear's counter counts.
        Assert.Equal(Zone.Exile, Where(game, forest));
        Assert.Equal(Zone.Exile, Where(game, bears));
        Assert.NotEqual(Zone.Exile, Where(game, fifth));
        // The instant and the sorcery cast free; the creature card isn't.
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(Zone.Graveyard, Where(game, divination));
        Assert.Equal(life - 3, game.State.Player(P1).Life);
    }

    [Fact]
    public void TripleTriadLetsYouPlayYourCardAndEachOtherWithLesserManaValueThisTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Triple Triad"), 0);
        var yours = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), 1, Zone.Library);
        Upkeep(game, P0);

        Assert.Equal(Zone.Exile, Where(game, yours));
        Assert.Equal(Zone.Exile, Where(game, theirs));
        Assert.True(FreeCast(game, yours));
        Assert.True(FreeCast(game, theirs));
        // Not the opponent's: a permission of yours.
        Assert.DoesNotContain(game.LegalActions(P1).OfType<CastSpell>(), x => x.Card == theirs);

        // Until end of turn only.
        Upkeep(game, P1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(FreeCast(game, theirs));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ImprovisationCapstoneExilesUntilTheTotalManaValueIsFourAndCastsSpellsAmongThem(bool bigFirst)
    {
        var game = Started();
        var after = Put(game, Cards.Named("Shock"), 0, Zone.Library);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Library);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Library);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        // A four-drop on top: that card alone meets the total.
        var giant = bigFirst ? Put(game, Cards.Vanilla("Giant", "{3}{R}", 4, 4, "Giant"), 0, Zone.Library) : (ObjectId?)null;
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(P0, color, 4));
        var capstone = Put(game, Cards.Named("Improvisation Capstone"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == capstone), P0);
        Settle(game);

        if (bigFirst)
        {
            Assert.Equal(Zone.Battlefield, Where(game, giant.Value));
            Assert.Equal(Zone.Library, Where(game, forest));
            Assert.Equal(Zone.Library, Where(game, bolt));
            return;
        }
        // Forest, bolt, bears: 3; divination makes 6. The land stays exiled, the spells are cast; the shock wasn't exiled.
        Assert.Equal(Zone.Exile, Where(game, forest));
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(Zone.Battlefield, Where(game, bears));
        Assert.Equal(Zone.Graveyard, Where(game, divination));
        Assert.NotEqual(Zone.Exile, Where(game, after));
    }

    [Fact]
    public void TripleTriadDoesntLetYouPlayACardWithGreaterManaValueThanYours()
    {
        var game = Started();
        Put(game, Cards.Named("Triple Triad"), 0);
        var yours = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var theirs = Put(game, Cards.Named("Divination"), 1, Zone.Library);
        Upkeep(game, P0);

        Assert.True(FreeCast(game, yours));
        Assert.False(FreeCast(game, theirs));
    }
}
