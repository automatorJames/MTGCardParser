using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyFourTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    /// <summary>Picks the most X offered, and the first of everything else.</summary>
    sealed class Greedy : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber { Prompt: "Choose X" } number => new DecisionResponse(Number: number.Max),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            _ => _rest.Decide(state, decision),
        };
    }

    // Sibling of round 1033's Indomitable Creativity: Disorder in the Court's "return the exiled cards to the battlefield tapped
    // under their owners' control at the beginning of the next end step", after "investigate x times".
    [Fact]
    public void Disorder_in_the_court_returns_every_exiled_creature()
    {
        var game = Start(new Greedy());
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic(n % 2 == 0 ? "Plains" : "Island"), P0, Zone.Battlefield);
        var disorder = Put(game, Cards.Named("Disorder in the Court"), P0, Zone.Hand);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == disorder), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(mine).Zone);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Equal(P1, game.State.Object(theirs).Controller);
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
    }

    // Batch 1034: Skyclave Apparition exiled a mana value 3 permanent, then was returned to its owner's hand by Cryptic
    // Command; its leaves trigger resolved and the exiled card's owner got no 3/3 Illusion.
    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Skyclave_apparition_leaving_makes_the_illusion(Zone to)
    {
        var game = Start(new Greedy());
        var victim = Put(game, Cards.Named("Hill Giant"), P1, Zone.Battlefield);
        var skyclave = Put(game, Cards.Named("Skyclave Apparition"), P0, Zone.Hand);
        game.MoveToZone(skyclave, Zone.Battlefield);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(victim).Zone);

        game.MoveToZone(skyclave, to);
        Settle(game);

        var illusion = Assert.Single(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Illusion"));
        Assert.Equal(P1, illusion.Controller);
        Assert.Equal(4, Characteristics.Of(game.State, illusion).Power);
    }

    /// <summary>Notes each yes-or-no question and what it said the life cost was, saying yes.</summary>
    sealed class Asked : IDecisionMaker
    {
        public readonly List<YesNo> Questions = [];
        readonly IDecisionMaker _rest = new Greedy();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo question)
            {
                Questions.Add(question);
                return new DecisionResponse(Yes: true);
            }
            if (decision is ChooseTargets targets && targets.Candidates.FirstOrDefault(x => x.IsObject) is { IsObject: true } permanent)
                return DecisionResponse.Of([permanent]);
            return _rest.Decide(state, decision);
        }
    }

    // Batch 1034: Search paid Sire of Seven Deaths' "ward—pay 7 life" at 8 life, asked only "pay cost", so the bots' guard
    // against paying life down to 2 or less never saw the life it cost.
    [Fact]
    public void Ward_pay_life_is_asked_as_life()
    {
        var asked = new Asked();
        var game = Start(asked);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var sire = Put(game, Cards.Named("Sire of Seven Deaths"), P1, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);

        var ward = Assert.Single(asked.Questions, q => q.Prompt.Contains("ward"));
        Assert.Equal(7, ward.LifeCost);
        Assert.StartsWith("Pay 7 life", ward.Prompt);
        Assert.Equal(13, game.State.Player(P0).Life);
        Assert.Equal(3, game.State.Object(sire).Damage);
    }

    // Batch 1034: the bot gave Elite Spellbinder lifelink with Heliod, Sun-Crowned three times in a turn.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Heliods_lifelink_at_a_creature_that_has_it_is_pointless(bool granted, bool pointless)
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        var heliod = Put(game, Cards.Named("Heliod, Sun-Crowned"), P0, Zone.Battlefield);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        if (granted)
            game.Emit(new TemporaryEffectAdded(new TemporaryEffect(bears, 0, 0, ["Lifelink"], game.State.Turn)));
        game.Emit(new PriorityGiven(P0));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == heliod);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
    }
}
