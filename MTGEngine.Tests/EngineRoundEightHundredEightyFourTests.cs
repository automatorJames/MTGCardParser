using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-four, from a playtest report: paying a cost taps the lands that leave the most colors
/// untapped. With two Mountains and two Plains, {1}{r} tapped both Mountains (generic mana took the next source in order);
/// now it taps a Mountain and a Plains, so {w} or {r} is still there.
/// </summary>
public sealed class EngineRoundEightHundredEightyFourTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return id;
    }

    static (Game Game, Dictionary<ObjectId, string> Lands) Table(params string[] lands)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, lands.ToDictionary(x => Put(game, Cards.Basic(x)), x => x));
    }

    static List<string> Tapped(Game game, Dictionary<ObjectId, string> lands, string cost) =>
        ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost)).Select(x => lands[x.Source.Id]).OrderBy(x => x).ToList();

    static List<string> Untapped(Game game, Dictionary<ObjectId, string> lands, string cost)
    {
        var tapped = ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost)).Select(x => x.Source.Id).ToHashSet();
        return lands.Where(x => !tapped.Contains(x.Key)).Select(x => x.Value).OrderBy(x => x).ToList();
    }

    [Fact]
    public void Generic_mana_is_taken_from_the_color_there_is_most_of()
    {
        var (game, lands) = Table("Mountain", "Mountain", "Plains", "Plains");
        Assert.Equal(["Mountain", "Plains"], Tapped(game, lands, "{1}{R}"));
    }

    [Fact]
    public void Generic_mana_keeps_every_color_where_it_can()
    {
        var (game, lands) = Table("Island", "Forest", "Mountain", "Mountain", "Mountain");
        // {1}{g}: the Forest and a Mountain, leaving an Island beside the Mountains, not the Island and nothing blue.
        Assert.Equal(["Island", "Mountain", "Mountain"], Untapped(game, lands, "{1}{G}"));
    }

    [Fact]
    public void Colored_costs_still_take_the_colors_they_need()
    {
        var (game, lands) = Table("Mountain", "Mountain", "Plains", "Plains");
        Assert.Equal(["Mountain", "Mountain"], Tapped(game, lands, "{R}{R}"));
        Assert.Equal(["Mountain", "Plains"], Tapped(game, lands, "{W}{R}"));
        Assert.Null(ManaPayment.Plan(game.State, P0, ManaCost.Parse("{R}{R}{R}")));
    }

    [Fact]
    public void Where_what_is_left_is_the_same_the_mana_spent_is_spread_across_colors()
    {
        // Round 889, from a playtest report: three Plains and an Island leave one land of one color whichever pays {2}{w}; the
        // Island is spent beside two Plains rather than kept back.
        var (game, lands) = Table("Plains", "Plains", "Plains", "Island");
        Assert.Equal(["Island", "Plains", "Plains"], Tapped(game, lands, "{2}{W}"));
        // What's left still comes first: {1}{w} from three Plains and an Island taps two Plains and keeps the Island's blue.
        Assert.Equal(["Plains", "Plains"], Tapped(game, lands, "{1}{W}"));
    }

    [Fact]
    public void The_colors_the_hand_asks_for_are_kept_before_spending_evenly()
    {
        // Two Islands and a Mountain: {1}{u} spends evenly (an Island and the Mountain) with nothing waiting, but with a red
        // card in hand it keeps the Mountain; with {1}{u}{u} in hand, two Islands are worth keeping over one.
        var (game, lands) = Table("Island", "Island", "Mountain");
        Assert.Equal(["Island", "Mountain"], Tapped(game, lands, "{1}{U}"));
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Cards.Vanilla("Goblin", "{R}", 1, 1), P0, P0, Zone.Hand)));
        Assert.Equal(["Island", "Island"], Tapped(game, lands, "{1}{U}"));

        var (wide, many) = Table("Forest", "Forest", "Forest", "Island", "Island");
        game = wide;
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Cards.Vanilla("Sprite", "{1}{U}{U}", 1, 1), P0, P0, Zone.Hand)));
        Assert.Equal(["Forest", "Island", "Island"], Untapped(game, many, "{1}{G}"));
    }

    [Fact]
    public void With_one_color_it_taps_as_many_as_it_must()
    {
        var (game, lands) = Table("Mountain", "Mountain", "Mountain");
        Assert.Equal(["Mountain", "Mountain"], Tapped(game, lands, "{1}{R}"));
    }
}
