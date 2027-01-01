using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and seventy-four: abilitycheck judges amounts too (AmountCheck on each ability that resolves alone).
/// It found a leveler's and a class's replacement abilities working at every level: Innkeeper's Talent doubled counters at level
/// 1, Artist's Talent added 2 to noncombat damage at level 1, Hedron-Field Purists prevented 3 at level 0. A replacement under a
/// level now holds from that level on (Levels.Gated, read by Characteristics, StandingReplacements and the draw replacements).
/// Also: lastmode for abilities (Shadrix Silverquill's last modes, Oracle of Tragedy) and Grave-Shell Scarab's dredge, checked.
/// </summary>
public sealed class EngineRoundEightHundredSeventyFourTests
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

    /// <summary>Takes modes by their words, in the order printed, each for the player beside it.</summary>
    sealed class Modes(params (string Words, PlayerId For)[] wanted) : IDecisionMaker
    {
        int _mode, _target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseOne { Prompt: "Choose a mode" } one => DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(wanted[_mode].Words, StringComparison.OrdinalIgnoreCase) && ++_mode > 0)),
            ChooseTargets => DecisionResponse.Of([TargetRef.Of(wanted[_target++].For)]),
            _ => new EagerAgent().Decide(state, decision),
        };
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
    public void OracleOfTragedyShufflesBigCards()
    {
        var game = Started(new LastMode(), new PassiveAgent());
        var big = Put(game, Cards.Named("Phyrexian Furnace"), 0, Zone.Graveyard);
        var big2 = Put(game, Cards.Named("Fiend Hunter"), 0, Zone.Graveyard);
        var card = Hand(game, "Oracle of Tragedy", "Island", "Island", "Island", "Island");
        var before = game.Log.Count;
        Cast(game, card);
        foreach (var e in game.Log.Skip(before).Where(e => e is not (Tapped or TappedForMana or ManaAdded or ManaAbilityResolved))) Console.WriteLine("EV " + e.ToString()[..Math.Min(200, e.ToString().Length)]);
        Assert.Equal(Zone.Library, game.State.Object(big2).Zone);
    }

    [Fact]
    public void ShadrixLastModes()
    {
        var game = Started(new Modes(("draw", P1), ("+1/+1 counter", P0)), new PassiveAgent());
        var mine = Bear(game, 0);
        var theirs = Bear(game, 1);
        var hand = game.State.Player(P1).Hand.Count;
        var life = game.State.Player(P1).Life;
        var shadrix = Put(game, Cards.Named("Shadrix Silverquill"), 0);
        var before = game.Log.Count;
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(1, game.State.Object(mine).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(shadrix).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(theirs).CountersOf("+1/+1"));
        Assert.Equal(hand + 1, game.State.Player(P1).Hand.Count);
        Assert.Equal(life - 1, game.State.Player(P1).Life);
    }

    [Fact]
    public void GraveShellScarabDredgesItselfBack()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var scarab = Put(game, Cards.Named("Grave-Shell Scarab"), 0);
        Lands(game, "Swamp");
        var before = game.Log.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == scarab), P0);
        Settle(game);
        foreach (var e in game.Log.Skip(before).Where(e => e is not (Tapped or TappedForMana or ManaAdded or ManaAbilityResolved or PriorityGiven or Passed))) Console.WriteLine("EV " + e.ToString()[..Math.Min(160, e.ToString().Length)]);
        Assert.Equal(Zone.Hand, game.State.Object(scarab).Zone);
    }

    [Fact]
    public void InnkeepersTalentLevelOnePutsOne()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var mine = Bear(game, 0);
        var talent = Put(game, Cards.Named("Innkeeper's Talent"), 0);
        var before = game.Log.Count;
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(1, game.State.Object(mine).CountersOf("+1/+1"));
    }

    [Fact]
    public void InnkeepersTalentLevelThreeDoubles()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var mine = Bear(game, 0);
        var talent = Put(game, Cards.Named("Innkeeper's Talent"), 0);
        game.Emit(new CountersChanged(talent, "class-level", 2));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Equal(2, game.State.Object(mine).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    [InlineData(5, 1)]
    public void HedronFieldPuristsPreventByLevel(int level, int lost)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var purists = Put(game, Cards.Named("Hedron-Field Purists"), 1);
        if (level > 0)
            game.Emit(new CountersChanged(purists, "level", level));
        var life = game.State.Player(P1).Life;
        var source = Bear(game, 0);
        game.DealDamage(source, TargetRef.Of(P1), 3, combat: false);
        Assert.Equal(life - lost, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 4)]
    public void ArtistsTalentAddsTwoOnlyAtLevelThree(int levelsGained, int dealt)
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        var talent = Put(game, Cards.Named("Artist's Talent"), 0);
        if (levelsGained > 0)
            game.Emit(new CountersChanged(talent, "class-level", levelsGained));
        var life = game.State.Player(P1).Life;
        var shock = Hand(game, "Shock", "Mountain");
        Cast(game, shock);
        Assert.Equal(life - dealt, game.State.Player(P1).Life);
    }
}
