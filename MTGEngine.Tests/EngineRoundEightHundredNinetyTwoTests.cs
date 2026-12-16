using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-two, from game-auditor reports. A manifested Sheltered by Ghosts was put into
/// the graveyard as an unattached aura: the state-based actions read the printed card, and a face-down permanent is a
/// nameless 2/2 with no subtypes (708.2); they read its face-down values now, as do the counters it enters with and its
/// own entry replacements. Abandoned Campground entered tapped with the opponent at 13: "a player has 13 or less life"
/// asked only the first player; it asks each, and "each player has …" asks all. Acrobatic Cheerleader's "this ability
/// triggers only once" fired every turn; it's noted on the permanent. Vicious Clown didn't see Patched Plaything enter
/// as a 2/1: what triggers on a permanent entering sees it with the counters it entered with (614.1c).
/// </summary>
public sealed class EngineRoundEightHundredNinetyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Eager(), new Eager(), 0);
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

    static void Cast(Game game, string name, params string[] lands)
    {
        foreach (var land in lands)
            Put(game, Cards.Basic(land), P0);
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static void SetLife(Game game, PlayerId player, int life) => game.Emit(new LifeChanged(player, life - game.State.Player(player).Life, "test"));

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static ObjectId Manifested(Game game, string name)
    {
        var card = Put(game, Cards.Named(name), P0, Zone.Library);
        var down = game.Manifest(card, P0).Value;
        Settle(game);
        return down;
    }

    // 1. A face-down permanent is a 2/2 with no subtypes or text.

    [Fact]
    public void A_manifested_aura_stays_on_the_battlefield_as_a_2_2()
    {
        var game = Started();
        var down = Manifested(game, "Sheltered by Ghosts");
        Assert.Equal(Zone.Battlefield, game.State.Object(down).Zone);
        Assert.True(game.State.Object(down).FaceDown);
        Assert.Equal((2, 2), (Traits(game, down).Power, Traits(game, down).Toughness));
    }

    [Fact]
    public void A_face_up_aura_attached_to_nothing_is_still_put_into_the_graveyard()
    {
        var game = Started();
        var down = Manifested(game, "Sheltered by Ghosts");
        // Turned face up it's an aura enchanting nothing (704.5m).
        game.Emit(new TurnedFace(down, FaceDown: false));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(down).Zone);
    }

    [Fact]
    public void A_manifested_planeswalker_has_no_loyalty_and_stays()
    {
        var game = Started();
        var down = Manifested(game, "Jace Beleren");
        Assert.Equal(Zone.Battlefield, game.State.Object(down).Zone);
        Assert.Equal(0, game.State.Object(down).CountersOf("loyalty"));
    }

    [Fact]
    public void A_manifested_land_that_enters_tapped_enters_untapped()
    {
        var game = Started();
        SetLife(game, P0, 20);
        SetLife(game, P1, 20);
        var down = Manifested(game, "Abandoned Campground");
        Assert.False(game.State.Object(down).Tapped);
    }

    // 2. "A player has 13 or less life": any of them.

    [Fact]
    public void Campground_enters_untapped_when_the_opponent_has_13_life()
    {
        var game = Started();
        SetLife(game, P1, 13);
        var land = Put(game, Cards.Named("Abandoned Campground"), P0);
        Assert.False(game.State.Object(land).Tapped);
    }

    [Fact]
    public void Campground_enters_untapped_when_you_have_13_life()
    {
        var game = Started();
        SetLife(game, P0, 13);
        var land = Put(game, Cards.Named("Abandoned Campground"), P0);
        Assert.False(game.State.Object(land).Tapped);
    }

    [Fact]
    public void Campground_enters_tapped_when_both_have_more_than_13()
    {
        var game = Started();
        SetLife(game, P0, 14);
        SetLife(game, P1, 20);
        var land = Put(game, Cards.Named("Abandoned Campground"), P0);
        Assert.True(game.State.Object(land).Tapped);
    }

    [Fact]
    public void Ghazban_ogre_goes_to_the_player_with_more_life_than_each_other()
    {
        var game = Started();
        var ogre = Put(game, Cards.Named("Ghazbán Ogre"), P0);
        SetLife(game, P1, 25);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(P1, game.State.Object(ogre).Controller);
    }

    [Fact]
    public void Ghazban_ogre_stays_when_its_controller_has_more_life()
    {
        var game = Started();
        var ogre = Put(game, Cards.Named("Ghazbán Ogre"), P0);
        SetLife(game, P1, 15);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(P0, game.State.Object(ogre).Controller);
    }

    // 3. "This ability triggers only once."

    static void SecondMain(Game game, int turn)
    {
        game.Emit(new TurnBegan(turn, P0));
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);
    }

    [Fact]
    public void Cheerleader_gets_one_flying_counter_in_its_life()
    {
        var game = Started();
        var cheerleader = Put(game, Cards.Named("Acrobatic Cheerleader"), P0);
        game.Emit(new Tapped(cheerleader));
        SecondMain(game, 3);
        Assert.Equal(1, game.State.Object(cheerleader).CountersOf("flying"));
        SecondMain(game, 5);
        SecondMain(game, 7);
        Assert.Equal(1, game.State.Object(cheerleader).CountersOf("flying"));
    }

    [Fact]
    public void Cheerleader_untapped_hasnt_used_its_once()
    {
        var game = Started();
        var cheerleader = Put(game, Cards.Named("Acrobatic Cheerleader"), P0);
        SecondMain(game, 3);
        Assert.Equal(0, game.State.Object(cheerleader).CountersOf("flying"));
        game.Emit(new Tapped(cheerleader));
        SecondMain(game, 5);
        Assert.Equal(1, game.State.Object(cheerleader).CountersOf("flying"));
    }

    [Fact]
    public void Cheerleader_back_from_the_graveyard_is_a_new_object_and_triggers_again()
    {
        var game = Started();
        var cheerleader = Put(game, Cards.Named("Acrobatic Cheerleader"), P0);
        game.Emit(new Tapped(cheerleader));
        SecondMain(game, 3);
        game.MoveToZone(cheerleader, Zone.Graveyard);
        game.MoveToZone(cheerleader, Zone.Battlefield, P0);
        game.Emit(new Tapped(cheerleader));
        SecondMain(game, 5);
        Assert.Equal(1, game.State.Object(cheerleader).CountersOf("flying"));
    }

    // 4. An entering creature is seen with the counters it enters with.

    [Fact]
    public void Clown_sees_patched_plaything_enter_as_a_2_1()
    {
        var game = Started();
        var clown = Put(game, Cards.Named("Vicious Clown"), P0);
        Cast(game, "Patched Plaything", "Plains", "Plains", "Plains");
        Assert.Equal(4, Traits(game, clown).Power);
    }

    [Fact]
    public void Clown_ignores_patched_plaything_not_cast_from_hand()
    {
        var game = Started();
        var clown = Put(game, Cards.Named("Vicious Clown"), P0);
        Put(game, Cards.Named("Patched Plaything"), P0);
        Settle(game);
        Assert.Equal(2, Traits(game, clown).Power);
    }

    [Fact]
    public void Clown_ignores_a_1_1_that_enters_with_two_plus_one_counters()
    {
        var game = Started();
        var clown = Put(game, Cards.Named("Vicious Clown"), P0);
        var quartermasters = Put(game, Cards.Named("Salt Road Quartermasters"), P0);
        Settle(game);
        Assert.Equal(3, Traits(game, quartermasters).Power);
        Assert.Equal(2, Traits(game, clown).Power);
    }

    [Fact]
    public void Clown_still_sees_a_2_2_enter()
    {
        var game = Started();
        var clown = Put(game, Cards.Named("Vicious Clown"), P0);
        Put(game, Bear(), P0);
        Settle(game);
        Assert.Equal(4, Traits(game, clown).Power);
    }
}
