using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and nine (override batch 298): Unstable Glyphbridge // Sandswirl Wanderglyph - cast, it keeps one creature
/// of power 2 or less of each player's and destroys the rest; transformed, an opponent who casts a spell on their turn can't attack you
/// that turn, and one who attacked you can't cast spells.
/// </summary>
public sealed class EngineRoundFourHundredNineTests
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

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    /// <summary>The opponent: casts <see cref="Spell"/> in its first main phase if given, attacks with all it can, and notes what it may do after.</summary>
    sealed class Opponent : IDecisionMaker
    {
        public ObjectId? Spell, Later;
        public bool Attacked, LaterCastableAfterAttacking;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act:
                {
                    if (Attacked && Later is { } later && act.Options.Any(o => o is CastSpell c && c.Card == later))
                        LaterCastableAfterAttacking = true;
                    var index = Spell is { } spell && state.Object(spell)?.Zone == Zone.Hand ? act.Options.FindIndex(o => o is CastSpell c && c.Card == spell) : -1;
                    return index >= 0 ? DecisionResponse.Choose(index) : DecisionResponse.Pass;
                }
                case ChooseAttackers attackers:
                {
                    var legal = (attackers.LegalAttacks ?? []).Select(x => x.Attacker).Distinct().ToList();
                    Attacked |= legal.Count > 0;
                    return DecisionResponse.Of(legal);
                }
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max));
                case YesNo:
                    return new DecisionResponse(Yes: false);
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Opponent Them) TheirTurn(bool wanderglyph, bool castFirst)
    {
        var them = new Opponent();
        var game = Started(null, them);
        if (wanderglyph)
        {
            var glyph = Put(game, Cards.Named("Unstable Glyphbridge // Sandswirl Wanderglyph"), 0);
            game.Emit(new Transformed(glyph));
        }
        Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        Put(game, Cards.Basic("Plains"), 1);
        Put(game, Cards.Basic("Plains"), 1);
        if (castFirst)
            them.Spell = Put(game, Creature("Squire", "{W}", 1, 2), 1, Zone.Hand);
        them.Later = Put(game, Creature("Page", "{W}", 1, 1), 1, Zone.Hand);
        Settle(game);
        game.PlayTurn(P1);
        return (game, them);
    }

    [Fact]
    public void ASpellOnTheirTurnStopsTheirAttack()
    {
        var (game, them) = TheirTurn(wanderglyph: true, castFirst: true);

        Assert.False(them.Attacked);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void WithoutASpellTheyAttackAndThenCantCast()
    {
        var (game, them) = TheirTurn(wanderglyph: true, castFirst: false);

        Assert.True(them.Attacked);
        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.False(them.LaterCastableAfterAttacking);
    }

    [Fact]
    public void WithoutTheWanderglyphTheyCastAfterAttacking()
    {
        var (game, them) = TheirTurn(wanderglyph: false, castFirst: true);

        Assert.True(them.Attacked);
        Assert.True(them.LaterCastableAfterAttacking);
    }

    static (int Mine, int Theirs) AfterGlyphbridge(bool cast)
    {
        var game = Started();
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Plains"), 0);
        Put(game, Creature("Bear A", "{1}{G}", 2, 2), 0);
        Put(game, Creature("Bear B", "{1}{G}", 2, 2), 0);
        Put(game, Creature("Ogre", "{2}{R}", 4, 4), 0);
        Put(game, Creature("Bear C", "{1}{G}", 2, 2), 1);
        Put(game, Creature("Giant", "{2}{R}", 3, 3), 1);
        var bridge = Put(game, Cards.Named("Unstable Glyphbridge // Sandswirl Wanderglyph"), 0, cast ? Zone.Hand : Zone.Battlefield);
        Settle(game);
        if (cast)
            Cast(game, bridge);
        int Count(PlayerId p) => game.State.Battlefield.Count(x => x.Controller == p && Characteristics.Of(game.State, x).IsCreature);
        return (Count(P0), Count(P1));
    }

    [Fact]
    public void CastItKeepsOneSmallCreatureOfEachPlayers() => Assert.Equal((1, 1), AfterGlyphbridge(cast: true));

    [Fact]
    public void PutOntoTheBattlefieldItDestroysNothing() => Assert.Equal((3, 2), AfterGlyphbridge(cast: false));
}
