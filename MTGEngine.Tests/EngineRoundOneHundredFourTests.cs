using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and four: airbend ("exile it. while it's exiled, its owner may cast it for {2} rather than
/// its mana cost"), and the cards an effect lets its controller play for a time ("until your next turn, you may play
/// those cards", "you may cast spells from among those cards this turn").
/// </summary>
public sealed class EngineRoundOneHundredFourTests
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

    static Game Started(string land, int lands)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == card), P0);
        game.ResolveStack();
    }

    [Fact]
    public void AnAirbentCreatureIsExiledAndItsOwnerMayCastItForTwo()
    {
        // Airbending Lesson: "airbend target nonland permanent. (exile it. while it's exiled, its owner may cast it for {2} rather than its mana cost.)"
        var game = Started("Plains", 5);
        var giant = Put(game, Cards.Vanilla("Giant", "{3}{G}{G}", 5, 5), 0);
        var lesson = Put(game, Cards.Named("Airbending Lesson"), 0, Zone.Hand);
        Cast(game, lesson);
        Assert.Equal(Zone.Exile, game.State.Object(giant).Zone);

        // Two plains are left: enough for {2}, though the giant costs {3}{g}{g}.
        Cast(game, giant);
        Assert.Equal(Zone.Battlefield, game.State.Object(giant).Zone);
        Assert.Equal(5, game.BattlefieldOf(0).Count(x => x.Tapped && x.Card.IsLand));
    }

    [Fact]
    public void AvatarsWrathAirbendsEveryCreatureAndEachOwnerMayCastTheirs()
    {
        // "Choose up to one target creature, then airbend all other creatures."
        var game = Started("Plains", 4);
        var mine = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var theirs = Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 1);
        var airbend = Cards.Named("Avatar's Wrath").Abilities.OfType<SpellAbility>().First().Effect;
        Interpreter.Execute(airbend, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(Zone.Exile, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == mine);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == theirs);
    }

    [Fact]
    public void ThreeWishesLetsItsControllerPlayTheExiledCards()
    {
        // "Exile the top three cards of your library face down. … Until your next turn, you may play those cards. …"
        var game = Started("Island", 3);
        var top = game.P0().Library.Take(3).ToList();
        var wishes = Put(game, Cards.Named("Three Wishes"), 0, Zone.Hand);
        Cast(game, wishes);
        Assert.All(top, id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));
        Assert.Contains(game.LegalActions(P0), x => x is PlayLand play && top.Contains(play.Card));
    }

    [Fact]
    public void MnemonicBetrayalLetsItsControllerCastTheOpponentsGraveyardButNotPlayItsLands()
    {
        // "Exile all opponents' graveyards. You may cast spells from among those cards this turn, and mana of any type can be spent to cast them. …"
        var game = Started("Island", 4);
        Put(game, Cards.Basic("Swamp"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1, Zone.Graveyard);
        var plains = Put(game, Cards.Basic("Plains"), 1, Zone.Graveyard);
        var betrayal = Put(game, Cards.Named("Mnemonic Betrayal"), 0, Zone.Hand);
        Cast(game, betrayal);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == bear);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand play && play.Card == plains);

        Cast(game, bear);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Airbending Lesson", "Avatar's Wrath", "Aang, the Last Airbender", "Glider Staff", "Three Wishes", "Mnemonic Betrayal", "Thranduil's Decree", "Chandra, Hope's Beacon" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
