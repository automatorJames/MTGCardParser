using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirtieth engine round: prepared permanents, whose spell half is cast as a copy while they're prepared, which unprepares them.</summary>
public sealed class EngineRoundThirtyTests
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

    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), first ?? new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        return game;
    }

    static List<CastSpell> CopyOffers(Game game, ObjectId permanent) =>
        game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == permanent && x.Alternative == Game.PreparedCopyCast).ToList();

    [Fact]
    public void APreparedCreatureEntersPreparedAndCastsACopyOfItsSpellOnce()
    {
        var game = Started();
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), 0);
        var seeker = Put(game, Cards.Named("Spellbook Seeker // Careful Study"), 0);
        Assert.True(Game.IsPrepared(game.State.Object(seeker)));
        Assert.True(Filters.Designated(game.State, game.State.Object(seeker), "Prepared"));
        var objects = game.State.Objects.Count;

        var offer = Assert.Single(CopyOffers(game, seeker));
        game.Take(offer, new PlayerId(0));

        // The copy is a token spell on the stack; the creature stays where it was, unprepared.
        var copy = Assert.Single(game.State.Stack);
        var spell = game.State.Object(copy.Spell.Value);
        Assert.True(spell.IsToken);
        Assert.Equal("Careful Study", spell.Card.Name);
        Assert.Equal(Zone.Battlefield, game.State.Object(seeker).Zone);
        Assert.False(Game.IsPrepared(game.State.Object(seeker)));
        Assert.Empty(CopyOffers(game, seeker));

        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.Log.OfType<Drew>().Count(x => x.Player == new PlayerId(0)));
        Assert.Equal(objects, game.State.Objects.Count);
    }

    [Fact]
    public void AnUnpreparedCreatureOffersNoCopy()
    {
        var game = Started();
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), 0);
        var seeker = Put(game, Cards.Named("Spellbook Seeker // Careful Study"), 0);
        game.Emit(new ChoiceRecorded(seeker, Game.PreparedChoice, "false"));

        Assert.Empty(CopyOffers(game, seeker));
        // The reminder text's "unprepares it" isn't a static ability of the card.
        Assert.DoesNotContain(Cards.Named("Spellbook Seeker // Careful Study").Abilities, a => a is StaticAbility { Effect: BecomesAspect });
    }

    [Fact]
    public void ACreatureBecomesPreparedByItsTrigger()
    {
        var game = Started(new PassiveAgent());
        var prodigy = Put(game, Cards.Named("Woodwork Prodigy // Soul Tether"), 0);
        Assert.False(Game.IsPrepared(game.State.Object(prodigy)));

        // "At the beginning of your upkeep, if this creature isn't prepared, it becomes prepared."
        game.PlayTurn(new PlayerId(1));
        game.PlayTurn(new PlayerId(0));

        Assert.True(Game.IsPrepared(game.State.Object(prodigy)));
        // Leaving the battlefield ends the designation.
        game.MoveToZone(prodigy, Zone.Hand);
        Assert.False(Game.IsPrepared(game.State.Object(prodigy)));
    }

    [Fact]
    public void AnAbilityThatTriggersOnlyOnceEachTurnTriggersOnce()
    {
        var game = Started(new PassiveAgent());
        var assembler = Put(game, Cards.Named("Mechan Assembler"), 0);
        var trinket = new CardDefinition("Trinket", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null, [], [], []);

        // "Whenever another artifact you control enters, create a 2/2 robot. This ability triggers only once each turn."
        Put(game, trinket, 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);

        // The robot that entered doesn't make another, and nor does a second artifact this turn.
        Put(game, trinket, 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);

        // Next turn it triggers again.
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(0)));
        Put(game, trinket, 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.Card.IsToken));
        Assert.Equal(assembler, game.BattlefieldOf(0).First().Id);
    }

    [Fact]
    public void PreparedCardsLowerWithoutBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Spellbook Seeker // Careful Study", "Woodwork Prodigy // Soul Tether", "Scathing Shadelock // Venomous Words" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
