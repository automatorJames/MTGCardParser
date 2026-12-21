using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Measures and narrowings read on resolution: "with mana value less than or equal to your devotion to black" (Grim Servant), "if your
/// devotion to white and black is seven or greater" (March of the Canonized), "each opponent gets a number of rad counters equal to its
/// power" (Feral Ghoul), "… or …, whichever is greater" (Prophet of the Scarab), "with base power and toughness 2/2" (Duskana) and
/// "artifacts without mana abilities" (Midnight Arsonist).
/// </summary>
public sealed class MomentFiltersAndAmountsTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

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

    static CardDefinition Creature(string name, int power, int toughness, string cost = "{1}", params string[] subtypes) =>
        new(name, ManaCost.Parse(cost), [], ["Creature"], [.. subtypes], power, toughness, null, [], [], []);

    static Game Started(CardDefinition library = null)
    {
        var deck = library is null ? Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)) : Cards.DeckOf("A", (library, 30));
        var game = GameExtensions.Started(deck, Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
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

    static int Hand(Game game, PlayerId player) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == player);

    [Theory]
    [InlineData("{B}{B}", true)]
    [InlineData("{1}", false)]
    public void Grim_servant_finds_a_card_no_costlier_than_your_devotion_to_black(string other, bool found)
    {
        var game = Started(Creature("Giant", 6, 6, "{5}{B}"));
        Put(game, Creature("Shade", 1, 1, other), 0);
        var wanted = Put(game, Creature("Rat", 1, 1, "{2}{B}"), 0, Zone.Library);
        Put(game, Cards.Named("Grim Servant"), 0);
        Settle(game);

        // Devotion is 1 (Grim Servant) plus the shade's: the rat (mana value 3) is found only with {B}{B}.
        Assert.Equal(found ? Zone.Hand : Zone.Library, game.State.Object(wanted).Zone);
        Assert.Equal(17, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(7, 1)]
    [InlineData(6, 0)]
    public void March_of_the_canonized_needs_devotion_of_seven(int symbols, int demons)
    {
        var game = Started();
        Put(game, Cards.Named("March of the Canonized"), 0);
        Put(game, Creature("Saint", 1, 1, string.Concat(Enumerable.Repeat("{W}", symbols - 2))), 0);
        game.Emit(new TurnBegan(4, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        // The march itself brings {W}{W}.
        Assert.Equal(demons, game.State.Objects.Values.Count(x => x.Zone == Zone.Battlefield && x.Card.Subtypes.Contains("Demon")));
    }

    [Fact]
    public void Feral_ghoul_gives_rad_counters_equal_to_its_last_power()
    {
        var game = Started();
        var ghoul = Put(game, Cards.Named("Feral Ghoul"), 0);
        game.Emit(new CountersChanged(ghoul, "+1/+1", 1));
        game.MoveToZone(ghoul, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(3, game.State.Player(P1).CountersOf("rad"));
        Assert.Equal(0, game.State.Player(P0).CountersOf("rad"));
    }

    [Theory]
    [InlineData(1, 4, 4)]
    [InlineData(3, 1, 4)]
    public void Prophet_of_the_scarab_draws_the_greater_count(int zombiesInPlay, int zombieCards, int drawn)
    {
        var game = Started();
        for (var i = 0; i < zombiesInPlay; i++)
            Put(game, Creature("Ghoul", 2, 2, "{1}", "Zombie"), 0);
        for (var i = 0; i < zombieCards; i++)
            Put(game, Creature("Ghoul", 2, 2, "{1}", "Zombie"), 0, Zone.Graveyard);
        var before = Hand(game, P0);
        Put(game, Cards.Named("Prophet of the Scarab"), 0);
        Settle(game);

        // The prophet is a zombie too.
        Assert.Equal(drawn, Hand(game, P0) - before);
    }

    [Fact]
    public void Duskana_counts_only_creatures_with_base_power_and_toughness_two_two()
    {
        var game = Started();
        Put(game, Creature("Bear", 2, 2), 0);
        var grown = Put(game, Creature("Cub", 2, 2), 0);
        game.Emit(new CountersChanged(grown, "+1/+1", 1));
        Put(game, Creature("Wall", 2, 3), 0);
        Put(game, Creature("Ox", 2, 2), 1);
        var before = Hand(game, P0);
        Put(game, Cards.Named("Duskana, the Rage Mother"), 0);
        Settle(game);

        // The bear and the cub (its base stays 2/2); not the wall, nor the opponent's ox.
        Assert.Equal(2, Hand(game, P0) - before);
    }

    [Fact]
    public void Midnight_arsonist_can_destroy_only_artifacts_without_mana_abilities()
    {
        var game = Started();
        var treasure = game.CreateToken(new TokenSpec(Predefined: "Treasure"), P1);
        var statue = Put(game, new CardDefinition("Statue", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []), 1);
        Put(game, Cards.Named("Midnight Arsonist"), 0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(treasure).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(statue).Zone);
    }
}
