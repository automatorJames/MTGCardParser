using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and five: "until end of combat" as a duration, "whenever this creature crews a vehicle,
/// that vehicle …", and "enchanted creature can't attack, block, or crew vehicles".
/// </summary>
public sealed class EngineRoundOneHundredFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    static bool Offers(Game game, ObjectId source) => game.LegalActions(P0).Any(x => x is ActivateAbility activate && activate.Source == source);

    [Fact]
    public void MurkDwellersBonusEndsWithTheCombat()
    {
        // "Whenever this creature attacks and isn't blocked, it gets +2/+0 until end of combat."
        var game = Started();
        var dwellers = Put(game, Cards.Named("Murk Dwellers"), 0);
        var bonus = Cards.Named("Murk Dwellers").Abilities.OfType<TriggeredAbility>().Single().Effect;
        var before = Power(game, dwellers);

        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Interpreter.Execute(bonus, new EffectContext(game, P0, dwellers, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(before + 2, Power(game, dwellers));
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        Assert.Equal(before + 2, Power(game, dwellers));
        // The same turn, after combat.
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal(before, Power(game, dwellers));
    }

    [Fact]
    public void VeteranMotoristPumpsTheVehicleItCrews()
    {
        // "Whenever this creature crews a vehicle, that vehicle gets +1/+1 until end of turn."
        var game = Started();
        var skiff = Put(game, Cards.Named("Sky Skiff"), 0);
        var motorist = Put(game, Cards.Named("Veteran Motorist"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var printed = Cards.Named("Sky Skiff").Power ?? 0;

        game.Take(game.LegalActions(P0).First(x => x is ActivateAbility activate && activate.Source == skiff), P0);
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.True(game.State.Object(motorist).Tapped);
        Assert.True(Characteristics.Of(game.State, game.State.Object(skiff)).IsCreature);
        Assert.Equal(printed + 1, Power(game, skiff));
    }

    [Fact]
    public void ACreatureUnderRevokePrivilegesCantCrew()
    {
        // "Enchanted creature can't attack, block, or crew vehicles."
        var game = Started();
        var skiff = Put(game, Cards.Named("Sky Skiff"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.True(Offers(game, skiff));

        var aura = Put(game, Cards.Named("Revoke Privileges"), 1);
        game.Emit(new Attached(aura, bear));
        Assert.False(Offers(game, skiff));

        Put(game, Cards.Vanilla("Wolf", "{1}{G}", 2, 2), 0);
        Assert.True(Offers(game, skiff));
    }

    [Fact]
    public void HarbingerOfTheTidesCostsTwoMoreAtInstantSpeed()
    {
        // "You may cast this spell as though it had flash if you pay {2} more to cast it."
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), 0);
        var harbinger = Put(game, Cards.Named("Harbinger of the Tides"), 0, Zone.Hand);
        Assert.Contains(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == harbinger);

        // In the upkeep it needs {u}{u} and {2} more.
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == harbinger);
        Put(game, Cards.Basic("Island"), 0);
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == harbinger), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(harbinger).Zone);
        Assert.Equal(4, game.BattlefieldOf(0).Count(x => x.Tapped && x.Card.IsLand));
    }

    [Fact]
    public void MutagenConnoisseurCountsTransformedPermanents()
    {
        // "This creature gets +1/+0 for each transformed permanent you control."
        var game = Started();
        var connoisseur = Put(game, Cards.Named("Mutagen Connoisseur"), 0);
        var delver = Put(game, Cards.Named("Delver of Secrets // Insectile Aberration"), 0);
        var before = Power(game, connoisseur);
        game.Transform(delver, toBack: true);
        Assert.Equal(before + 1, Power(game, connoisseur));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Murk Dwellers", "Battering Ram", "Glyph of Destruction", "Veteran Motorist", "Gearshift Ace", "Revoke Privileges", "Bound in Gold", "Harbinger of the Tides", "Mutagen Connoisseur", "Oculus Whelp", "Pull from Eternity", "Riftsweeper" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
