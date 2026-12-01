using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-seventh engine round: attacks at you, cards put into your graveyard from anywhere, the creature type of your choice, and targeting rules with qualifiers.</summary>
public sealed class EngineRoundFiftySevenTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(string land = "Swamp")
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void BloodReckoningTaxesCreaturesAttackingItsController()
    {
        var game = Started();
        Put(game, Cards.Named("Blood Reckoning"), 1);
        Put(game, Cards.Named("Blood Reckoning"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        // "Whenever a creature attacks you or a planeswalker you control, that creature's controller loses 1 life": the opponent's, not your own.
        game.Emit(new AttackersDeclared(new PlayerId(0), [bear]));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(19, game.P0().Life);
        Assert.Equal(20, game.P1().Life);
    }

    [Fact]
    public void CountrysideCrusherGrowsAsLandCardsReachYourGraveyard()
    {
        var game = Started();
        var crusher = Put(game, Cards.Named("Countryside Crusher"), 0);
        var mine = game.P0().Library[0];
        var theirs = game.P1().Library[0];
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        // "Whenever a land card is put into your graveyard from anywhere, put a +1/+1 counter on this creature."
        game.MoveToZone(mine, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(crusher).CountersOf("+1/+1"));

        // An opponent's land, or a creature of yours, doesn't count.
        game.MoveToZone(theirs, Zone.Graveyard);
        game.MoveToZone(bear, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(crusher).CountersOf("+1/+1"));
    }

    [Fact]
    public void ExtinctionDestroysTheChosenCreatureType()
    {
        var game = Started();
        var mine = Put(game, Cards.Vanilla("Goblin Grunt", "{R}", 1, 1, "Goblin"), 0);
        var theirs = Put(game, Cards.Vanilla("Goblin Brute", "{2}{R}", 2, 2, "Goblin"), 1);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        var extinction = Put(game, Cards.Named("Extinction"), 0, Zone.Hand);

        // "Destroy all creatures of the creature type of your choice": the type most of your creatures share is offered first.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == extinction), new PlayerId(0));
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is MTGEngine.Core.ChoiceMade { Prompt: "CreatureType", Choice: "Goblin" });
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Empty(game.ProcessChoices);
    }

    [Fact]
    public void ArtifactWardKeepsAbilitiesFromArtifactSourcesOffTheEnchantedCreature()
    {
        var game = Started("Island");
        var warded = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Named("Artifact Ward"), 0, attachTo: warded);
        var other = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), 0);
        var needle = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 1);

        // The needle's "when this artifact enters, tap up to one target artifact or creature and put two stun counters on it": the warded creature isn't a legal target of an artifact's ability.
        var trigger = Cards.Named("Lodestone Needle // Guidestone Compass").Abilities.OfType<TriggeredAbility>().First();
        var slot = MTGEngine.Core.TargetSlots.Of([trigger.Effect]).First();
        var candidates = MTGEngine.Core.TargetSlots.Candidates(slot, game, new PlayerId(1), needle);
        Assert.Contains(TargetRef.Of(other), candidates);
        Assert.Contains(TargetRef.Of(needle), candidates);
        Assert.DoesNotContain(TargetRef.Of(warded), candidates);
    }

    [Fact]
    public void GaeasRevengeCantBeTargetedByNongreenSources()
    {
        var game = Started("Island");
        var revenge = Put(game, Cards.Named("Gaea's Revenge"), 1);
        var needle = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 0, Zone.Hand);

        // "This creature can't be the target of nongreen spells or abilities from nongreen sources": a blue artifact's ability finds no target.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == needle), new PlayerId(0));
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(0, game.State.Object(revenge).CountersOf("stun"));
        Assert.False(game.State.Object(revenge).Tapped);
    }
}
