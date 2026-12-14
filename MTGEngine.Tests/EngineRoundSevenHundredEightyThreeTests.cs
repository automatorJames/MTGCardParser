using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighty-three: "attach this equipment to it" was lowered as attaching this to itself, in 31 lines,
/// so no such equipment ever attached (and before round 777 one attached to itself). The lowering now reads "it" as what the step
/// before made or put onto the battlefield (Ancestral Blade's token, Deathrender's creature), a card an earlier step moved as what is
/// attached to this (Auriok Survivors' equipment), and otherwise what the trigger is about (Hero's Blade, Stormrider Rig); "put it
/// onto the battlefield attached to this creature" (Boonweaver Giant) stays as it was.
/// </summary>
public sealed class EngineRoundSevenHundredEightyThreeTests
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

    [Fact]
    public void AncestralBladeAttachesToItsToken()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Lands(game, "Plains", "Plains");
        var blade = Put(game, Cards.Named("Ancestral Blade"), 0, Zone.Hand);
        Settle(game);
        Cast(game, blade);
        var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(token.Id, game.State.Object(blade).AttachedTo);
    }

    [Fact]
    public void StormriderRigAttachesToACreatureEntering()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var rig = Put(game, Cards.Named("Stormrider Rig"), 0);
        Settle(game);
        var bear = Bear(game, 0);
        Settle(game);
        Assert.Equal(bear, game.State.Object(rig).AttachedTo);
    }

    [Fact]
    public void HerosBladeAttachesToALegendEntering()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var blade = Put(game, Cards.Named("Hero's Blade"), 0);
        Settle(game);
        var legend = Put(game, Creature("Legend", "{2}{G}", 2, 2, "Human") with { Supertypes = ["Legendary"] }, 0);
        Settle(game);
        Assert.Equal(legend, game.State.Object(blade).AttachedTo);
    }

    [Fact]
    public void HerosBladeIgnoresACreatureThatIsntLegendary()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var blade = Put(game, Cards.Named("Hero's Blade"), 0);
        Settle(game);
        Bear(game, 0);
        Settle(game);
        Assert.Null(game.State.Object(blade).AttachedTo);
    }

    [Fact]
    public void AuriokSurvivorsWearsTheEquipmentItReturns()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var blade = Put(game, Cards.Named("Hero's Blade"), 0, Zone.Graveyard);
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Plains", "Plains");
        var survivors = Put(game, Cards.Named("Auriok Survivors"), 0, Zone.Hand);
        Settle(game);
        Cast(game, survivors);
        Assert.Equal(Zone.Battlefield, game.State.Object(blade).Zone);
        Assert.Equal(survivors, game.State.Object(blade).AttachedTo);
    }

    [Fact]
    public void BoonweaverGiantWearsTheAuraItFinds()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var aura = Put(game, Cards.Named("Pacifism"), 0, Zone.Graveyard);
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Plains", "Plains", "Plains");
        var giant = Put(game, Cards.Named("Boonweaver Giant"), 0, Zone.Hand);
        Settle(game);
        Cast(game, giant);
        Assert.Equal(giant, game.State.Object(aura).AttachedTo);
    }
}
