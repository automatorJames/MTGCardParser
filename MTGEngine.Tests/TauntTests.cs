using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>Taunt: "during target player's next turn, creatures that player controls attack you if able".</summary>
public sealed class TauntTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Casts the spell it's given once in its own first main phase, targeting the other player; never attacks by choice.</summary>
    sealed class Caster(PlayerId self) : IDecisionMaker
    {
        public ObjectId? Spell;
        bool _done;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act:
                {
                    var i = act.Options.FindIndex(x => x is CastSpell c && c.Card == Spell);
                    if (!_done && i >= 0 && state.ActivePlayer == self && state.Step == Step.Main1)
                    {
                        _done = true;
                        return DecisionResponse.Choose(i);
                    }
                    return DecisionResponse.Pass;
                }
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player != self).Take(1));
                case ChooseAttackers:
                    return new DecisionResponse(Objects: ImmutableList<ObjectId>.Empty);
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                default:
                    return new DecisionResponse();
            }
        }
    }

    [Fact]
    public void Taunted_players_creatures_attack_on_their_next_turn()
    {
        var us = new Caster(P0);
        var them = new Caster(P1);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), us, them, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
            game.Emit(new SummoningSicknessCleared(owner));
            return id;
        }
        Put(Cards.Basic("Island"), P0, Zone.Battlefield);
        us.Spell = Put(Cards.Named("Taunt"), P0, Zone.Hand);
        var bear = Put(Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Battlefield);

        game.PlayTurn(P0);
        Assert.Equal(Zone.Graveyard, game.State.Object(us.Spell.Value).Zone);
        game.PlayTurn(P1);

        var declared = game.State.ThisTurnEventList.OfType<AttackersDeclared>().SelectMany(x => x.Attackers).ToList();
        Assert.Contains(bear, declared);
        Assert.Equal(18, game.State.Player(P0).Life);
    }
}
