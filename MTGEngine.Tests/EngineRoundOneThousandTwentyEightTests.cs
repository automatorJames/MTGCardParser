using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyEightTests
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

    // Batch 1027: at 3 life against a lethal Griselbrand, Search cast Gerrard's Verdict with Caves of Koilos, its only white
    // source, and couldn't cast Dromar's Charm's "you gain 5 life".
    [Theory]
    [InlineData(3, true)]
    [InlineData(9, false)]
    public void Bot_keeps_mana_for_the_life_gain_that_survives(int life, bool held)
    {
        var game = Start();
        foreach (var land in new[] { "Caves of Koilos", "Swamp", "Island", "Island" })
            Put(game, land == "Caves of Koilos" ? Cards.Named(land) : Cards.Basic(land), P0, Zone.Battlefield);
        var verdict = Put(game, Cards.Named("Gerrard's Verdict"), P0, Zone.Hand);
        Put(game, Cards.Named("Dromar's Charm"), P0, Zone.Hand);
        Put(game, Cards.Named("Griselbrand"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == verdict);

        Assert.Equal(held, MTGEngine.Agents.Heuristics.Restraint.SpendsLifeSaver(game.State, P0, cast));
    }

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            _ => DecisionResponse.Pass,
        };
    }

    // Batch 1028: under Show and Tell the opponent chose first and their card entered before the caster chose.
    [Fact]
    public void Show_and_tell_asks_the_active_player_first_and_puts_the_cards_in_together()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), new Yes(), new Yes(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var show = Put(game, Cards.Named("Show and Tell"), P0, Zone.Hand);
        var omniscience = Put(game, Cards.Named("Omniscience"), P0, Zone.Hand);
        var lich = Put(game, Cards.Named("Havengul Lich"), P1, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == show), P0);
        var before = game.Log.Count;
        game.ResolveStack();

        var events = game.Log.Skip(before).ToList();
        var choices = events.Select((e, i) => (e, i)).Where(x => x.e is MTGEngine.Core.ChoiceMade).ToList();
        Assert.Equal(P0, ((MTGEngine.Core.ChoiceMade)choices[0].e).Player);
        Assert.Equal(P1, ((MTGEngine.Core.ChoiceMade)choices[1].e).Player);
        var entered = events.Select((e, i) => (e, i)).Where(x => x.e is ZoneMoved { To: Zone.Battlefield }).ToList();
        Assert.Equal(2, entered.Count);
        Assert.True(entered.Min(x => x.i) > choices[1].i);
        Assert.Equal(Zone.Battlefield, game.State.Object(omniscience).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(lich).Zone);
    }

    // Batch 1028: Search's Extinction Event chose even by default, exiling its own Polukranos and Scavenging Ooze for three
    // 1/1 Narcomoebas, when odd took four of the opponent's creatures and none of its own.
    [Fact]
    public void Bot_extinction_event_chooses_the_parity_that_hurts_the_opponent()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var polukranos = Put(game, Cards.Named("Polukranos, Unchained"), P0, Zone.Battlefield);
        var ooze = Put(game, Cards.Named("Scavenging Ooze"), P0, Zone.Battlefield);
        var narcomoeba = Put(game, Cards.Named("Narcomoeba"), P1, Zone.Battlefield);
        var ones = Enumerable.Range(0, 4).Select(_ => Put(game, Cards.Vanilla("Test Crab", "{U}", 1, 1, "Crab"), P1, Zone.Battlefield)).ToList();
        var extinction = Put(game, Cards.Named("Extinction Event"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == extinction), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(polukranos).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(ooze).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(narcomoeba).Zone);
        Assert.All(ones, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
    }

    // Batch 1028: Merfolk Secretkeeper's adventure, Venture Deeper, couldn't be cast: its creature has no text, and the card had
    // been left out of the corpus as vanilla.
    [Fact]
    public void Merfolk_secretkeepers_adventure_mills_four()
    {
        var game = Start();
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var keeper = Put(game, Cards.Named("Merfolk Secretkeeper // Venture Deeper"), P0, Zone.Hand);
        var adventure = game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == keeper && x.Alternative == Game.BackFaceCast);
        int Libraries() => game.State.Player(P0).Library.Count + game.State.Player(P1).Library.Count;
        var library = Libraries();
        game.Take(adventure, P0);
        Settle(game);

        Assert.Equal(library - 4, Libraries());
        Assert.Equal(Zone.Exile, game.State.Object(keeper).Zone);
    }
}
