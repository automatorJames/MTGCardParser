using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and six: what spells cost. "Costs {x} less to cast, where x is …" takes its x; a cost
/// change an effect makes as it resolves is held ("the next spell you cast this turn costs {1} less to cast",
/// "noncreature spells your opponents cast cost {2} more to cast until your next turn"); "if you have 3 or less life,
/// this spell costs {6} less to cast"; "your opponents can't cast spells during your turn".
/// </summary>
public sealed class EngineRoundOneHundredSixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static EffectContext Context(Game game, PlayerId controller, ObjectId? source) =>
        new(game, controller, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    /// <summary>How much less (or, negative, more) the card costs its owner now than is printed on it.</summary>
    static int Saved(Game game, ObjectId id)
    {
        var card = game.State.Object(id);
        return card.Card.ManaCost.ManaValue - game.CostToCast(card, card.Owner, card.Card.ManaCost, null).ManaValue;
    }

    [Fact]
    public void GhaltaCostsLessByTheTotalPowerOfItsCastersCreatures()
    {
        // "This spell costs {x} less to cast, where x is the total power of creatures you control."
        var game = Started();
        var ghalta = Put(game, Cards.Named("Ghalta, Primal Hunger"), 0, Zone.Hand);
        Assert.Equal(0, Saved(game, ghalta));
        Put(game, Cards.Vanilla("Giant", "{3}{G}{G}", 5, 5), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.Equal(7, Saved(game, ghalta));
    }

    [Fact]
    public void VadrikMakesInstantsAndSorceriesCostLessByItsPower()
    {
        // "Instant and sorcery spells you cast cost {x} less to cast, where x is vadrik's power."
        var game = Started();
        var lesson = Put(game, Cards.Named("Airbending Lesson"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        var vadrik = Put(game, Cards.Named("Vadrik, Astral Archmage"), 0);
        var power = Characteristics.Of(game.State, game.State.Object(vadrik)).Power;
        Assert.True(power > 0);
        Assert.Equal(Math.Min(power, game.State.Object(lesson).Card.ManaCost.Generic), Saved(game, lesson));
        Assert.Equal(0, Saved(game, bear));
    }

    [Fact]
    public void AvatarOfHopeCostsSixLessAtThreeLife()
    {
        // "If you have 3 or less life, this spell costs {6} less to cast."
        var game = Started();
        var avatar = Put(game, Cards.Named("Avatar of Hope"), 0, Zone.Hand);
        Assert.Equal(0, Saved(game, avatar));
        game.Emit(new LifeChanged(P0, 3 - game.P0().Life, "test"));
        Assert.Equal(6, Saved(game, avatar));
    }

    [Fact]
    public void HardenedBerserkerMakesTheNextSpellCostOneLess()
    {
        // "Whenever this creature attacks, the next spell you cast this turn costs {1} less to cast."
        var game = Started();
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var berserker = Put(game, Cards.Named("Hardened Berserker"), 0);
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        var second = Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 0, Zone.Hand);
        var theirs = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1, Zone.Hand);

        Interpreter.Execute(Cards.Named("Hardened Berserker").Abilities.OfType<TriggeredAbility>().Single().Effect, Context(game, P0, berserker));
        Assert.Equal(1, Saved(game, first));
        Assert.Equal(1, Saved(game, second));
        Assert.Equal(0, Saved(game, theirs));

        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == first), P0);
        game.ResolveStack();
        Assert.Equal(1, game.BattlefieldOf(0).Count(x => x.Tapped && x.Card.IsLand));
        // It was for that spell alone.
        Assert.Equal(0, Saved(game, second));
    }

    [Fact]
    public void ACostChangeForTheTurnEndsWithIt()
    {
        // Armor Wars, chapter ii: "artifact spells you cast this turn cost {1} less to cast."
        var game = Started();
        var change = Cards.Named("Armor Wars").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<CostModification>().First(x => x.Change == "Less");
        var skiff = Put(game, Cards.Named("Sky Skiff"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        Interpreter.Execute(change, Context(game, P0, null));
        Assert.Equal(1, Saved(game, skiff));
        Assert.Equal(0, Saved(game, bear));

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Equal(0, Saved(game, skiff));
    }

    [Fact]
    public void ElspethConquersDeathTaxesTheOpponentsNoncreatureSpells()
    {
        // Chapter ii: "noncreature spells your opponents cast cost {2} more to cast until your next turn."
        var game = Started();
        var tax = Cards.Named("Elspeth Conquers Death").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Lasting>().First(x => x.Effect is CostModification);
        var theirLesson = Put(game, Cards.Named("Airbending Lesson"), 1, Zone.Hand);
        var theirOx = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1, Zone.Hand);
        var myLesson = Put(game, Cards.Named("Airbending Lesson"), 0, Zone.Hand);
        Interpreter.Execute(tax, Context(game, P0, null));

        Assert.Equal(-2, Saved(game, theirLesson));
        Assert.Equal(0, Saved(game, theirOx));
        Assert.Equal(0, Saved(game, myLesson));
        // It lasts through the opponent's turn.
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Equal(-2, Saved(game, theirLesson));
    }

    [Fact]
    public void DragonlordDromokaKeepsOpponentsFromCastingOnItsControllersTurn()
    {
        // "Your opponents can't cast spells during your turn."
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), 1);
        var anything = Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 0);
        var lesson = Put(game, Cards.Named("Airbending Lesson"), 1, Zone.Hand);
        Assert.Contains(game.LegalActions(P1), x => x is CastSpell cast && cast.Card == lesson);

        var dromoka = Put(game, Cards.Named("Dragonlord Dromoka"), 0);
        Assert.DoesNotContain(game.LegalActions(P1), x => x is CastSpell cast && cast.Card == lesson);

        // On the opponent's own turn they may.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.Contains(game.LegalActions(P1), x => x is CastSpell cast && cast.Card == lesson);
        Assert.NotEqual(anything, dromoka);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Avatar of Fury", "Avatar of Hope", "Dragonlord Dromoka", "Voice of Victory", "Agatha of the Vile Cauldron", "Vadrik, Astral Archmage", "The Scarlet Witch" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
