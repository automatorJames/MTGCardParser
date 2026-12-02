using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The seventy-ninth engine round: conditional casting permissions (free, as though with flash, from the graveyard) and a permanent's chosen modes.</summary>
public sealed class EngineRoundSeventyNineTests
{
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

    static Game Started(string land, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static List<CastSpell> Casts(Game game, ObjectId card, int player = 0) =>
        game.LegalActions(new PlayerId(player)).OfType<CastSpell>().Where(x => x.Card == card).ToList();

    [Fact]
    public void ALegateIsCastFreeWhenTheLandsAreRight()
    {
        // Cho-Arrim Legate: "if an opponent controls a swamp and you control a plains, you may cast this spell without paying its mana cost."
        var game = Started("Plains");
        var legate = Put(game, Cards.Named("Cho-Arrim Legate"), 0, Zone.Hand);
        Assert.Single(Casts(game, legate));

        Put(game, Cards.Basic("Swamp"), 1);
        var casts = Casts(game, legate);
        Assert.Equal(2, casts.Count);
        game.Take(Assert.Single(casts, x => x.Alternative >= 0), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(legate).Zone);
        Assert.All(game.BattlefieldOf(0).Where(x => x.Card.IsLand), x => Assert.False(x.Tapped));
    }

    [Fact]
    public void FlashUnderAConditionOpensTheOpponentsTurn()
    {
        // Illusion Spinners: "you may cast this spell as though it had flash if you control a faerie."
        var game = Started("Island", 5);
        var spinners = Put(game, Cards.Named("Illusion Spinners"), 0, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(1)));
        Assert.Empty(Casts(game, spinners));

        Put(game, Cards.Vanilla("Sprite", "{U}", 1, 1, "Faerie"), 0);
        Assert.Single(Casts(game, spinners));
    }

    [Fact]
    public void AGraveyardCastUnderAConditionIsOfferedOnceItHolds()
    {
        // Oathsworn Vampire: "you may cast this card from your graveyard if you gained life this turn."
        var game = Started("Swamp");
        var vampire = Put(game, Cards.Named("Oathsworn Vampire"), 0, Zone.Graveyard);
        Assert.Empty(Casts(game, vampire));

        game.Emit(new LifeChanged(new PlayerId(0), 2, "test"));
        game.Take(Assert.Single(Casts(game, vampire)), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(vampire).Zone);
    }

    [Fact]
    public void ASiegesChosenModeIsItsAbility()
    {
        // Citadel Siege: "as this enchantment enters, choose khans or dragons. • khans — at the beginning of combat on your turn, put two +1/+1 counters
        // on target creature you control. • dragons — at the beginning of combat on each opponent's turn, tap target creature that player controls."
        var game = Started("Plains");
        var mine = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var theirs = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        var siege = Put(game, Cards.Named("Citadel Siege"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, siege)), new PlayerId(0));
        game.ResolveStack();

        var chosen = game.State.Object(siege).Chosen("TarkirFaction");
        Assert.Contains(chosen, new[] { "Khans", "Dragons" });
        Assert.Equal(2, game.State.Object(siege).Card.Abilities.Count(a => a is TriggeredAbility { If: MTGRulesIR.Model.ChoiceMade }));

        game.PlayTurn(new PlayerId(0));
        game.PlayTurn(new PlayerId(1));
        if (chosen == "Khans")
        {
            Assert.Equal(2, game.State.Object(mine).CountersOf("+1/+1"));
            Assert.Equal(0, game.State.Object(theirs).CountersOf("+1/+1"));
        }
        else
        {
            Assert.True(game.State.Object(theirs).Tapped);
            Assert.Equal(0, game.State.Object(mine).CountersOf("+1/+1"));
        }
    }
}
