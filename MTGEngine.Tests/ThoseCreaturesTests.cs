using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Those creatures" after the step that named them, with no binding of its own: "tap up to two target creatures. those creatures
/// don't untap during their controller's next untap step" (Frost Breath), "creatures you control get +1/+2 until end of turn. untap
/// those creatures" (Gleam of Resistance), "any number of target creatures each get +2/+2 until end of turn. untap those creatures"
/// (Colossal Heroics): each is what the step before it affected.
/// </summary>
public sealed class ThoseCreaturesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class TargetsAll : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value) is { Controller: var c } && c == (targetsOpponents ? P1 : P0)).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };

        public bool targetsOpponents;
    }

    static (Game game, Func<CardDefinition, PlayerId, ObjectId> put) Start(string land, IDecisionMaker agent)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 30));
        var game = GameExtensions.Started(deck, deck, agent, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            game.MoveToZone(id, Zone.Battlefield, owner);
            return id;
        }
        return (game, Put);
    }

    static void Cast(Game game, string name, int lands, string land, Func<CardDefinition, PlayerId, ObjectId> put)
    {
        for (var n = 0; n < lands; n++)
            put(Cards.Basic(land), P0);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), P0, P0, Zone.Hand)));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void Frost_breath_keeps_the_targets_tapped_through_their_next_untap()
    {
        var (game, put) = Start("Island", new TargetsAll { targetsOpponents = true });
        var first = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P1);
        var second = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P1);
        Cast(game, "Frost Breath", 3, "Island", put);
        Assert.True(game.State.Object(first).Tapped);
        Assert.True(game.State.Object(second).Tapped);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.PlayTurn(P1);
        Assert.True(game.State.Object(first).Tapped);
        Assert.True(game.State.Object(second).Tapped);
    }

    [Fact]
    public void Gleam_of_resistance_untaps_the_creatures_it_pumped()
    {
        var (game, put) = Start("Plains", new TargetsAll());
        var mine = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P0);
        var theirs = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P1);
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(theirs));
        Cast(game, "Gleam of Resistance", 5, "Plains", put);
        Assert.False(game.State.Object(mine).Tapped);
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(mine)).Power);
    }

    [Fact]
    public void Colossal_heroics_untaps_its_targets()
    {
        var (game, put) = Start("Forest", new TargetsAll());
        var mine = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P0);
        var theirs = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P1);
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(theirs));
        Cast(game, "Colossal Heroics", 3, "Forest", put);
        Assert.False(game.State.Object(mine).Tapped);
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(mine)).Power);
    }

    // "Draw a card for each creature you control with a +1/+1 counter on it. Those creatures gain indestructible until end of
    // turn" (Inspiring Call): the creatures counted, not the cards drawn.
    [Fact]
    public void Inspiring_call_makes_the_counted_creatures_indestructible()
    {
        var (game, put) = Start("Forest", new TargetsAll());
        var countered = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P0);
        var plain = put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P0);
        game.Emit(new CountersChanged(countered, "+1/+1", 1));
        var hand = game.State.Player(P0).Hand.Count;
        Cast(game, "Inspiring Call", 3, "Forest", put);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.True(Characteristics.Of(game.State, game.State.Object(countered)).HasKeyword("Indestructible"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(plain)).HasKeyword("Indestructible"));
    }
}
