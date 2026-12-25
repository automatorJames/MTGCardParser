using System.Collections.Immutable;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>What the player is told in plain words: where the turn has got to, an X they may think better of, how many a spell can be paid for, why a block can't be.</summary>
public sealed class PromptWordsTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Answering(Func<Decision, DecisionResponse> answer) : IDecisionMaker
    {
        public readonly List<Decision> Asked = [];
        public DecisionResponse Decide(GameState state, Decision decision) { Asked.Add(decision); return answer(decision) ?? new PassiveAgent().Decide(state, decision); }
    }

    Game Board(IDecisionMaker me, int mountains, params (string Card, PlayerId Owner, Zone Zone)[] cards)
    {
        var deck = new Deck("A", Enumerable.Repeat(corpus.Catalog.Definition("Mountain"), 40).ToImmutableList());
        var game = Game.Start([deck, deck], [me, new PassiveAgent()], 3);
        foreach (var player in new[] { P0, P1 })
            foreach (var held in game.State.Player(player).Hand.ToList())
                game.MoveToZone(held, Zone.Library, player);
        foreach (var (card, owner, zone) in Enumerable.Repeat(("Mountain", P0, Zone.Battlefield), mountains).Concat(cards))
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, corpus.Catalog.Definition(card), owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
        }
        return game;
    }

    static ObjectId The(Game game, string name, PlayerId of) => game.State.Objects.Values.First(x => x.Card.Name == name && x.Owner == of && x.Zone != Zone.Library).Id;

    [Theory]
    [InlineData(Step.DeclareAttackers, "Attackers are declared.")]
    [InlineData(Step.DeclareBlockers, "Nothing blocks.")]
    [InlineData(Step.End, "Your turn is ending.")]
    [InlineData(Step.BeginCombat, "Combat begins, before you attack.")]
    public void Where_the_turn_has_got_to_is_said_as_people_say_it(Step step, string said)
    {
        var game = Board(new PassiveAgent(), 1);
        game.Emit(new StepBegan(step, P0));
        var text = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, [new PassPriority()])).Text;
        Assert.StartsWith(said, text);
        Assert.DoesNotContain(step.ToString(), text.Replace(" ", ""), StringComparison.Ordinal);
    }

    [Fact]
    public void An_X_starts_at_all_there_is_mana_for_and_may_be_backed_out_of()
    {
        PromptView shown = null;
        Game game = null;
        var times = 0;
        var me = new Answering(d => d switch
        {
            ChooseAction choose when choose.Options.FindIndex(x => x is CastSpell) is var cast and >= 0 => ++times > 1 ? DecisionResponse.Pass : DecisionResponse.Choose(cast),
            ChooseNumber number => Say(number),
            _ => null,
        });
        DecisionResponse Say(ChooseNumber number)
        {
            shown = Prompts.ToPrompt(1, game.State, number);
            return Prompts.ToResponse(number, new PromptAnswer(1, Cancel: true));
        }
        game = Board(me, 5, ("Fireball", P0, Zone.Hand));
        game.Run(1);

        Assert.Equal((0, 4, 4, true), (shown.Min, shown.Max, shown.Suggested, shown.Cancelable));
        // Nothing was cast and nothing tapped, and it was asked again.
        Assert.Equal(Zone.Hand, game.State.Object(The(game, "Fireball", P0)).Zone);
        Assert.True(times > 1);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Tapped);
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 2)]
    [InlineData(2, 2)]
    public void A_Fireball_is_offered_as_many_targets_as_can_be_paid_for(int x, int most)
    {
        var cast = false;
        var me = new Answering(d => d switch
        {
            ChooseAction choose when !cast && choose.Options.FindIndex(o => o is CastSpell) is var at and >= 0 => DecisionResponse.Choose(at),
            ChooseNumber => new DecisionResponse(Number: x),
            ChooseTargets targets when !cast => At(targets),
            _ => null,
        });
        DecisionResponse At(ChooseTargets targets)
        {
            cast = true;
            return new DecisionResponse(Targets: targets.Candidates.Take(1).ToImmutableList());
        }
        var game = Board(me, 5, ("Fireball", P0, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
        game.Run(1);
        Assert.Equal(most, me.Asked.OfType<ChooseTargets>().First(t => t.Prompt == "Choose a target").Max);
    }

    [Theory]
    [InlineData("Serra Angel", "Serra Angel flies. Only a creature with flying or reach can block it.")]
    [InlineData("Black Knight", "Black Knight has protection from what White Knight is.")]
    [InlineData("Bog Wraith", "Bog Wraith has swampwalk. It can't be blocked while you control a Swamp.")]
    [InlineData("Dread Warlock", "White Knight can't block Dread Warlock: read what Dread Warlock says")]
    public void A_block_that_cant_be_says_why(string attacker, string why)
    {
        var game = Board(new PassiveAgent(), 0, ("White Knight", P0, Zone.Battlefield), ("Hill Giant", P0, Zone.Battlefield), ("Swamp", P0, Zone.Battlefield), (attacker, P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
        var (it, bears, knight, giant) = (The(game, attacker, P1), The(game, "Grizzly Bears", P1), The(game, "White Knight", P0), The(game, "Hill Giant", P0));
        game.Emit(new AttackersDeclared(P1, [it, bears], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(it, TargetRef.Of(P0)).Add(bears, TargetRef.Of(P0))));
        game.Emit(new Tapped(giant));
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseBlockers(P0, [(knight, bears)]));

        Assert.StartsWith(why, prompt.Refusals.Single(x => x.Blocker == knight.Value && x.Attacker == it.Value).Why);
        Assert.Equal(new BlockRefusal(giant.Value, null, "Hill Giant is tapped, so it can't block."), prompt.Refusals.Single(x => x.Blocker == giant.Value));
        Assert.DoesNotContain(prompt.Refusals, x => x.Attacker == bears.Value);
    }
}
