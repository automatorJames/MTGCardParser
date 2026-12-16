using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-five, from a playtest report: a land tapped for mana by hand can be untapped again
/// (<see cref="UndoManaTap"/>) while nothing else has happened: in the same priority, its mana unspent, and the tap set
/// nothing off (a painland's damage can't be taken back). Another action or a pass ends it; agents never see it.
/// </summary>
public sealed class EngineRoundEightHundredEightyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>In the first main phase, answers each priority with the next step of a script; records what was offered.</summary>
    sealed class ScriptAgent(params Func<GameState, ImmutableList<LegalAction>, LegalAction>[] steps) : IDecisionMaker
    {
        public readonly List<ImmutableList<LegalAction>> Offered = [];
        int _step;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when state.Step == Step.Main1 && state.ActivePlayer == P0 && _step < steps.Length:
                {
                    Offered.Add(choose.Options);
                    var chosen = steps[_step++](state, choose.Options);
                    return DecisionResponse.Choose(chosen is null ? choose.Options.FindIndex(x => x is PassPriority) : choose.Options.IndexOf(chosen));
                }
                case ChooseAction choose:
                    if (state.Step == Step.Main1 && state.ActivePlayer == P0)
                        Offered.Add(choose.Options);
                    return DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority));
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == P1).Take(1));
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static Game Started(IDecisionMaker me, bool byHand = true)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new PassiveAgent(), 0);
        if (byHand)
            game.TapsForManaByHand = [P0];
        return game;
    }

    static Func<GameState, ImmutableList<LegalAction>, LegalAction> TapOf(ObjectId land) => (_, options) => options.OfType<TapForMana>().First(x => x.Source == land);
    static Func<GameState, ImmutableList<LegalAction>, LegalAction> UndoOf(ObjectId land) => (_, options) => options.OfType<UndoManaTap>().First(x => x.Source == land);

    [Fact]
    public void A_land_tapped_by_hand_untaps_and_its_mana_leaves_the_pool()
    {
        ObjectId mountain = default;
        var me = new ScriptAgent((_, o) => TapOf(mountain)(_, o), (s, o) => UndoOf(mountain)(s, o), (_, _) => null);
        var game = Started(me);
        mountain = Put(game, Cards.Basic("Mountain"));
        game.PlayTurn(P0);

        // Offered the undo right after tapping, and after it, the land untapped with no red floating.
        Assert.Contains(me.Offered[1], x => x is UndoManaTap u && u.Source == mountain);
        Assert.DoesNotContain(me.Offered[2], x => x is UndoManaTap);
        Assert.Contains(game.Log, x => x is Untapped u && u.Object == mountain);
        Assert.Contains(me.Offered[2], x => x is TapForMana t && t.Source == mountain);
    }

    [Fact]
    public void Undoing_one_of_two_taps_keeps_the_others_mana()
    {
        ObjectId first = default, second = default;
        var poolAfter = 0;
        var me = new ScriptAgent((_, o) => TapOf(first)(_, o), (_, o) => TapOf(second)(_, o), (s, o) => UndoOf(first)(s, o),
            (s, _) => { poolAfter = s.Player(P0).Pool.Of(Color.Red); return null; });
        var game = Started(me);
        first = Put(game, Cards.Basic("Mountain"));
        second = Put(game, Cards.Basic("Mountain"));
        game.PlayTurn(P0);
        Assert.Equal(1, poolAfter);
    }

    [Fact]
    public void Casting_a_spell_ends_taking_taps_back()
    {
        ObjectId mountain = default, other = default, shock = default;
        var me = new ScriptAgent((_, o) => TapOf(mountain)(_, o), (_, o) => TapOf(other)(_, o),
            (_, o) => o.OfType<CastSpell>().First(x => x.Card == shock), (_, _) => null);
        var game = Started(me);
        mountain = Put(game, Cards.Basic("Mountain"));
        other = Put(game, Cards.Basic("Mountain"));
        shock = Put(game, Cards.Named("Shock"), Zone.Hand);
        game.PlayTurn(P0);
        // Shock took one red; the other is still floating, but the cast ended taking taps back.
        Assert.Contains(me.Offered[2], x => x is UndoManaTap);
        Assert.All(me.Offered.Skip(3), options => Assert.DoesNotContain(options, x => x is UndoManaTap));
    }

    [Fact]
    public void A_painlands_tap_cant_be_taken_back()
    {
        ObjectId springs = default;
        var me = new ScriptAgent((_, o) => o.OfType<TapForMana>().First(x => x.Source == springs && x.Color == Color.Red), (_, _) => null);
        var game = Started(me);
        springs = Put(game, Cards.Named("Sulfurous Springs"));
        game.PlayTurn(P0);
        Assert.DoesNotContain(me.Offered[1], x => x is UndoManaTap);
    }

    [Fact]
    public void Players_who_dont_tap_by_hand_are_never_offered_it()
    {
        var me = new ScriptAgent((_, _) => null);
        var game = Started(me, byHand: false);
        Put(game, Cards.Basic("Mountain"));
        game.PlayTurn(P0);
        Assert.All(me.Offered, options => Assert.DoesNotContain(options, x => x is UndoManaTap or TapForMana));
    }
}
