using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-one, from the user's playtest reports: paying {1}{b}{b} with two Plains, Swamps and
/// Neglected Manor ({w} or {b}) tapped the Manor for the generic, since what was left looked "more even" counted by color;
/// a source that makes either color is kept over a basic that makes one of them. And the bot played its last card, a land,
/// with eight lands out and a seven-drop the costliest left in its library: the two lands to spare are wanted only below six.
/// </summary>
public sealed class EngineRoundNineHundredFiftyOneTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        if (game.State.Object(id).Tapped)
            game.Emit(new Untapped(id));
        return id;
    }

    [Theory]
    // The generic is paid by a Plains, the Manor kept.
    [InlineData("{1}{B}{B}", "Plains,Swamp,Swamp")]
    // Nothing else can pay the third black: the Manor is tapped for it.
    [InlineData("{B}{B}{B}", "Neglected Manor,Swamp,Swamp")]
    public void A_land_making_either_color_is_kept_over_a_basic(string cost, string tapped)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var lands = new Dictionary<ObjectId, string>();
        foreach (var name in new[] { "Swamp", "Neglected Manor", "Swamp", "Plains", "Plains" })
            lands[Put(game, name == "Neglected Manor" ? Cards.Named(name) : Cards.Basic(name))] = name;
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost));
        Assert.Equal(tapped, string.Join(",", plan.Select(x => lands[x.Source.Id]).Order()));
    }

    [Theory]
    // Eight lands, a seven-drop the costliest it could draw: held.
    [InlineData(8, 7, true)]
    // Seven lands for a seven-drop: held too, from six lands up.
    [InlineData(7, 7, true)]
    // Six lands short of the seven-drop: played.
    [InlineData(6, 7, false)]
    // Few lands still keep two to spare: four lands and two-drops, held; three, played.
    [InlineData(4, 2, true)]
    [InlineData(3, 2, false)]
    public void A_last_land_is_held_once_the_costliest_card_is_covered(int lands, int costliest, bool held)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20), (Cards.Vanilla("Big", "{" + (costliest - 1) + "}{B}", 5, 5), 10)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var id in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, lands))
            Put(game, Cards.Basic("Swamp"));
        var last = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(last, Cards.Basic("Swamp"), P0, P0, Zone.Hand)));
        Assert.Equal(held, Restraint.HoldLastLand(game.State, P0));
    }
}
