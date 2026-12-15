using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and sixty-seven: castcheck's new "lastmode" sweep (modal cards only, each casting its last mode) found
/// what the first-mode run never reaches. "Each creature deals 1 damage to its controller": each dealer's own controller (Rakdos Charm).
/// "An opponent chooses one —": the opponent chooses, and "that player" in the modes is that opponent (Fatal Lore, Misfortune; the
/// caster chose before). A modal spell's modes each have their own "target", so one object may be chosen for each (Profane Command's
/// -X/-X and fear on the same creature couldn't be cast). Also regression probes for cards whose dangling references and simulation
/// no-ops turned out to be board states (Phyrexian Furnace, Jar of Eyeballs, Muse Vessel, Isochron Scepter, Carbonize, Clutch of
/// Undeath, Bonds of Faith, Rally the Righteous, Gruul Ragebeast).
/// </summary>
public sealed class EngineRoundEightHundredSixtySevenTests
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

    [Fact]
    public void PhyrexianFurnaceExilesTheBottomCard()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        var bottom = Put(game, Creature("Old", "{1}", 1, 1), 1, Zone.Graveyard);
        var top = Put(game, Creature("New", "{1}", 1, 1), 1, Zone.Graveyard);
        var furnace = Put(game, Cards.Named("Phyrexian Furnace"), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == furnace), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bottom).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(top).Zone);
    }

    static void Activate(Game game, ObjectId source, int which = 0)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(which), P0);
        Settle(game);
    }

    [Fact]
    public void JarOfEyeballs()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var jar = Put(game, Cards.Named("Jar of Eyeballs"), 0);
        game.Emit(new CountersChanged(jar, "eyeball", 4));
        Lands(game, "Island", "Island", "Island");
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;
        foreach (var a in game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == jar)) Console.WriteLine("ACT " + a);
        Activate(game, jar);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(0, game.State.Object(jar).CountersOf("eyeball"));
    }

    [Fact]
    public void MuseVessel()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        var vessel = Put(game, Cards.Named("Muse Vessel"), 0);
        var card = Put(game, Creature("Their", "{1}", 1, 1), 1, Zone.Hand);
        Lands(game, "Island", "Island", "Island");
        Settle(game);
        var hand = game.State.Player(P1).Hand.Count;
        Activate(game, vessel);
        Assert.Equal(hand - 1, game.State.Player(P1).Hand.Count);
    }

    [Fact]
    public void IsochronScepter()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Lands(game, "Island", "Island", "Island", "Island", "Island");
        var scepter = Put(game, Cards.Named("Isochron Scepter"), 0, Zone.Hand);
        Settle(game);
        Cast(game, scepter);
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);
        var life = game.State.Player(P1).Life;
        Activate(game, scepter);
        Assert.Equal(life - 2, game.State.Player(P1).Life);
    }

    [Fact]
    public void CarbonizeExilesTheCreatureItKills()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        aim.Wanted = [TargetRef.Of(bear)];
        var card = Hand(game, "Carbonize", "Mountain", "Mountain", "Mountain");
        Cast(game, card);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
    }

    [Fact]
    public void CarbonizeAtAPlayer()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        var life = game.State.Player(P1).Life;
        var card = Hand(game, "Carbonize", "Mountain", "Mountain", "Mountain");
        Cast(game, card);
        Assert.Equal(life - 3, game.State.Player(P1).Life);
    }

    [Fact]
    public void ClutchOfUndeathOnAZombieAndNot()
    {
        var (game, aim) = Aimed();
        var zombie = Put(game, Creature("Ghoul", "{1}{B}", 2, 2, "Zombie"), 0);
        aim.Wanted = [TargetRef.Of(zombie)];
        var card = Hand(game, "Clutch of Undeath", "Swamp", "Swamp", "Swamp", "Swamp", "Swamp");
        Cast(game, card);
        Assert.Equal((5, 5), Stats(game, zombie));
        var (game2, aim2) = Aimed();
        var ogre = Put(game2, Creature("Ogre", "{2}{R}", 4, 4, "Ogre"), 0);
        aim2.Wanted = [TargetRef.Of(ogre)];
        var card2 = Hand(game2, "Clutch of Undeath", "Swamp", "Swamp", "Swamp", "Swamp", "Swamp");
        Cast(game2, card2);
        Assert.Equal((1, 1), Stats(game2, ogre));
    }

    [Fact]
    public void BondsOfFaithOnANonHumanCantAttack()
    {
        var (game, aim) = Aimed();
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 4, 4, "Ogre"), 0);
        aim.Wanted = [TargetRef.Of(ogre)];
        var card = Hand(game, "Bonds of Faith", "Plains", "Plains");
        Cast(game, card);
        Assert.Equal((4, 4), Stats(game, ogre));
        Assert.True(Of(game, ogre).Cant("Attack"));
        Assert.True(Of(game, ogre).Cant("Block"));
        var (game2, aim2) = Aimed();
        var human = Put(game2, Creature("Squire", "{W}", 1, 1, "Human"), 0);
        aim2.Wanted = [TargetRef.Of(human)];
        var card2 = Hand(game2, "Bonds of Faith", "Plains", "Plains");
        Cast(game2, card2);
        Assert.Equal((3, 3), Stats(game2, human));
    }

    [Fact]
    public void RallyTheRighteousPumpsThoseItUntapped()
    {
        var (game, aim) = Aimed();
        var a = Put(game, Creature("A", "{W}", 1, 1), 0);
        var b = Put(game, Creature("B", "{W}", 1, 1), 0);
        var g = Put(game, Creature("G", "{G}", 1, 1), 0);
        game.Emit(new Tapped(b));
        aim.Wanted = [TargetRef.Of(a)];
        var card = Hand(game, "Rally the Righteous", "Plains", "Mountain", "Mountain");
        Cast(game, card);
        Assert.False(game.State.Object(b).Tapped);
        Assert.Equal(3, Stats(game, a).Power);
        Assert.Equal(3, Stats(game, b).Power);
        Assert.Equal(1, Stats(game, g).Power);
    }

    [Fact]
    public void GruulRagebeastAnotherCreatureFights()
    {
        var (game, aim) = Aimed();
        var beast = Put(game, Cards.Named("Gruul Ragebeast"), 0);
        Settle(game);
        var theirs = Put(game, Creature("Rat", "{B}", 1, 1), 1);
        aim.Wanted = [TargetRef.Of(theirs)];
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        Lands(game, "Forest", "Forest");
        Settle(game);
        Cast(game, bear);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Console.WriteLine($"BEAST {game.State.Object(beast).Damage} BEAR {game.State.Object(bear).Damage}");
        Assert.Equal(1, game.State.Object(bear).Damage);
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
    public void RakdosCharmEachCreatureDealsOneToItsController()
    {
        var game = Started(new LastMode(), new PassiveAgent());
        Bear(game, 0);
        Bear(game, 1);
        Bear(game, 1);
        var mine = game.State.Player(P0).Life;
        var theirs = game.State.Player(P1).Life;
        var card = Hand(game, "Rakdos Charm", "Swamp", "Mountain");
        Cast(game, card);
        Assert.Equal(mine - 1, game.State.Player(P0).Life);
        Assert.Equal(theirs - 2, game.State.Player(P1).Life);
    }

    [Fact]
    public void FatalLoreOpponentChoosesDraw()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var hand = game.State.Player(P0).Hand.Count;
        var card = Hand(game, "Fatal Lore", "Swamp", "Swamp", "Swamp", "Swamp");
        Cast(game, card);
        Assert.Equal(hand + 3, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void FatalLoreOpponentChoosesDestroy()
    {
        var game = Started(new EagerAgent(), new LastMode());
        var a = Bear(game, 1);
        var theirHand = game.State.Player(P1).Hand.Count;
        var card = Hand(game, "Fatal Lore", "Swamp", "Swamp", "Swamp", "Swamp");
        Cast(game, card);
        Assert.Equal(Zone.Graveyard, game.State.Object(a).Zone);
    }

    [Fact]
    public void MisfortuneOpponentChoosesTheHarm()
    {
        var game = Started(new EagerAgent(), new LastMode());
        var theirs = Bear(game, 1);
        var mine = Bear(game, 0);
        var life = game.State.Player(P1).Life;
        var mineLife = game.State.Player(P0).Life;
        var card = Hand(game, "Misfortune", "Swamp", "Swamp", "Mountain", "Forest");
        Cast(game, card);
        Assert.Equal(life - 4, game.State.Player(P1).Life);
        Assert.Equal(mineLife, game.State.Player(P0).Life);
        Assert.Equal(1, game.State.Object(theirs).CountersOf("-1/-1"));
        Assert.Equal(0, game.State.Object(mine).CountersOf("-1/-1"));
    }

    [Fact]
    public void FatalLoreCastBySecondPlayerIsChosenByTheFirst()
    {
        var game = Started(new LastMode(), new EagerAgent());
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var mine = Bear(game, 0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Swamp"), 1);
        var card = Put(game, Cards.Named("Fatal Lore"), 1, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == card), P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
    }

    [Fact]
    public void ProfaneCommandLastTwoModes()
    {
        var game = Started(new LastMode(), new PassiveAgent());
        var theirs = Bear(game, 1);
        var mine = Bear(game, 0);
        var card = Hand(game, "Profane Command", "Swamp", "Swamp", "Swamp", "Swamp");
        var offer = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card);
        var before = game.Log.Count;
        game.Take(offer, P0);
        Settle(game);
        Assert.NotEqual(Zone.Hand, game.State.Object(card).Zone);
    }
}
