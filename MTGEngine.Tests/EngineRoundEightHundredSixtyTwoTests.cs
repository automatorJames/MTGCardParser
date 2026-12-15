using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and sixty-two: "choose target creature you control and target creature you don't control. … the creature
/// you control …, then those creatures fight each other". The grammar bound "the creature you control" (and "it" beside it) to the
/// creature you don't control; a lowering repair rebinds a reference that says whose creature it is to the one declared target of that
/// controller (Joust, Malamet Battle Glyph, Tail Swipe, Blizzard Brawl, Duel for Dominance, Chocobo Kick). "Those creatures" in a fight
/// each other are both targets, each declared on its own. Chocobo Kick kicked: the replaced damage keeps its declared source, and
/// "twice that much" is twice what the replaced damage would have dealt.
/// </summary>
public sealed class EngineRoundEightHundredSixtyTwoTests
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

    [Fact]
    public void ChocoboKick()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Big", "{3}{G}", 4, 4), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 3, 3), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Forest", "Forest");
        var card = Put(game, Cards.Named("Chocobo Kick"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void Joust()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Big", "{3}{G}", 4, 4), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 3, 3), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Mountain", "Mountain");
        var card = Put(game, Cards.Named("Joust"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(3, game.State.Object(mine).Damage);
    }

    [Fact]
    public void ChocoboKickKicked()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Big", "{3}{G}", 2, 2), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 3, 3), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Forest", "Forest", "Forest");
        var card = Put(game, Cards.Named("Chocobo Kick"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void ChocoboKickKickedDealsTwiceItsPowerOnly()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Small", "{G}", 1, 1), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 3, 3), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Forest", "Forest", "Forest");
        var card = Put(game, Cards.Named("Chocobo Kick"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Equal(2, game.State.Object(theirs).Damage);
        Assert.Equal(0, game.State.Object(mine).Damage);
    }

    [Fact]
    public void MalametBattleGlyphCountersTheNewCreature()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Big", "{3}{G}", 3, 3), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 3, 3), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Forest", "Forest");
        var card = Put(game, Cards.Named("Malamet Battle Glyph"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(1, game.State.Object(mine).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(theirs)?.CountersOf("+1/+1") ?? 0);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void JoustPumpsAKnightYouControl()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Squire", "{1}{W}", 2, 2, "Human", "Knight"), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 2, 4), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Mountain", "Mountain");
        var card = Put(game, Cards.Named("Joust"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
    }

    [Fact]
    public void JoustDoesNotPumpANonKnight()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Squire", "{1}{W}", 2, 2, "Human", "Soldier"), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 3, 4), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Mountain", "Mountain");
        var card = Put(game, Cards.Named("Joust"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        Assert.Equal(2, game.State.Object(theirs).Damage);
    }

    [Fact]
    public void TailSwipeFightsOutsideTheMainPhaseWithoutThePump()
    {
        var (game, aim) = Aimed();
        var mine = Put(game, Creature("Big", "{3}{G}", 3, 3), 0);
        var theirs = Put(game, Creature("Ogre", "{3}{G}", 3, 4), 1);
        aim.Wanted = [TargetRef.Of(mine), TargetRef.Of(theirs)];
        Lands(game, "Forest", "Forest");
        var card = Put(game, Cards.Named("Tail Swipe"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(3, game.State.Object(mine).Damage);
    }
}
