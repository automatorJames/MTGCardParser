using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and sixty-five: a player choosing a mode was shown each mode's effect type ("Sequence", "Sequence" for
/// Mob Rule), which a person in the duel GUI can't choose between. The card's lines note each bullet's printed text as they're read
/// (Modal.LineText), the modal effect carries the texts when every mode's is known, and the mode choice offers those words.
/// </summary>
public sealed class EngineRoundEightHundredSixtyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static ObjectId Bear(Game game, int player) => Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), player);

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId OnBattlefield(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    static Game Fresh() => Started(new EagerAgent(), new PassiveAgent());

    static ObjectId CloneIn(Game game, string name = "Clone")
    {
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Plains", "Plains");
        var clone = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, clone);
        return clone;
    }

    sealed class Aim : IDecisionMaker
    {
        readonly EagerAgent _rest = new();
        public List<TargetRef> Wanted = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseTargets targets
            ? DecisionResponse.Of(targets.Candidates.OrderBy(x => Wanted.IndexOf(x) is var at && at >= 0 ? at : int.MaxValue).Take(targets.Min > 0 ? targets.Min : targets.Max))
            : decision is ChooseOne one && one.Options.FirstOrDefault(x => Choice.Any(c => x.Contains(c, StringComparison.OrdinalIgnoreCase))) is { } wanted
                ? DecisionResponse.Choose(one.Options.IndexOf(wanted))
                : _rest.Decide(state, decision);

        public List<string> Choice = [];
    }

    static (Game Game, Aim Aim) Aimed()
    {
        var aim = new Aim();
        return (Started(aim, new PassiveAgent()), aim);
    }

    static ObjectId Gargantuan(Game game)
    {
        Lands(game, "Island", "Island", "Island", "Island", "Island", "Island", "Island");
        var card = Put(game, Cards.Named("Quicksilver Gargantuan"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        return card;
    }

    static ObjectId Nightmare(Game game, int swamps)
    {
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), 1);
        return Put(game, Cards.Named("Nightmare"), 1);
    }

    static void CastAt(Game game, Aim aim, string name, ObjectId at, params string[] lands)
    {
        aim.Wanted = [TargetRef.Of(at)];
        Lands(game, lands);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
    }

    static void Begin(Game game, ObjectId card) =>
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    static Characteristics Of(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));


    static bool Castable(Game game, string cost)
    {
        var card = Put(game, Creature("Probe", cost, 1, 1, "Human"), 0, Zone.Hand);
        Settle(game);
        var can = game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
        game.MoveToZone(card, Zone.Exile);
        return can;
    }

    static ObjectId Hand(Game game, string name, params string[] lands)
    {
        Lands(game, lands);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        return card;
    }

    sealed class Recording : IDecisionMaker
    {
        public List<IReadOnlyList<string>> Modes = [];
        public string Wanted;
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne { Prompt: var prompt } one && prompt.StartsWith("Choose a mode"))
            {
                Modes.Add(one.Options);
                return DecisionResponse.Choose(Wanted is { } wanted && one.Options.FindIndex(x => x.Contains(wanted, StringComparison.Ordinal)) is >= 0 and var at ? at : 0);
            }
            return new EagerAgent().Decide(state, decision);
        }
    }

    [Fact]
    public void MobRuleOffersItsModesAsPrinted()
    {
        var me = new Recording();
        var game = Started(me, new PassiveAgent());
        Bear(game, 1);
        var card = Hand(game, "Mob Rule", "Mountain", "Mountain", "Mountain", "Mountain", "Mountain", "Mountain");
        Cast(game, card);
        var modes = Assert.Single(me.Modes);
        Assert.Equal(2, modes.Count);
        Assert.StartsWith("Gain control of all creatures with power 4 or greater", modes[0]);
        Assert.StartsWith("Gain control of all creatures with power 3 or less", modes[1]);
    }

    [Fact]
    public void MobRuleTheModeChosenByItsWords()
    {
        var me = new Recording { Wanted = "power 3 or less" };
        var game = Started(me, new PassiveAgent());
        var small = Bear(game, 1);
        game.Emit(new Tapped(small));
        var big = Put(game, Creature("Giant", "{4}", 5, 5), 1);
        var card = Hand(game, "Mob Rule", "Mountain", "Mountain", "Mountain", "Mountain", "Mountain", "Mountain");
        Cast(game, card);
        Assert.Equal(P0, game.State.Object(small).Controller);
        Assert.False(game.State.Object(small).Tapped);
        Assert.Equal(P1, game.State.Object(big).Controller);
    }

    [Fact]
    public void SpreeModesShowTheirWords()
    {
        var me = new Recording();
        var game = Started(me, new PassiveAgent());
        var card = Hand(game, "Dance of the Tumbleweeds", "Forest", "Forest", "Forest", "Forest", "Forest", "Forest");
        Cast(game, card);
        Assert.NotEmpty(me.Modes);
        Assert.Contains(me.Modes[0], x => x.Contains("search your library", StringComparison.Ordinal));
        Assert.DoesNotContain(me.Modes[0], x => x is "Sequence" or "SearchLibrary" or "CreateTokens");
    }
}
