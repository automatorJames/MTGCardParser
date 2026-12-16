using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and sixty-six: "you may" and "unless … pays" prompts showed the effect's kind ("You may: ChooseCards",
/// "Pay {3} to prevent: CounterSpell?"). The card's lines note their text against each Optional and UnlessPaid node as they're read
/// (Interpreter.LineText), and the prompts show the printed line where it's known (Interpreter.Said), the kind where it isn't.
/// </summary>
public sealed class EngineRoundEightHundredSixtySixTests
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

    sealed class Asked(bool yes = true) : IDecisionMaker
    {
        public List<string> Prompts = [];
        public List<bool> Wards = [];
        public ObjectId? Aim;
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets aimed && Aim is { } at && aimed.Candidates.Contains(TargetRef.Of(at)))
                return DecisionResponse.Of([TargetRef.Of(at)]);
            if (decision is YesNo q)
            {
                Prompts.Add(q.Prompt);
                Wards.Add(q.Ward);
                return new DecisionResponse(Yes: yes);
            }
            return new EagerAgent().Decide(state, decision);
        }
    }

    [Fact]
    public void AYouMayShowsTheLine()
    {
        var me = new Asked();
        var game = Started(me, new PassiveAgent());
        Put(game, Creature("Fallen", "{2}{B}", 2, 1), 0, Zone.Graveyard);
        var card = Hand(game, "Cauldron's Gift", "Swamp", "Swamp", "Mountain", "Mountain", "Mountain");
        Cast(game, card);
        Assert.Contains(me.Prompts, x => x == "You may: You may choose a creature card in your graveyard. if you do, return it to the battlefield with an additional +1/+1 counter on it");
        Assert.DoesNotContain(me.Prompts, x => x.Contains("ChooseCards", StringComparison.Ordinal));
    }

    [Fact]
    public void AnUnlessShowsTheLine()
    {
        var me = new Asked(yes: false);
        var game = Started(me, new PassiveAgent());
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        Lands(game, "Forest", "Forest", "Forest", "Forest", "Forest");
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Island"), 1);
        var leak = Put(game, Cards.Named("Mana Leak"), 1, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == leak), P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        // Round 889: what paying saves, rather than the line again.
        Assert.Contains(me.Prompts, x => x == "Pay {3}? If you don't, Bear is countered.");
        Assert.DoesNotContain(true, me.Wards);
    }

    [Fact]
    public void AWardCostNamesTheWardAndWhatItWouldCounter()
    {
        // Round 889, from playtest reports: "Pay {2} to prevent: CounterSpell?" named the engine's effect.
        var me = new Asked(yes: false);
        var game = Started(me, new PassiveAgent());
        var tortoise = Put(game, Cards.Named("Hexbane Tortoise"), 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Lands(game, "Mountain", "Mountain", "Mountain");
        Settle(game);
        me.Aim = tortoise;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Settle(game);
        Assert.Equal(["Pay {2} for Hexbane Tortoise's ward? If you don't, Shock is countered."], me.Prompts);
        Assert.Equal([true], me.Wards);
        Assert.Equal(Zone.Graveyard, game.State.Object(shock).Zone);
        Assert.Equal(0, game.State.Object(tortoise).Damage);
    }
}
