using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// The hundredth engine round: "whenever day becomes night or night becomes day", damage a player takes as the price of
/// stopping an effect, triggered abilities that trigger an additional time, and "players can't …" rules.
/// </summary>
public sealed class EngineRoundOneHundredTests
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

    static Game Started(IDecisionMaker second = null, string land = "Mountain", int lands = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void DayBecomingNightTriggersAndTheFirstDayDoesNot()
    {
        // Firmament Sage: "if it's neither day nor night, it becomes day as this creature enters. whenever day becomes night or night becomes day, draw a card."
        var game = Started();
        Assert.Null(game.State.DayNight);
        Put(game, Cards.Named("Firmament Sage"), 0);
        Assert.Equal("Day", game.State.DayNight);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Empty(game.P0().Hand);

        game.SetDayNight("Night");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Single(game.P0().Hand);

        game.SetDayNight("Day");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.P0().Hand.Count);
    }

    [Fact]
    public void DwarvenDrillerDestroysTheLandUnlessItsControllerTakesTheDamage()
    {
        // "{t}: destroy target land unless its controller has this creature deal 2 damage to them."
        var refusing = Started(new PassiveAgent());
        var driller = Put(refusing, Cards.Named("Dwarven Driller"), 0);
        var plains = Put(refusing, Cards.Basic("Plains"), 1);
        refusing.Take(Assert.Single(refusing.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == driller), P0);
        refusing.ResolveStack();
        Assert.Equal(Zone.Graveyard, refusing.State.Object(plains).Zone);
        Assert.Equal(20, refusing.P1().Life);

        var taking = Started(new GreedyAgent(attacks: false));
        var second = Put(taking, Cards.Named("Dwarven Driller"), 0);
        var kept = Put(taking, Cards.Basic("Plains"), 1);
        taking.Take(Assert.Single(taking.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == second), P0);
        taking.ResolveStack();
        Assert.Equal(Zone.Battlefield, taking.State.Object(kept).Zone);
        Assert.Equal(18, taking.P1().Life);
    }

    [Fact]
    public void BarbarianBullyGetsNoBonusWhenAnOpponentTakesTheDamage()
    {
        // "Discard a card at random: this creature gets +2/+2 until end of turn unless a player has this creature deal 4 damage to them."
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new PassiveAgent(), new GreedyAgent(attacks: false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var bully = Put(game, Cards.Named("Barbarian Bully"), 0);
        Put(game, Cards.Basic("Mountain"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == bully), P0);
        game.ResolveStack();
        // The bully's controller, asked first, doesn't take the 4; the opponent does.
        Assert.Equal(16, game.P1().Life);
        Assert.Equal(20, game.P0().Life);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(bully)).Power);
    }

    [Fact]
    public void TwinflameTravelersMakesAnotherElementalsAbilityTriggerAgain()
    {
        // "If a triggered ability of another elemental you control triggers, it triggers an additional time."
        var game = Started();
        Put(game, Cards.Named("Twinflame Travelers"), 0);
        // Mulldrifter is an elemental: "when this creature enters, draw two cards."
        Put(game, Cards.Named("Mulldrifter"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(4, game.P0().Hand.Count);

        // Not an opponent's elemental.
        var hand = game.P1().Hand.Count;
        Put(game, Cards.Named("Mulldrifter"), 1);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 2, game.P1().Hand.Count);
    }

    [Fact]
    public void WizardsStaffMakesTheEquippedCreaturesAbilityTriggerAgain()
    {
        // "If a triggered ability of equipped creature triggers, that ability triggers an additional time."
        var game = Started();
        var staff = Put(game, Cards.Named("Wizard's Staff"), 0);
        // Soul Warden: "whenever another creature enters, you gain 1 life."
        var warden = Put(game, Cards.Named("Soul Warden"), 0);
        game.Emit(new Attached(staff, warden));
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(22, game.P0().Life);
    }

    [Fact]
    public void PlayersCantDrawMoreThanOneCardEachTurnOrCycle()
    {
        // Spirit of the Labyrinth: "each player can't draw more than one card each turn."
        var game = Started();
        Put(game, Cards.Named("Spirit of the Labyrinth"), 0);
        game.Draw(P0, 3);
        game.Draw(P1, 2);
        Assert.Single(game.P0().Hand);
        Assert.Single(game.P1().Hand);

        // Narset, Parter of Veils: only her controller's opponents.
        var narset = Started();
        Put(narset, Cards.Named("Narset, Parter of Veils"), 0);
        narset.Draw(P0, 3);
        narset.Draw(P1, 3);
        Assert.Equal(3, narset.P0().Hand.Count);
        Assert.Single(narset.P1().Hand);

        // Stabilizer: "players can't cycle cards."
        var cycling = Started(lands: 3);
        var cerodon = Put(cycling, Cards.Named("Desert Cerodon"), 0, Zone.Hand);
        Assert.Contains(cycling.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == cerodon);
        Put(cycling, Cards.Named("Stabilizer"), 1);
        Assert.DoesNotContain(cycling.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == cerodon);
    }

    [Fact]
    public void PlayersCantSearchLibrariesOrActivateLoyaltyAbilities()
    {
        // Mindlock Orb: "players can't search libraries." Rampant Growth finds nothing.
        var game = Started(land: "Forest");
        Put(game, Cards.Named("Mindlock Orb"), 1);
        var growth = Cards.Named("Rampant Growth").Abilities.OfType<SpellAbility>().Single().Effect;
        Interpreter.Execute(growth, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Empty(game.BattlefieldOf(0));
        Assert.DoesNotContain(game.Log, x => x is LibrarySearched);

        // The Immortal Sun: "players can't activate planeswalkers' loyalty abilities."
        var sun = Started();
        var jace = Put(sun, Cards.Named("Jace Beleren"), 0);
        Assert.Contains(sun.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == jace);
        Put(sun, Cards.Named("The Immortal Sun"), 1);
        Assert.DoesNotContain(sun.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == jace);
    }

    [Fact]
    public void PlayersCantPayLifeOrSacrificeCreaturesAsCosts()
    {
        // Angel of Jubilation: "players can't pay life or sacrifice creatures to cast spells or activate abilities."
        var game = Started(land: "Swamp", lands: 3);
        // Erebos: "{1}{b}, pay 2 life: draw a card." Grimgrin: "sacrifice another creature: untap grimgrin and put a +1/+1 counter on it."
        var erebos = Put(game, Cards.Named("Erebos, God of the Dead"), 0);
        var grimgrin = Put(game, Cards.Named("Grimgrin, Corpse-Born"), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.Contains(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == erebos);
        Assert.Contains(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == grimgrin);

        Put(game, Cards.Named("Angel of Jubilation"), 1);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == erebos);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility activate && activate.Source == grimgrin);
    }

    [Fact]
    public void MeliraTheLivingCureAllowsOnePoisonCounterATurn()
    {
        // "If you would get one or more poison counters, instead you get one poison counter and you can't get additional poison counters this turn."
        var game = Started();
        Put(game, Cards.Named("Melira, the Living Cure"), 0);
        game.Emit(new PoisonChanged(P0, 3));
        Assert.Equal(1, game.P0().Poison);
        game.Emit(new PoisonChanged(P0, 2));
        Assert.Equal(1, game.P0().Poison);
        // Her controller only.
        game.Emit(new PoisonChanged(P1, 3));
        Assert.Equal(3, game.P1().Poison);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Firmament Sage", "Sunrise Cavalier", "Dwarven Driller", "Barbarian Bully", "Twinflame Travelers", "Wizard's Staff", "Stabilizer", "Spirit of the Labyrinth", "Narset, Parter of Veils", "Mindlock Orb", "The Immortal Sun", "Angel of Jubilation", "Yasharn, Implacable Earth", "Melira, the Living Cure" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
