using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyThreeTests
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

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    // Batch 1032: after Ad Nauseam emptied its library the bot cast Spoils of the Vault twice, finding nothing.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Bot_doesnt_dig_in_an_empty_library(bool empty, bool nothing)
    {
        var game = Start();
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var spoils = Put(game, Cards.Named("Spoils of the Vault"), P0, Zone.Hand);
        if (empty)
            foreach (var id in game.State.Player(P0).Library.ToList())
                game.MoveToZone(id, Zone.Exile);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spoils);

        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, cast));
    }

    // Batch 1033: Kaldra Compleat's "whenever this creature deals combat damage to a creature, exile that creature" exiled
    // Murmuring Mystic from the graveyard, where it had died before the trigger went on the stack (rule 400.7).
    [Theory]
    [InlineData(9, Zone.Graveyard)]
    [InlineData(1, Zone.Exile)]
    public void Kaldra_compleat_doesnt_exile_a_creature_that_died(int damage, Zone where)
    {
        var game = Start();
        var kaldra = Put(game, Cards.Named("Kaldra Compleat"), P0, Zone.Battlefield);
        Settle(game);
        var germ = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P0).Id;
        Assert.Equal(germ, game.State.Object(kaldra).AttachedTo);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);

        game.DealDamage(germ, TargetRef.Of(bears), damage, combat: true);
        Settle(game);

        Assert.Equal(where, game.State.Object(bears).Zone);
    }

    // Batch 1033: Urza's Saga's chapter III ("an artifact card with mana cost {0} or {1}") found Sewer-veillance Cam, {U}.
    [Fact]
    public void Urzas_saga_doesnt_find_a_colored_one_drop()
    {
        var saga = Cards.Named("Urza's Saga");
        var wanted = saga.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<SearchLibrary>().Single().Wanted.OfType<ObjectSelector>().Single();
        var game = Start();
        var cam = Put(game, Cards.Named("Sewer-veillance Cam"), P0, Zone.Library);
        var mox = Put(game, Cards.Named("Ornithopter"), P0, Zone.Library);

        Assert.False(Filters.Matches(game.State, wanted.Filter, game.State.Object(cam), P0, null));
        Assert.True(Filters.Matches(game.State, wanted.Filter, game.State.Object(mox), P0, null));
    }

    /// <summary>Picks the most X offered, and the first of everything else, noting the most X offered.</summary>
    sealed class Greedy : IDecisionMaker
    {
        public int MostX = -1;
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseNumber { Prompt: "Choose X" } number)
            {
                MostX = number.Max;
                return new DecisionResponse(Number: number.Max);
            }
            if (decision is ChooseTargets targets)
                return DecisionResponse.Of(targets.Candidates.Take(targets.Max));
            return _rest.Decide(state, decision);
        }
    }

    // Batch 1033: Search cast Indomitable Creativity with X=4 at two targets (601.2c), and only its own exiled card was put
    // onto the battlefield: the opponent's Mystic Enforcer stayed in exile ("those" named the last player's alone).
    [Fact]
    public void Indomitable_creativity_takes_x_up_to_its_targets_and_puts_every_exiled_card_in()
    {
        var greedy = new Greedy();
        var game = Start(greedy);
        for (var n = 0; n < 7; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var creativity = Put(game, Cards.Named("Indomitable Creativity"), P0, Zone.Hand);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var enforcer = Put(game, Cards.Named("Mystic Enforcer"), P1, Zone.Library);
        game.MoveToZone(enforcer, Zone.Library);
        var gearhulk = Put(game, Cards.Named("Torrential Gearhulk"), P0, Zone.Library);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Library.Where(id => id != enforcer && id != gearhulk).ToList())
                game.MoveToZone(id, Zone.Exile);
        game.Emit(new PriorityGiven(P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == creativity), P0);
        Settle(game);

        Assert.Equal(2, greedy.MostX);
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(enforcer).Zone);
        Assert.Equal(P1, game.State.Object(enforcer).Controller);
        Assert.Equal(Zone.Battlefield, game.State.Object(gearhulk).Zone);
    }

    // Batch 1033: Search activated Cursed Scroll all game naming the opponent's creatures (never in its hand), even with
    // Covetous Dragon its only card; and with an empty hand it activated two Scrolls, Ancient Tomb hurting it for nothing.
    [Fact]
    public void Bot_names_a_card_in_its_own_hand_for_cursed_scroll()
    {
        var game = Start();
        var scroll = Put(game, Cards.Named("Cursed Scroll"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        Put(game, Cards.Named("Covetous Dragon"), P0, Zone.Hand);
        var options = Choices.Options("CardName", P0, EffectContext.Snapshot(game.State, P0, scroll), null);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(1);

        var named = bot.Decide(game.State, new ChooseOne(P0, "Name a card", options) { NamingFor = scroll, AnyName = "CardName" }).Index;

        Assert.Equal("Covetous Dragon", options[named]);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Cursed_scroll_with_an_empty_hand_is_pointless(bool held, bool pointless)
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var scroll = Put(game, Cards.Named("Cursed Scroll"), P0, Zone.Battlefield);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        if (held)
            Put(game, Cards.Named("Covetous Dragon"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == scroll);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
    }
}
