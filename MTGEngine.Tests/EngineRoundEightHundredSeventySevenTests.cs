using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and seventy-seven: zonecheck activates each card's abilities from the hand and the graveyard, which no
/// check reached. "Channel — {x}{g}{g}, discard this card: it deals x damage to each creature with flying" dealt none: "it" (the card,
/// discarded as the cost) resolved to nothing, and damage from no source is no damage (Arashi, Jiwari, Mjölnir). "Put this card from
/// your graveyard onto the battlefield transformed" didn't move a sorcery whose back face is a permanent (Startled Awake).
/// </summary>
public sealed class EngineRoundEightHundredSeventySevenTests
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

    sealed class Pick(int mode) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne { Prompt: var prompt } && prompt.StartsWith("Choose a mode") ? DecisionResponse.Choose(mode) : new EagerAgent().Decide(state, decision);
    }

    sealed class LastMode : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var r = decision is ChooseOne { Prompt: var prompt } one && prompt.StartsWith("Choose a mode") ? DecisionResponse.Choose(one.Options.Count - 1) : new EagerAgent().Decide(state, decision);
            return r;
        }
    }

    [Fact]
    public void ArashiChannelHitsFlyers()
    {
        var game = Started(new EagerAgent(pickNumber: n => 2), new PassiveAgent());
        var flyer = Put(game, new CardDefinition("Bird", ManaCost.Parse("{1}{W}"), [], ["Creature"], ["Bird"], 2, 2, null, [new KeywordLine([new KeywordInstance("Flying")])], ["Flying"], [Color.White]), 1);
        var ground = Bear(game, 1);
        var card = Put(game, Cards.Named("Arashi, the Sky Asunder"), 0, Zone.Hand);
        Lands(game, "Forest", "Forest", "Forest", "Forest");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == card), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(flyer).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(ground).Zone);
    }

    [Fact]
    public void MjolnirDiscardDealsTwoToEachCreature()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var a = Bear(game, 1);
        var b = Bear(game, 0);
        var card = Put(game, Cards.Named("Mjölnir, Hammer of Thor"), 0, Zone.Hand);
        Lands(game, "Mountain", "Mountain", "Mountain");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == card), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(a).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(b).Zone);
    }

    [Fact]
    public void StartledAwakeReturnsTransformed()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var card = Put(game, Cards.Named("Startled Awake // Persistent Nightmare"), 0, Zone.Graveyard);
        Lands(game, "Island", "Island", "Island", "Island", "Island");
        var before = game.Log.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == card), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(card).Zone);
        Assert.True(game.State.Object(card).Transformed);
    }
}
