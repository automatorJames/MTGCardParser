using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-eight, from the first harness playtests. Decree of Justice cast for X made the
/// Soldiers its cycling trigger makes too: on an instant or sorcery, "if you do, …" after a trigger was lowered as a spell
/// ability of its own, done as the spell resolved; it's the rest of the trigger now (and the Pacts' "if you don't, you lose
/// the game" waits for the upkeep with the payment). Show and Tell let a player put two cards in: each "yes" ran the whole
/// "each player puts" step again. A keyword's ability (mountaincycling, equip) is offered and logged by the keyword, not
/// its effect's type name. A "may" asked of a delayed trigger quotes only its sentence ("its controller may draw up to two
/// cards"), and "may draw up to" asks only how many.
/// </summary>
public sealed class EngineRoundEightHundredNinetyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(Func<ChooseNumber, int> number = null, bool yes = true) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: number?.Invoke(asked) ?? asked.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), second ?? new Agent(), 0);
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

    static int Tokens(Game game, string subtype) =>
        game.State.Battlefield.Count(o => o.Card.IsToken && o.Card.Subtypes.Contains(subtype));

    // 1. Decree of Justice.

    [Fact]
    public void Decree_of_Justice_cast_for_x_makes_angels_and_no_soldiers()
    {
        var game = Started();
        var decree = Put(game, Cards.Named("Decree of Justice"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 8));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == decree), P0);
        Settle(game);
        Assert.Equal(2, Tokens(game, "Angel"));
        Assert.Equal(0, Tokens(game, "Soldier"));
    }

    [Fact]
    public void Decree_of_Justice_cycled_and_paid_for_makes_soldiers_and_no_angels()
    {
        var game = Started();
        var decree = Put(game, Cards.Named("Decree of Justice"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 5));
        var cycle = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == decree);
        Assert.StartsWith("Cycling", cycle.Text);
        game.Take(cycle, P0);
        Settle(game);
        Assert.Equal(2, Tokens(game, "Soldier"));
        Assert.Equal(0, Tokens(game, "Angel"));
    }

    [Fact]
    public void Decree_of_Justice_has_no_spell_ability_making_soldiers()
    {
        var decree = Cards.Named("Decree of Justice");
        var spells = decree.Abilities.OfType<SpellAbility>().ToList();
        Assert.Single(spells);
        Assert.DoesNotContain(MTGRulesIR.Lowering.NodeWalker.Nodes(spells[0]).OfType<TokenSpec>(), t => t.Subtypes.Contains("Soldier"));
        Assert.Contains(decree.Abilities.OfType<TriggeredAbility>(), t => MTGRulesIR.Lowering.NodeWalker.Nodes(t).OfType<TokenSpec>().Any(x => x.Subtypes.Contains("Soldier")));
    }

    [Fact]
    public void Pact_of_negation_does_not_lose_the_game_as_it_resolves()
    {
        var pact = Cards.Named("Pact of Negation");
        Assert.DoesNotContain(pact.Abilities.OfType<SpellAbility>(), s => MTGRulesIR.Lowering.NodeWalker.Nodes(s).Any(n => n is Conditional { If: OutcomeCondition } && s.Effect is not Delayed));
    }

    // 2. Show and Tell.

    [Fact]
    public void Show_and_tell_puts_one_card_per_player()
    {
        var game = Started();
        var show = Put(game, Cards.Named("Show and Tell"), P0, Zone.Hand);
        var mine = Put(game, Cards.Vanilla("Big", "{6}", 6, 6), P0, Zone.Hand);
        var theirs1 = Put(game, Cards.Vanilla("Huge", "{7}", 7, 7), P1, Zone.Hand);
        var theirs2 = Put(game, Cards.Vanilla("Giant", "{8}", 8, 8), P1, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 3));
        game.Take(new CastSpell(show), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(1, new[] { theirs1, theirs2 }.Count(id => game.State.Object(id).Zone == Zone.Battlefield));
    }

    [Fact]
    public void Show_and_tell_lets_a_player_decline()
    {
        var game = Started(new Agent(), new Agent(yes: false));
        var show = Put(game, Cards.Named("Show and Tell"), P0, Zone.Hand);
        var mine = Put(game, Cards.Vanilla("Big", "{6}", 6, 6), P0, Zone.Hand);
        var theirs = Put(game, Cards.Vanilla("Huge", "{7}", 7, 7), P1, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 3));
        game.Take(new CastSpell(show), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(theirs).Zone);
    }

    // 3. Keyword abilities by their keyword.

    [Fact]
    public void Mountaincycling_is_offered_by_its_keyword()
    {
        var game = Started();
        var beastie = Put(game, Cards.Named("Bedhead Beastie"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == beastie).ToList();
        Assert.Contains(offered, a => a.Text == "Mountaincycling {2}");
        Assert.DoesNotContain(offered, a => a.Text.Contains("SearchLibrary"));
    }

    [Fact]
    public void A_printed_activated_ability_keeps_its_line()
    {
        var game = Started();
        var lavamancer = Put(game, Cards.Named("Grim Lavamancer"), P0);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Put(game, Cards.Basic("Mountain"), P0, Zone.Graveyard);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Graveyard);
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == lavamancer).ToList();
        Assert.Contains(offered, a => a.Text.StartsWith("{R}, {T}"));
    }

    // 4. "May" prompts.

    [Fact]
    public void May_sentence_picks_the_sentence_that_offers_the_choice()
    {
        Assert.Equal("Its controller may draw up to two cards at the beginning of the next turn's upkeep",
            Interpreter.MaySentence("Counter target spell. Its controller may draw up to two cards at the beginning of the next turn's upkeep."));
        Assert.Equal("You may draw a card.", Interpreter.MaySentence("You may draw a card."));
        Assert.Equal("You may discard a card. If you do, scry 1", Interpreter.MaySentence("Draw a card. You may discard a card. If you do, scry 1."));
        Assert.Equal("You may sacrifice it. You may draw.", Interpreter.MaySentence("You may sacrifice it. You may draw."));
        Assert.Null(Interpreter.MaySentence(null));
    }

    [Fact]
    public void Arcane_denial_asks_only_how_many_to_draw()
    {
        var second = new Agent(number: _ => 2);
        var game = Started(new Agent(), second);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Hand);
        var denial = Put(game, Cards.Named("Arcane Denial"), P0, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        game.Take(new CastSpell(bear), P1);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Take(new CastSpell(denial), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        var hand = game.State.Player(P1).Hand.Count;
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Settle(game);
        Assert.Equal(hand + 2, game.State.Player(P1).Hand.Count);
        Assert.DoesNotContain(second.Asked.OfType<YesNo>(), y => y.Prompt.Contains("Counter target spell", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(second.Asked.OfType<YesNo>(), y => y.Prompt.Contains("draw", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(second.Asked.OfType<ChooseNumber>(), n => n.Max == 2);
    }
}
