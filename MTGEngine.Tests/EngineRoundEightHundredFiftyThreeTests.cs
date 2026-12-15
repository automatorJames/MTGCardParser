using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and fifty-three: "If that creature is a Human, put two +1/+1 counters on it instead" — the "it" took the
/// condition's noun for its antecedent and a binding nothing declared, so it named nothing (Elder Cathar's Human got no counters, and
/// Starfall's "that creature's controller" no one). The lowering now binds such a pronoun to the condition's object: 39 cards. Galvanic
/// Blast, Feed the Clan, Oran-Rief Hydra and Leafkin Druid probed, already right.
/// </summary>
public sealed class EngineRoundEightHundredFiftyThreeTests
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

    [Theory]
    [InlineData(3, 16)]
    [InlineData(2, 18)]
    public void GalvanicBlastMetalcraft(int artifacts, int life)
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        for (var n = 0; n < artifacts; n++)
            Put(game, Cards.Named("Ornithopter"), 0);
        Lands(game, "Mountain");
        var blast = Put(game, Cards.Named("Galvanic Blast"), 0, Zone.Hand);
        Settle(game);
        Cast(game, blast);
        Settle(game);
        Assert.Equal(life, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(4, 30)]
    [InlineData(3, 25)]
    public void FeedTheClanFerocious(int power, int life)
    {
        var game = Started();
        Put(game, Creature("Brute", "{3}{G}", power, 4, "Beast"), 0);
        Lands(game, "Forest", "Forest");
        var feed = Put(game, Cards.Named("Feed the Clan"), 0, Zone.Hand);
        Settle(game);
        Cast(game, feed);
        Settle(game);
        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData("Forest", 2)]
    [InlineData("Mountain", 1)]
    public void OranRiefHydraLandfall(string land, int counters)
    {
        var game = Started();
        var hydra = Put(game, Cards.Named("Oran-Rief Hydra"), 0);
        var card = Put(game, Cards.Basic(land), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal(counters, game.State.Object(hydra).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(3, 1)]
    public void LeafkinDruidMana(int creatures, int mana)
    {
        var game = Started();
        var druid = Put(game, Cards.Named("Leafkin Druid"), 0);
        for (var n = 1; n < creatures; n++)
            Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == druid), P0);
        Settle(game);
        Assert.Equal(mana, game.State.Player(P0).Pool.Total);
    }

    [Theory]
    [InlineData("Human", 2)]
    [InlineData("Elf", 1)]
    public void ElderCatharCountersAHumanTwice(string kind, int counters)
    {
        var (game, aim) = Aimed();
        var cathar = Put(game, Cards.Named("Elder Cathar"), 0);
        var friend = Put(game, Creature("Friend", "{1}{W}", 2, 2, kind), 0);
        aim.Wanted = [TargetRef.Of(friend)];
        Settle(game);
        game.Emit(new ZoneMoved(cathar, Zone.Battlefield, Zone.Graveyard, P0));
        Settle(game);
        Assert.Equal(counters, game.State.Object(friend).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void StarfallHitsAnEnchantmentCreaturesController(bool enchantment, int life)
    {
        var (game, aim) = Aimed();
        var target = Put(game, Creature("Spirit", "{2}{W}", 2, 5, "Spirit") with { Types = enchantment ? ["Enchantment", "Creature"] : ["Creature"] }, 1);
        aim.Wanted = [TargetRef.Of(target)];
        Lands(game, "Mountain", "Mountain", "Mountain", "Mountain", "Mountain");
        var star = Put(game, Cards.Named("Starfall"), 0, Zone.Hand);
        Settle(game);
        Cast(game, star);
        Settle(game);
        Assert.Equal(3, game.State.Object(target).Damage);
        Assert.Equal(life, game.State.Player(P1).Life);
    }
}
