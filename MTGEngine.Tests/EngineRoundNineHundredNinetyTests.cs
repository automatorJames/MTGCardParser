
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Sweep backlog (round 926's flashback-only check): any card the graveyard can use again wants its mana.
    [Fact]
    public void The_bot_plays_its_last_land_with_an_unearth_card_in_the_graveyard()
    {
        static bool Holds(bool unearth)
        {
            var game = Start();
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
            Put(game, Cards.Basic("Forest"), P0, Zone.Hand);
            if (unearth)
                Put(game, Cards.Named("Anathemancer"), P0, Zone.Graveyard);
            return MTGEngine.Agents.Heuristics.Restraint.HoldLastLand(game.State, P0);
        }
        // Anathemancer's unearth costs seven: the land is worth playing.
        Assert.False(Holds(unearth: true));
        // Negative case: nothing to spend it on, two lands to spare, so it's kept.
        Assert.True(Holds(unearth: false));
    }

    // Sweep backlog (round 902's pain-land check reached only "{T}" costs): a pay-life mana ability alone is life thrown away.
    [Fact]
    public void The_bot_doesnt_pay_life_for_mana_with_nothing_to_spend_it_on()
    {
        var game = Start();
        var confluence = Put(game, Cards.Named("Mana Confluence"), P0, Zone.Battlefield);
        var pay = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == confluence);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, pay));

        // Negative case: a land whose mana costs only a tap isn't judged pointless by this rule.
        var cliffs = Put(game, Cards.Named("Swiftwater Cliffs"), P0, Zone.Battlefield);
        game.Emit(new Untapped(cliffs));
        Assert.All(game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == cliffs), a => Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, a)));
    }

    [Fact]
    public void Paying_for_Carrier_Thrall_keeps_the_Forest_for_Blisterpod()
    {
        static bool ForestKept(bool blisterpod)
        {
            var game = Start();
            var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
            // The hand of the game: black cards that one Swamp can't cast either, and Blisterpod.
            Put(game, Cards.Named("Grim Haruspex"), P0, Zone.Hand);
            Put(game, Cards.Named("Despoiler of Souls"), P0, Zone.Hand);
            Put(game, Cards.Named("Zulaport Cutthroat"), P0, Zone.Hand);
            if (blisterpod)
                Put(game, Cards.Named("Blisterpod"), P0, Zone.Hand);
            var thrall = Put(game, Cards.Named("Carrier Thrall"), P0, Zone.Hand);
            var plan = ManaPayment.Plan(game.State, P0, Cards.Named("Carrier Thrall").ManaCost, purpose: new ManaPayment.Purpose(Spell: game.State.Object(thrall)));
            return plan.All(x => x.Source.Id != forest);
        }
        Assert.True(ForestKept(blisterpod: true));
        // Negative case: with only black cards waiting, a Swamp is kept for them.
        Assert.False(ForestKept(blisterpod: false));
    }

    [Fact]
    public void The_bot_taps_the_opponents_creature_and_untaps_its_own()
    {
        var game = Start();
        var theirs = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var mine = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        for (var seed = 1; seed <= 20; seed++)
        {
            var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(seed);
            Assert.Equal(0, bot.Decide(game.State, new ChooseOne(P0, "Tap or untap Bear?", ["Tap", "Untap"]) { Subject = theirs }).Index);
            // Negative case: its own creature is untapped, never tapped.
            Assert.Equal(1, bot.Decide(game.State, new ChooseOne(P0, "Tap or untap Bear?", ["Tap", "Untap"]) { Subject = mine }).Index);
        }
    }
}
