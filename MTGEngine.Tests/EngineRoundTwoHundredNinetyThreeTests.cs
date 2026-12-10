using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-three (override batch 182):
/// Tasha's Hideous Laughter; Doomsday Excruciator; Sutured Ghoul;
/// Gauntlet of Power; Joyful Stormsculptor; and Cruel Calculations.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(pick is not null ? pick(one) : 0),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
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

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Tasha's Hideous Laughter ----

    [Fact]
    public void TashasHideousLaughterExilesUntilTotalManaValueTwenty()
    {
        var game = Started();
        Flush(game);
        var sixDrop = Cards.Vanilla("Wurm", "{4}{G}{G}", 6, 6);
        var fifth = Put(game, sixDrop, 1, Zone.Library);
        var fourth = Put(game, sixDrop, 1, Zone.Library);
        var third = Put(game, sixDrop, 1, Zone.Library);
        var second = Put(game, sixDrop, 1, Zone.Library);
        var first = Put(game, sixDrop, 1, Zone.Library);
        var laughter = Put(game, Cards.Named("Tasha's Hideous Laughter"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == laughter), P0);
        Settle(game);

        // 4 six-drops = MV 24 >= 20; stops before exiling the 5th.
        Assert.Equal(Zone.Exile, game.State.Object(first).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(second).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(third).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(fourth).Zone);
        Assert.Equal(Zone.Library, game.State.Object(fifth).Zone);
    }

    // ---- 2. Doomsday Excruciator ----

    [Fact]
    public void DoomsdayExcruciatorExilesAllButBottomSixWhenCast()
    {
        var game = Started();
        Flush(game);
        var demon = Put(game, Cards.Named("Doomsday Excruciator"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == demon), P0);
        Settle(game);

        Assert.Equal(6, game.State.Player(P0).Library.Count);
        Assert.Equal(6, game.State.Player(P1).Library.Count);
        Assert.Contains(game.State.Objects.Values, x => x.Zone == Zone.Exile && x.FaceDown);
    }

    // ---- 3. Sutured Ghoul ----

    [Fact]
    public void SuturedGhoulSetsPowerAndToughnessToTotalOfExiledCards()
    {
        var game = Started();
        Flush(game);
        Put(game, Cards.Vanilla("A", "{2}{G}", 3, 4), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("B", "{3}{G}", 5, 2), 0, Zone.Graveyard);
        var ghoul = Put(game, Cards.Named("Sutured Ghoul"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ghoul), P0);
        Settle(game);

        var stats = Characteristics.Of(game.State, game.State.Object(ghoul));
        Assert.Equal(8, stats.Power);
        Assert.Equal(6, stats.Toughness);
    }

    // ---- 4. Gauntlet of Power ----

    [Fact]
    public void GauntletOfPowerAddsExtraManaWhenBasicLandTappedForChosenColor()
    {
        var game = Started(new EagerAgent(pick: one =>
        {
            var idx = one.Options.FindIndex(o => o.Equals("Green", StringComparison.OrdinalIgnoreCase));
            return idx >= 0 ? idx : 0;
        }));
        game.TapsForManaByHand = [P0];
        var gauntlet = Put(game, Cards.Named("Gauntlet of Power"), 0);
        Assert.Equal("Green", game.State.Object(gauntlet).Chosen("Color"));

        var forest = Put(game, Cards.Basic("Forest"), 0);
        var tap = game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == forest);
        game.Take(tap, P0);
        Settle(game);

        Assert.Equal(2, game.State.Player(P0).Pool.Of(Color.Green));
    }

    // ---- 5. Joyful Stormsculptor ----

    [Fact]
    public void JoyfulStormsculptorPingsOpponentAndProtectedBattleOnConvokeCast()
    {
        var game = Started();
        Flush(game);
        Put(game, Cards.Named("Joyful Stormsculptor"), 0);
        var siege = Put(game, Cards.Named("Invasion of Ravnica // Guildpact Paragon"), 0);
        var defenseBefore = game.State.Object(siege).CountersOf("defense");
        Assert.True(defenseBefore > 0);

        var convokeSpell = new CardDefinition("Rally", ManaCost.Parse("{1}"), [], ["Sorcery"], [], null, null, null, [], ["Convoke"], []);
        var spell = Put(game, convokeSpell, 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.Equal(defenseBefore - 1, game.State.Object(siege).CountersOf("defense"));
    }

    // ---- 6. Cruel Calculations ----

    [Fact]
    public void CruelCalculationsDrawsEqualToCardsPutIntoGraveyardFromLibraryThisTurn()
    {
        var game = Started();
        Flush(game);
        for (var i = 0; i < 3; i++)
            game.MoveToZone(game.State.Player(P1).Library[0], Zone.Graveyard);

        var handBefore = game.State.Player(P0).Hand.Count;
        var spell = Put(game, Cards.Named("Cruel Calculations"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        // +1 Put into hand, -1 cast, +3 drawn => handBefore + 3.
        Assert.Equal(handBefore + 3, game.State.Player(P0).Hand.Count);
    }
}
