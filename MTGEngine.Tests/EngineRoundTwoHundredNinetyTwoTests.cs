using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-two (override batch 181):
/// Once Upon a Time; Soul Transfer; Fearless Swashbuckler;
/// Invasion of Ravnica // Guildpact Paragon; Truce; and Gollum, Riddle Master.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, int? number = null, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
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

    // ---- 1. Once Upon a Time ----

    [Fact]
    public void OnceUponATimeIsFreeAsFirstSpellOfGame()
    {
        var game = Started();
        var first = Put(game, Cards.Named("Once Upon a Time"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Once Upon a Time"), 0, Zone.Hand);

        // With 0 mana, the first Once Upon a Time is castable via its free alternative cost.
        var freeCast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == first && x.Alternative >= 0);
        Assert.NotNull(freeCast);
        game.Take(freeCast, P0);
        Settle(game);

        // After casting a spell this game, the second Once Upon a Time is no longer free.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == second);
    }

    // ---- 2. Soul Transfer ----

    [Fact]
    public void SoulTransferChoosesBothModesWhenControllingArtifactAndEnchantment()
    {
        var game = Started();
        Flush(game);
        Put(game, Cards.Named("Lens of Clarity"), 0);
        Put(game, Cards.Named("Fasting"), 0);
        var oppCreature = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        var gyCreature = Put(game, Cards.Vanilla("Dead Bear", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        var transfer = Put(game, Cards.Named("Soul Transfer"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == transfer), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(oppCreature).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(gyCreature).Zone);
    }

    // ---- 3. Fearless Swashbuckler ----

    [Fact]
    public void FearlessSwashbucklerDrawsThreeDiscardsTwoWhenPirateAndVehicleAttack()
    {
        var game = Started();
        var pirate = Put(game, Cards.Named("Fearless Swashbuckler"), 0);
        var vehicle = Put(game, new CardDefinition("Skiff", ManaCost.Parse("{2}"), [], ["Artifact", "Creature"], ["Vehicle"], 3, 3, null, [], [], []), 0);
        var handBefore = game.State.Player(P0).Hand.Count;
        var gyBefore = game.State.Player(P0).Graveyard.Count;

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [pirate, vehicle]));
        Settle(game);

        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(gyBefore + 2, game.State.Player(P0).Graveyard.Count);
    }

    // ---- 4. Invasion of Ravnica // Guildpact Paragon ----

    [Fact]
    public void InvasionOfRavnicaExilesNonTwoColorPermanentOnly()
    {
        var game = Started();
        Flush(game);
        var twoColor = Put(game, new CardDefinition("Guildmage", ManaCost.Parse("{G}{W}"), [], ["Creature"], ["Elf"], 2, 2, null, [], [], [Color.Green, Color.White]), 1);
        var monoColor = Put(game, Cards.Vanilla("Mono Bear", "{1}{G}", 2, 2), 1);
        var siege = Put(game, Cards.Named("Invasion of Ravnica // Guildpact Paragon"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == siege), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(monoColor).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(twoColor).Zone);
    }

    // ---- 5. Truce ----

    [Fact]
    public void TruceGainsTwoLifePerCardNotDrawn()
    {
        // P0 draws 2 (0 life); P1 declines drawing (0 drawn -> gains 4 life).
        // "Up to two" is answered by how many: declining is drawing none.
        var game = Started(new EagerAgent(yes: true, number: 2), new EagerAgent(yes: false, number: 0));
        Flush(game);
        var p0Hand = game.State.Player(P0).Hand.Count;
        var p1Hand = game.State.Player(P1).Hand.Count;
        var truce = Put(game, Cards.Named("Truce"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == truce), P0);
        Settle(game);

        Assert.Equal(p0Hand + 2, game.State.Player(P0).Hand.Count);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(p1Hand, game.State.Player(P1).Hand.Count);
        Assert.Equal(24, game.State.Player(P1).Life);
    }

    // ---- 6. Gollum, Riddle Master ----

    [Fact]
    public void GollumRiddleMasterTriggersOnChosenParityAndSpendsModes()
    {
        var game = Started();
        var gollum = Put(game, Cards.Named("Gollum, Riddle Master"), 0);
        var parity = game.State.Object(gollum).Chosen("OddOrEven");
        Assert.True(parity is "Odd" or "Even");
        var cost = parity == "Odd" ? "{1}" : "{2}";

        var spell1 = Put(game, new CardDefinition("One", ManaCost.Parse(cost), [], ["Instant"], [], null, null, null, [], [], []), 1, Zone.Hand);
        var spell2 = Put(game, new CardDefinition("Two", ManaCost.Parse(cost), [], ["Instant"], [], null, null, null, [], [], []), 1, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        Flush(game, 1);

        // First matching spell -> mode 0 (+1/+1 counter on Gollum).
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell1), P1);
        Settle(game);
        Assert.Equal(1, game.State.Object(gollum).CountersOf("+1/+1"));

        // Second matching spell -> mode 1 (each opponent loses 2, you gain 2).
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell2), P1);
        Settle(game);
        Assert.Equal(18, game.State.Player(P1).Life);
        Assert.Equal(22, game.State.Player(P0).Life);
    }
}
