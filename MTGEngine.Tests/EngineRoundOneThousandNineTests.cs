
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandNineTests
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

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Sweep backlog (r1006 re-probe): "tap three untapped elves you control: add {g}{g}{g}" (Heritage Druid), "tap two untapped
    // elves you control: add one mana of any color" (Birchlore Rangers) never counted toward a payment.
    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Heritage_Druid_pays_by_tapping_summoning_sick_elves(int elves, bool pays)
    {
        var game = Start();
        var druid = Put(game, Cards.Named("Heritage Druid"), P0, Zone.Battlefield);
        var crew = new List<ObjectId> { druid };
        for (var i = 1; i < elves; i++)
            crew.Add(Put(game, Cards.Named("Elvish Visionary"), P0, Zone.Battlefield));
        // Negative case: two elves aren't enough.
        Assert.Equal(pays, game.PayMana(P0, ManaCost.Parse("{G}{G}{G}")));
        if (pays)
            Assert.All(crew, x => Assert.True(game.State.Object(x).Tapped));
    }

    // Sweep r926: "until your next turn, target creature gets -3/-0, up to one other target creature gets -2/-0, …" (Blue Dragon)
    // and "until end of turn, that creature gets +2/+0. If it's red, it gains trample" (Aurelia, Exemplar of Justice): the buffs
    // after the first were lowered with no duration and lasted for good.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_duration_said_once_holds_for_each_buff_after_it(bool carried)
    {
        var game = Start();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        var endOfTurn = new UntilPhase(new PhaseRef("EndOfTurn"));
        Effect effect = carried
            ? new Sequence([new Pump(new Self(), new Fixed(2), new Fixed(0), Duration: endOfTurn), new Pump(new Self(), new Fixed(-1), new Fixed(0))])
            : new Pump(new Self(), new Fixed(-1), new Fixed(0));
        Interpreter.Execute(effect, new EffectContext(game, P0, bear, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        var buffs = game.State.Temporary.Where(x => x.Target == bear).ToList();
        Assert.NotEmpty(buffs);
        // Negative case: a buff alone with no duration said is left as it was.
        Assert.Equal(carried, buffs.All(x => x.UntilEndOfTurn is not null));
    }

    // Sweep r998: Jace, Unraveler of Secrets' emblem was nameless ("Emblem"), showed no text, and its trigger read empty on the stack.
    [Fact]
    public void An_emblem_is_named_for_its_source_and_keeps_its_text()
    {
        var game = Start();
        var jace = Put(game, Cards.Named("Jace, Unraveler of Secrets"), P0, Zone.Battlefield);
        var minus = game.State.Object(jace).Card.Abilities.OfType<LoyaltyAbility>().Last();
        Interpreter.Execute(minus.Effect, new EffectContext(game, P0, jace, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        var emblem = Assert.Single(game.State.Emblems);
        Assert.Equal("Jace, Unraveler of Secrets emblem", emblem.Card.Name);
        Assert.Equal("Whenever an opponent casts their first spell each turn, counter that spell.", emblem.Chosen(Interpreter.EmblemTextKey));
        var trigger = emblem.Card.Abilities.OfType<TriggeredAbility>().Single();
        Assert.True(Interpreter.TriggerText.TryGetValue(trigger.Effect, out var said));
        Assert.Equal("Whenever an opponent casts their first spell each turn", said);
        // Negative case: an emblem made with no source named keeps the plain name.
        Interpreter.Execute(minus.Effect, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Contains(game.State.Emblems, x => x.Card.Name == "Emblem");
    }
}
