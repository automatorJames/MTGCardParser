using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 112: costs made less or more, abilities given to other permanents, mana for some things only, what can't be done, and creatures that lose or gain what they are.</summary>
public sealed class Parcel112Tests : CardPlay
{
    /// <summary>
    /// Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number, an option); keeps what was asked.
    /// Creatures attack <see cref="At"/>, where it is set.
    /// </summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public ObjectId? At;

        public readonly List<Decision> Asked = [];

        /// <summary>The prompt of each choice of objects or players and the names it offered then.</summary>
        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => NameOf(state, x)).Order())));
            if (decision is ChooseAttackers attackers && At is { } at)
                return new DecisionResponse(Attacks: [.. attackers.LegalAttacks.Where(x => x.Defender.Object == at && rest.Attacking?.Contains(x.Attacker) != false)]);
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one:
                            var at1 = one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase));
                            return at1 < 0 && one.AnyName is not null ? new DecisionResponse(Text: pick) : DecisionResponse.Choose(Math.Max(0, at1));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name.Split(" // ")[0] : null;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    /// <summary>A game where player 0 answers choices with these names first.</summary>
    static Game Start(string wants) => Start(new Do(wants));

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) => Of(game, who).Offers.LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)).Names;

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    static CardDefinition Robot(string name, int power = 2, int toughness = 2, string cost = "{2}", string type = "Construct") => Body(name, power, toughness, type, cost) with { Types = ["Artifact", "Creature"] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone", string cost = "{2}") => Put(game, Thing(name, cost, "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    /// <summary>Of these keywords, those it has.</summary>
    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    static void Untaps(Game game, PlayerId whose) => Turn(game, whose, Step.Untap);

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    /// <summary>Whether this creature can block that one: a combat as far as the blocks, and ended.</summary>
    static bool Stops(Game game, ObjectId blocker, ObjectId attacker)
    {
        Assert.Contains(game.State.Object(attacker).Card.Name, Declare(game, attacker));
        var stops = Blocks(game, (blocker, attacker)) != "";
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        Go(game, Step.Main2);
        return stops;
    }

    /// <summary>The ways of casting this card for this mana: as its front face ("front"), its other face ("back") or else in the way named.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card, string mana, string way = "front", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && way == (x.Alternative == Game.BackFaceCast ? "back" : x.Alternative == -1 ? "front" : Game.AlternativeName(x.Alternative)))];
    }

    static bool For(Game game, ObjectId card, string mana, string way = "front", PlayerId? by = null) => Ways(game, card, mana, way, by).Count > 0;

    /// <summary>This mana is enough to cast the card, and less isn't.</summary>
    static void Costs(Game game, ObjectId card, string mana, string way = "front", PlayerId? by = null)
    {
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, card, less, way, by), $"castable for {less}");
        Assert.True(For(game, card, mana, way, by), $"not castable for {mana}");
    }

    /// <summary>Casts the card from where it is for this mana, all of which it takes.</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = "front", PlayerId? by = null, bool settle = true)
    {
        var ways = Ways(game, card, mana, way, by);
        Assert.True(ways.Count > 0, $"not castable for {mana}");
        game.Take(ways[0], by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = "front", PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way = "front", PlayerId? by = null, bool settle = true)
    {
        var id = Held(game, card, by);
        Costs(game, id, mana, way, by);
        return As(game, id, mana, way, by, settle);
    }

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void Land(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == card), by ?? P0);
        Settle(game);
    }

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Come(Game game, string card, PlayerId? owner = null) => Come(game, Named(card), owner);

    static ObjectId Wear(Game game, CardDefinition attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by ?? P0, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null) => Wear(game, Named(attachment), on, by);

    /// <summary>What an activated ability of this permanent would cost: this is enough, and less isn't.</summary>
    static void Asks(Game game, ObjectId source, string mana, string text = "", PlayerId? by = null)
    {
        foreach (var less in TooLittle(mana))
            Assert.False(Offered(game, source, less, text, by), $"offered for {less}");
        Assert.True(Offered(game, source, mana, text, by), $"not offered for {mana}");
    }

    /// <summary>Activates an ability with this mana, all of which it takes, its targets chosen as the player says.</summary>
    static void Buy(Game game, ObjectId source, string mana, string text = "", PlayerId? by = null, bool settle = true)
    {
        Assert.True(Offered(game, source, mana, text, by), "not offered");
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
    }

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static void Set(Game game, ObjectId walker, int loyalty) => game.Emit(new CountersChanged(walker, "loyalty", loyalty - Loyalty(game, walker)));

    static bool Loyal(Game game, ObjectId walker, int change, PlayerId? by = null) => Abilities(game, walker, by).Any(x => x.Text.StartsWith($"[{change:+#;-#;0}]"));

    /// <summary>Activates a loyalty ability by its change, after seeing that one loyalty less isn't enough.</summary>
    static void Loyally(Game game, ObjectId walker, int change)
    {
        var before = Loyalty(game, walker);
        if (change < 0)
        {
            Set(game, walker, -change - 1);
            Assert.False(Loyal(game, walker, change));
            Set(game, walker, before);
        }
        game.Take(Assert.Single(Abilities(game, walker), x => x.Text.StartsWith($"[{change:+#;-#;0}]")), P0);
        Assert.Equal(before + change, Loyalty(game, walker));
        Settle(game);
    }

    /// <summary>Taps a permanent for mana by hand; what the pool then has, the mana for some things only in brackets.</summary>
    static string Taps(Game game, ObjectId id, Color? color = null, bool pool = true)
    {
        var who = game.State.Object(id).Controller;
        game.TapsForManaByHand = [who];
        game.Emit(new Untapped(id));
        if (pool) Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == id && (color is null || x.Color == color)), who);
        game.CheckStateAndTriggers();
        game.TapsForManaByHand = [];
        return InPool(game, who);
    }

    static string InPool(Game game, PlayerId? of = null)
    {
        var who = game.State.Player(of ?? P0);
        string Word(Color? color, int amount) => string.Concat(Enumerable.Repeat(color is { } c ? ManaCost.Symbol(c) : "C", amount));
        var free = string.Concat(Colors.All.Select(x => Word(x, who.Pool.Of(x)))) + Word(null, who.Pool.Total - Colors.All.Sum(x => who.Pool.Of(x)));
        var bound = string.Concat(who.RestrictedList.Select(x => Word(x.Color, x.Amount)));
        return bound == "" ? free : $"{free}[{bound}]";
    }

    /// <summary>With what is now in the pool: whether this card could be cast.</summary>
    static bool Affords(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    /// <summary>With what is now in the pool: whether an ability of this permanent could be activated.</summary>
    static bool AffordsAbility(Game game, ObjectId source, string text = "", PlayerId? by = null) => Abilities(game, source, by).Any(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));

    static bool Sees(Game game, ObjectId card, PlayerId who) => game.State.Object(card).IsKnownTo(who);

    static bool Lost(Game game, PlayerId who) => game.State.Player(who).Lost;

    /// <summary>Whether this player could aim a spell of this color at it: the names a harmless one of theirs may target.</summary>
    static bool Aimed(Game game, string spell, ObjectId at, PlayerId by)
    {
        var card = Held(game, spell, by);
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by));
        var cast = game.LegalActions(by).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
        if (cast is null) return false;
        var was = Of(game, by).Offers.Count;
        game.Take(cast, by);
        var offered = Of(game, by).Offers.Skip(was).First().Names.Contains(game.State.Object(at).Card.Name.Split(" // ")[0]);
        game.Emit(new Countered(game.State.Stack[^1].Id));
        return offered;
    }

    static void Rested(Game game, PlayerId? of = null) => game.Emit(new SummoningSicknessCleared(of ?? P0));

    // ---- Costs made less or more ----

    [Fact]
    public void Serpent_of_the_Pass_costs_less_for_each_noncreature_nonland_card_in_your_graveyard()
    {
        var game = Start();
        foreach (var card in new[] { Named("Shock"), Thing("Rock", "{2}", "Artifact"), Bear, Named("Forest"), Robot("Robot") }) Grave(game, card);
        Grave(game, "Shock", P1);
        var it = Held(game, "Serpent of the Pass");
        Costs(game, it, "{3}{U}{U}");
        for (var i = 0; i < 6; i++) Grave(game, "Shock");
        Costs(game, it, "{U}{U}");
        Assert.Equal("6/5", PT(game, As(game, it, "{U}{U}")));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Serpent_of_the_Pass_has_flash_with_three_lessons_in_your_graveyard(int lessons, bool castable)
    {
        var game = Start();
        for (var i = 0; i < lessons; i++) Grave(game, "Environmental Sciences");
        var it = Held(game, "Serpent of the Pass");
        Turn(game, P1);
        Assert.Equal(castable, For(game, it, "{5}{U}{U}"));
    }

    [Fact]
    public void Thrasta_Tempests_Roar_costs_three_less_for_each_other_spell_and_has_hexproof_the_turn_it_enters()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Held(game, "Thrasta, Tempest's Roar");
        Costs(game, it, "{10}{G}{G}");
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        Costs(game, it, "{4}{G}{G}");
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}");
        Costs(game, it, "{G}{G}");
        As(game, it, "{G}{G}");
        Assert.Equal(("7/7", "Trample,Haste,Hexproof"), (PT(game, it), All(game, it, "Trample", "Haste", "Hexproof")));
        Assert.False(Aimed(game, "Murder", it, P1));
        Turn(game, P1);
        Assert.False(Has(game, it, "Hexproof"));
        Assert.True(Aimed(game, "Murder", it, P1));
    }

    [Fact]
    public void Thrasta_Tempests_Roar_tramples_over_planeswalkers()
    {
        var game = Start();
        var it = Put(game, "Thrasta, Tempest's Roar");
        var jace = Put(game, "Jace Beleren", P1);
        Set(game, jace, 2);
        Of(game).At = jace;
        Fight(game, [it]);
        Assert.Equal((Zone.Graveyard, 15), (In(game, jace), Life(game, P1)));
    }

    [Fact]
    public void Demilich_costs_a_blue_less_for_each_instant_and_sorcery_you_cast()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Held(game, "Demilich");
        Costs(game, it, "{U}{U}{U}{U}");
        As(game, "Shock", "{R}");
        Cast(game, Bear);
        As(game, "Shock", "{R}", by: P1);
        Costs(game, it, "{U}{U}{U}");
        As(game, "Lava Axe", "{4}{R}");
        Costs(game, it, "{U}{U}");
        Assert.Equal("4/3", PT(game, As(game, it, "{U}{U}")));
    }

    [Fact]
    public void Demilich_casts_a_copy_as_it_attacks_and_comes_from_the_graveyard_for_four_spells()
    {
        var game = Start(new Do("Lava Axe|P1"));
        var (axe, it) = (Grave(game, "Lava Axe"), Grave(game, "Demilich"));
        for (var i = 0; i < 3; i++) Grave(game, "Shock");
        Costs(game, it, "{U}{U}{U}{U}");
        Say(game, "exile", "Shock|Lava Axe");
        As(game, it, "{U}{U}{U}{U}");
        Assert.Equal((Zone.Battlefield, 0, 4), (In(game, it), game.P0().Graveyard.Count, game.P0().Exile.Count));
        Of(game).Picks.Clear();
        Assert.False(For(game, Grave(game, "Demilich"), "{U}{U}{U}{U}"));
        Rested(game);
        var second = Grave(game, "Lava Axe");
        for (var i = 0; i < 5; i++) Put(game, "Mountain");
        Pool(game, "");
        Declare(game, it);
        Assert.Equal((Zone.Exile, 15, 5), (In(game, second), Life(game, P1), game.State.Battlefield.Count(x => x.Card.Name == "Mountain" && x.Tapped)));
    }

    [Fact]
    public void Zimone_Infinite_Analyst_cheapens_the_first_spell_with_x_each_turn_and_grows_from_it()
    {
        var game = Start("P1");
        var it = Play(game, "Zimone, Infinite Analyst", "{1}{G}{U}");
        int Most(string mana, PlayerId? by = null) => Ways(game, Held(game, "Blaze", by), mana, by: by)[0].MaxX;
        Assert.Equal(2, Most("{2}{R}"));
        As(game, "Blaze", "{2}{R}");
        Assert.Equal((2, "2/6", 18), (Counters(game, it), PT(game, it), Life(game, P1)));
        Assert.Equal(2, Most("{2}{R}"));
        As(game, "Blaze", "{2}{R}");
        Assert.Equal((2, 16), (Counters(game, it), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal(2, Most("{2}{R}", P1));
        As(game, "Blaze", "{2}{R}", by: P1);
        Assert.Equal(2, Counters(game, it));
        Turn(game, P0);
        As(game, "Shock", "{R}");
        var life = Life(game, P1);
        Assert.Equal(3, Most("{1}{R}"));
        As(game, "Blaze", "{1}{R}");
        Assert.Equal((4, life - 3), (Counters(game, it), Life(game, P1)));
        Assert.Equal(1, Most("{1}{R}"));
    }

    [Fact]
    public void The_Kenriths_Royal_Funeral_draws_for_the_greatest_and_cheapens_legendary_spells()
    {
        var game = Start("Common|Elder|Younger");
        var (elder, younger, common) = (Grave(game, Legend("Elder", cost: "{4}{B}{B}")), Grave(game, Legend("Younger", cost: "{1}{W}")), Grave(game, Creature("Common", cost: "{7}{G}")));
        Play(game, "The Kenriths' Royal Funeral", "{2}{W}{B}");
        Assert.Equal(("Exile,Exile,Graveyard", 6, 14), (Zones(game, elder, younger, common), Hand(game), Life(game)));
        var heir = Held(game, Legend("Heir", cost: "{3}{G}"));
        Costs(game, heir, "{1}{G}");
        Costs(game, Held(game, Creature("Page", cost: "{3}{G}")), "{3}{G}");
        game.MoveToZone(elder, Zone.Hand);
        Costs(game, heir, "{2}{G}");
        Turn(game, P1);
        Costs(game, Held(game, Legend("Rival", cost: "{3}{G}"), P1), "{3}{G}", by: P1);
    }

    [Fact]
    public void Beluna_Grandsquall_cheapens_permanent_spells_with_an_adventure()
    {
        var game = Start("P1");
        var it = Play(game, "Beluna Grandsquall // Seek Thrills", "{G}{U}{R}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Trample")));
        var giant = Held(game, "Bonecrusher Giant // Stomp");
        Costs(game, giant, "{1}{R}");
        Costs(game, giant, "{1}{R}", "back");
        Costs(game, Held(game, Creature("Common", cost: "{2}{R}")), "{2}{R}");
        As(game, giant, "{1}{R}", "back");
        Assert.Equal((Zone.Exile, 18), (In(game, giant), Life(game, P1)));
        Costs(game, giant, "{1}{R}");
        Turn(game, P1);
        Costs(game, Held(game, "Bonecrusher Giant // Stomp", P1), "{2}{R}", by: P1);
    }

    [Fact]
    public void Seek_Thrills_mills_seven_and_takes_the_cards_with_an_adventure()
    {
        var game = Start();
        foreach (var name in new[] { "Shock", "Forest", "Shock", "Bonecrusher Giant // Stomp", "Shock", "Lovestruck Beast // Heart's Desire", "Shock" }) Top(game, name);
        var it = Way(game, "Beluna Grandsquall // Seek Thrills", "{2}{G}{U}{R}", "back");
        Assert.Equal(("Bonecrusher Giant // Stomp,Lovestruck Beast // Heart's Desire", "Forest,Shock,Shock,Shock,Shock", 40, Zone.Exile), (HandOf(game), GraveOf(game), Library(game), In(game, it)));
        Assert.Equal(Zone.Battlefield, In(game, As(game, it, "{G}{U}{R}")));
    }

    [Fact]
    public void Council_of_the_Absolute_forbids_and_cheapens_the_spell_named()
    {
        var game = Start();
        Say(game, "name", "Lava Axe");
        var axe = Held(game, "Lava Axe");
        var it = Play(game, "Council of the Absolute", "{2}{W}{U}");
        Assert.Equal("2/4", PT(game, it));
        Costs(game, axe, "{2}{R}");
        Costs(game, Held(game, "Divination"), "{2}{U}");
        Turn(game, P1);
        Assert.False(For(game, Held(game, "Lava Axe", P1), "{6}{R}", by: P1));
        Costs(game, Held(game, "Divination", P1), "{2}{U}", by: P1);
    }

    [Fact]
    public void The_Immortal_Sun_silences_planeswalkers_cheapens_your_spells_draws_and_strengthens()
    {
        var game = Start();
        var (jace, theirs) = (Put(game, "Jace Beleren"), Put(game, "Jace Beleren", P1));
        Assert.True(Loyal(game, jace, 2));
        Play(game, "The Immortal Sun", "{6}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("3/3 2/2", PTs(game, mine, foe));
        Assert.False(Loyal(game, jace, 2));
        Costs(game, Held(game, "Lava Axe"), "{3}{R}");
        Turn(game, P1);
        Assert.False(Loyal(game, theirs, 2, P1));
        Costs(game, Held(game, "Lava Axe", P1), "{4}{R}", by: P1);
        var held = (Hand(game), Hand(game, P1));
        Turn(game, P1, Step.Draw);
        Assert.Equal((held.Item1, held.Item2 + 1), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal(held.Item1 + 2, Hand(game));
    }

    [Fact]
    public void Damping_Sphere_taxes_each_further_spell_and_lands_that_make_two_mana()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        As(game, "Shock", "{R}");
        Play(game, "Damping Sphere", "{2}");
        Costs(game, Held(game, "Shock"), "{2}{R}");
        Costs(game, Held(game, "Shock", P1), "{R}", by: P1);
        As(game, "Shock", "{R}", by: P1);
        Costs(game, Held(game, "Shock", P1), "{1}{R}", by: P1);
        Assert.Equal(("C", "C", "G"), (Taps(game, Put(game, "Simic Growth Chamber")), Taps(game, Put(game, "Ancient Tomb")), Taps(game, Put(game, "Forest"))));
    }

    [Fact]
    public void Reidane_God_of_the_Worthy_taps_their_snow_lands_and_taxes_their_great_spells()
    {
        var game = Start();
        var it = Play(game, "Reidane, God of the Worthy // Valkmira, Protector's Shield", "{2}{W}");
        Assert.Equal(("2/3", "Flying,Vigilance"), (PT(game, it), All(game, it, "Flying", "Vigilance")));
        Costs(game, Held(game, "Lava Axe"), "{4}{R}");
        Assert.False(Tapped(game, PlayLand(game, "Snow-Covered Forest")));
        Turn(game, P1);
        Costs(game, Held(game, "Lava Axe", P1), "{6}{R}", by: P1);
        Costs(game, Held(game, "Divination", P1), "{2}{U}", by: P1);
        Costs(game, Held(game, Creature("Ox", cost: "{4}{G}"), P1), "{4}{G}", by: P1);
        var land = Held(game, "Snow-Covered Forest", P1);
        Land(game, land, P1);
        Assert.Equal("TU", Turned(game, land, Come(game, "Forest", P1)));
    }

    [Theory]
    [InlineData("{2}{R}", 2)]
    [InlineData("{4}{R}", 2)]
    [InlineData("{5}{R}", 3)]
    public void Reidane_God_of_the_Worthy_taxes_x_spells_by_the_x_chosen(string mana, int most)
    {
        var game = Start();
        Put(game, "Reidane, God of the Worthy // Valkmira, Protector's Shield");
        Turn(game, P1);
        Assert.Equal(most, Ways(game, Held(game, "Blaze", P1), mana, by: P1)[0].MaxX);
    }

    [Fact]
    public void Valkmira_Protectors_Shield_prevents_one_of_their_damage_and_guards_all_but_itself()
    {
        var game = Start(new Do(), new Do("P0|Valkmira, Protector's Shield"));
        var it = Way(game, "Reidane, God of the Worthy // Valkmira, Protector's Shield", "{3}{W}", "back");
        var (mine, foe) = (Mine(game, 1, 5), Foe(game, 1, 5));
        Hit(game, foe, P0, 3);
        Hit(game, foe, mine, 3);
        Hit(game, mine, foe, 3);
        Hit(game, mine, P0, 3);
        Assert.Equal((15, 2, 3), (Life(game), Damage(game, mine), Damage(game, foe)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(15, Life(game));
        var plains = Put(game, "Plains", P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal((14, true), (Life(game), Tapped(game, plains)));
        Say(game, "target", "Mine", P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Of(game, P1).Picks.Clear();
        As(game, "Naturalize", "{1}{G}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Chill_taxes_red_spells_of_both()
    {
        var game = Start();
        Play(game, "Chill", "{1}{U}");
        Costs(game, Held(game, "Shock"), "{2}{R}");
        Costs(game, Held(game, Creature("Gold", cost: "{R}{G}")), "{2}{R}{G}");
        Costs(game, Held(game, "Divination"), "{2}{U}");
        Turn(game, P1);
        Costs(game, Held(game, "Lava Axe", P1), "{6}{R}", by: P1);
    }

    // ---- Lands and triggers that don't ----

    [Fact]
    public void Land_Cap_stays_tapped_while_it_has_a_depletion_counter()
    {
        var game = Start();
        var it = PlayLand(game, "Land Cap");
        Assert.Equal("UW", TapsFor(game, it));
        Assert.Equal("W", Taps(game, it, Color.White));
        Assert.Equal((1, true), (Counters(game, it, "depletion"), Tapped(game, it)));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal((1, true), (Counters(game, it, "depletion"), Tapped(game, it)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((0, true), (Counters(game, it, "depletion"), Tapped(game, it)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Doorkeeper_Thrull_lets_no_creature_or_artifact_trigger_by_entering()
    {
        var game = Start();
        foreach (var who in new[] { P0, P1 }) Put(game, "Soul Warden", who);
        Put(game, "Grazing Gladehart");
        Settle(game);
        Gain(game, 20 - Life(game));
        Gain(game, 20 - Life(game, P1), P1);
        Turn(game, P1);
        var it = Play(game, "Doorkeeper Thrull", "{1}{W}");
        Assert.Equal(("1/2", true, "20:20"), (PT(game, it), Has(game, it, "Flying"), Lives(game)));
        Cast(game, "Elvish Visionary", P1);
        Cast(game, "Ichor Wellspring", P1);
        Turn(game, P0);
        Cast(game, "Elvish Visionary");
        Come(game, "Dryad Arbor");
        Assert.Equal((3, 3, "20:20", 0, 1), (Counters(game, Cast(game, "Triskelion")), Counters(game, Come(game, "Triskelion", P1)), Lives(game), Hand(game), Hand(game, P1) + 1));
        PlayLand(game, "Forest");
        Assert.Equal("22:20", Lives(game));
        Cast(game, "Omen of the Sea");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Toralf_God_of_Fury_passes_on_excess_damage_that_is_not_combat_damage()
    {
        var game = Start("Foe|Mine|P1");
        var it = Play(game, "Toralf, God of Fury // Toralf's Hammer", "{2}{R}{R}");
        Assert.Equal(("5/4", true), (PT(game, it), Has(game, it, "Trample")));
        var foe = Foe(game, 1, 1, keywords: "Indestructible");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(("20:18", 3), (Lives(game), Damage(game, foe)));
        Fight(game, [Mine(game, 9, 9, "Ox")], (foe, game.State.Battlefield.Last().Id));
        Assert.Equal(("20:18", 12), (Lives(game), Damage(game, foe)));
        game.Emit(new ObjectCeased(foe));
        Mine(game, 1, 1);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("20:18", Lives(game));
        var jace = Put(game, "Jace Beleren", P1);
        Set(game, jace, 1);
        Hit(game, it, jace, 3);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Toralfs_Hammer_strengthens_a_legend_and_is_thrown_back_to_hand()
    {
        var game = Start("P1|Hero");
        var (hero, page) = (Put(game, Legend("Hero"), P0), Mine(game));
        var it = Way(game, "Toralf, God of Fury // Toralf's Hammer", "{1}{R}", "back");
        Buy(game, it, "{1}{R}", "equip");
        Assert.Equal("5/2 2/2", PTs(game, hero, page));
        Pay(game, hero, "{1}{R}{T}");
        Assert.Equal((17, Zone.Hand, "2/2"), (Life(game, P1), In(game, it), PT(game, hero)));
        Assert.Equal("2/2", (Wear(game, Named("Toralf, God of Fury // Toralf's Hammer") with { }, page), PT(game, page)).Item2);
    }

    // ---- Abilities given to others ----

    [Fact]
    public void Darkheart_Sliver_lets_every_sliver_be_sacrificed_for_its_controllers_life()
    {
        var game = Start();
        var it = Play(game, "Darkheart Sliver", "{B}{G}");
        var (theirs, bear) = (Foe(game, type: "Sliver"), Mine(game));
        Assert.Empty(Abilities(game, bear));
        Pay(game, theirs, by: P1);
        Assert.Equal((Zone.Graveyard, "20:23"), (In(game, theirs), Lives(game)));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "23:23"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Tribal_Golem_has_what_each_tribe_gives()
    {
        var game = Start();
        var it = Play(game, "Tribal Golem", "{6}");
        foreach (var type in new[] { "Beast", "Goblin", "Soldier", "Wizard", "Zombie" }) Foe(game, type: type);
        string Now() => All(game, it, "Trample", "Haste", "FirstStrike", "Flying") + (Offered(game, it, "{B}") ? " regenerates" : "");
        Assert.Equal("", Now());
        List<string> seen = [];
        foreach (var type in new[] { "Beast", "Goblin", "Soldier", "Wizard", "Zombie" })
        {
            var helper = Mine(game, type: type);
            seen.Add(Now().Trim());
            game.Emit(new ObjectCeased(helper));
        }
        Assert.Equal("Trample|Haste|FirstStrike|Flying|regenerates", string.Join("|", seen));
        Mine(game, type: "Zombie");
        Pay(game, it, "{B}");
        game.Destroy(it);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Serra Angel")]
    [InlineData("Divination")]
    public void Etrata_Deadly_Fugitive_cloaks_their_top_card_and_turns_it_up_or_casts_it(string card)
    {
        var game = Start();
        var it = Play(game, "Etrata, Deadly Fugitive", "{1}{U}{B}");
        Assert.Equal(("1/4", true), (PT(game, it), Has(game, it, "Deathtouch")));
        var top = Top(game, card, P1);
        var thug = Mine(game);
        Fight(game, [thug]);
        Assert.Equal(Zone.Library, In(game, top));
        Combat(game, Step.Main2, []);
        Fight(game, [it]);
        var hidden = game.State.Object(top);
        Assert.Equal((Zone.Battlefield, true, P0, "2/2 Colorless Creature", true), (hidden.Zone, hidden.FaceDown, hidden.Controller, Looks(game, top), Has(game, top, "Ward")));
        Pay(game, top, "{2}{U}{B}");
        if (card == "Serra Angel")
            Assert.Equal((Zone.Battlefield, false, P0, "4/4"), (In(game, top), game.State.Object(top).FaceDown, game.State.Object(top).Controller, PT(game, top)));
        else
            Assert.Equal((Zone.Graveyard, 2, 0, false), (In(game, top), Hand(game), Hand(game, P1), game.State.Object(top).FaceDown));
    }

    [Fact]
    public void Etrata_Deadly_Fugitive_cloaks_for_another_assassin_of_yours()
    {
        var game = Start();
        Put(game, "Etrata, Deadly Fugitive");
        var (killer, top) = (Mine(game, type: "Assassin"), Top(game, "Divination", P1));
        Say(game, "cast", "no");
        Fight(game, [killer]);
        Assert.Equal(Zone.Battlefield, In(game, top));
        Pay(game, top, "{2}{U}{B}");
        Assert.Equal((Zone.Exile, 0), (In(game, top), Hand(game)));
    }

    [Fact]
    public void Riftstone_Portal_gives_your_lands_green_and_white_from_the_graveyard()
    {
        var game = Start();
        var it = PlayLand(game, "Riftstone Portal");
        var (mine, theirs) = (Put(game, "Island"), Put(game, "Mountain", P1));
        Assert.Equal(("C", "U"), (TapsFor(game, it), TapsFor(game, mine)));
        Dies(game, it);
        Assert.Equal(("GUW", "R"), (TapsFor(game, mine), TapsFor(game, theirs)));
        Assert.Equal("W", Taps(game, mine, Color.White));
    }

    [Fact]
    public void Brightcap_Badger_makes_mana_of_fungus_and_saprolings()
    {
        var game = Start();
        var it = Way(game, "Brightcap Badger // Fungus Frolic", "{2}{G}", "back");
        Assert.Equal(("1/1 Green Creature Saproling, 1/1 Green Creature Saproling", Zone.Exile), (Made(game), In(game, it)));
        As(game, it, "{3}{G}");
        Begin(game, Step.End);
        Assert.Equal(3, On(game, "Saproling"));
        Rested(game);
        var (fungus, theirs) = (Mine(game, type: "Fungus"), Foe(game, type: "Saproling"));
        Assert.Equal(("G", "G", "", ""), (TapsFor(game, Tokens(game)[0].Id), TapsFor(game, fungus), TapsFor(game, it), TapsFor(game, theirs)));
        Assert.Equal(("3/4", "G"), (PT(game, it), Taps(game, fungus)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Inga_and_Esika_make_mana_for_creature_spells_and_draw_for_three_of_it(int creatures, int drawn)
    {
        var game = Start();
        var it = Play(game, "Inga and Esika", "{2}{G}{U}");
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game));
        Assert.Equal(("Vigilance", "Vigilance", ""), (All(game, it, "Vigilance"), All(game, one, "Vigilance"), All(game, foe, "Vigilance")));
        var (beast, axe) = (Held(game, Creature("Beast", cost: "{U}{R}{G}")), Held(game, "Divination"));
        Pool(game, "");
        Assert.Equal((true, false), (Affords(game, beast), Affords(game, axe)));
        if (creatures == 2)
        {
            game.Emit(new Tapped(two));
            Assert.False(Affords(game, beast));
            Put(game, "Island");
        }
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == beast), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 1 + drawn, "TTT"), (In(game, beast), Hand(game), Turned(game, it, one, two)));
    }

    [Fact]
    public void Natures_Embrace_strengthens_a_creature_and_makes_a_land_give_two()
    {
        var game = Start("Mine");
        var mine = Mine(game);
        Play(game, "Nature's Embrace", "{2}{G}");
        Assert.Equal(("4/4", ""), (PT(game, mine), TapsFor(game, mine)));
        var (land, arbor) = (Put(game, "Island"), Put(game, "Dryad Arbor"));
        Wear(game, "Nature's Embrace", land);
        Wear(game, "Nature's Embrace", arbor);
        Assert.Equal(("BGRUW", "RR", "3/3", "WW"), (TapsFor(game, land), Taps(game, land, Color.Red), PT(game, arbor), Taps(game, arbor, Color.White)));
    }

    [Fact]
    public void Mul_Daya_Channelers_follow_the_top_card_of_the_library()
    {
        var game = Start();
        Top(game, "Shock");
        var it = Play(game, "Mul Daya Channelers", "{1}{G}{G}");
        Assert.Equal(("2/2", ""), (PT(game, it), TapsFor(game, it)));
        var top = Top(game, Bear);
        Settle(game);
        Assert.Equal(("5/5", "", true), (PT(game, it), TapsFor(game, it), Sees(game, top, P1)));
        Top(game, "Island");
        Assert.Equal(("2/2", "BGRUW", "BB"), (PT(game, it), TapsFor(game, it), Taps(game, it, Color.Black)));
        Top(game, "Dryad Arbor");
        Assert.Equal(("5/5", "BGRUW"), (PT(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Tazri_Stalwart_Survivor_draws_mana_from_creatures_with_abilities()
    {
        var game = Start();
        var it = Play(game, "Tazri, Stalwart Survivor", "{2}{W}");
        var all = new[] { it, Put(game, "Prodigal Sorcerer"), Put(game, "Street Wraith"), Mine(game), Mine(game, name: "Pale", cost: "{W}"), Put(game, "Llanowar Elves"), Put(game, "Prodigal Sorcerer", P1) };
        var (knight, shifter, bones) = (Put(game, "Order of Leitbur"), Put(game, "Morphling"), Put(game, "Drudge Skeletons"));
        foreach (var id in new[] { knight, shifter, bones }) game.Emit(new Tapped(id));
        // What each of them alone pays for: an ability of a white, a blue and a black creature.
        string Paid(ObjectId by)
        {
            foreach (var id in all) game.Emit(new Tapped(id));
            game.Emit(new Untapped(by));
            Pool(game, "");
            return (AffordsAbility(game, knight, "first strike") ? "W" : "") + (AffordsAbility(game, shifter, "flying") ? "U" : "") + (AffordsAbility(game, bones, "regenerate") ? "B" : "");
        }
        Assert.Equal("W,U,B,,,,", string.Join(",", all.Select(Paid)));
        Paid(it);
        Assert.Equal((false, false), (AffordsAbility(game, Put(game, "Chromatic Star")), Affords(game, Held(game, Creature("Soldier", cost: "{W}")))));
        Assert.True(AffordsAbility(game, knight, "first strike"));
        Buy(game, knight, "", "first strike");
        Assert.Equal(("T", true), (Turned(game, it), Has(game, knight, "FirstStrike")));
    }

    [Fact]
    public void Tazri_Stalwart_Survivor_mills_five_and_takes_the_creatures_with_abilities()
    {
        var game = Start();
        var it = Put(game, "Tazri, Stalwart Survivor");
        foreach (var name in new[] { "Forest", "Street Wraith", "Llanowar Elves", "Prodigal Sorcerer", "Soul Warden", "Chromatic Star" }) Top(game, name);
        Pay(game, it, "{W}{U}{B}{R}{G}{T}", "mill");
        Assert.Equal(("Prodigal Sorcerer,Street Wraith", "Chromatic Star,Llanowar Elves,Soul Warden", 41), (HandOf(game), GraveOf(game), Library(game)));
    }

    [Theory]
    [InlineData("Shock", 0)]
    [InlineData("Lava Axe", 1)]
    public void Dementia_Sliver_has_slivers_name_a_card_to_discard(string named, int left)
    {
        var game = Start();
        var it = Play(game, "Dementia Sliver", "{3}{U}{B}");
        var (theirs, bear) = (Foe(game, type: "Sliver"), Mine(game));
        Held(game, "Shock", P1);
        Held(game, "Shock");
        foreach (var who in new[] { P0, P1 }) Say(game, "name", named, who);
        Assert.Equal((0, 0), (Abilities(game, bear).Count, Abilities(game, theirs, P1).Count));
        Pay(game, it, "{T}");
        Assert.Equal((left, 1), (Hand(game, P1), Hand(game)));
        Turn(game, P1);
        Assert.Empty(Abilities(game, it));
        Pay(game, theirs, "{T}", by: P1);
        Assert.Equal((left, left), (Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Lilianas_Talent_raises_the_dead_of_all_graveyards_and_avenges_its_planeswalker()
    {
        var game = Start("Jace Beleren");
        var (jace, foe) = (Put(game, "Jace Beleren"), Foe(game));
        var it = Play(game, "Liliana's Talent", "{B}{B}");
        Assert.Equal(jace, game.State.Object(it).AttachedTo);
        Hit(game, foe, jace, 1);
        Assert.Equal((Zone.Graveyard, 2), (In(game, foe), Loyalty(game, jace)));
        var (mine, rock) = (Grave(game, Creature("Mine")), Grave(game, Thing("Rock", "{1}", "Artifact"), P1));
        Set(game, jace, 9);
        Loyally(game, jace, -8);
        Assert.Equal(("Battlefield,Battlefield,Graveyard", P0, P0), (Zones(game, mine, foe, rock), game.State.Object(mine).Controller, game.State.Object(foe).Controller));
    }

    [Fact]
    public void Kiora_of_Salt_and_Sand_gives_planeswalkers_a_leviathan_and_frees_an_attacker()
    {
        var game = Start("Mine");
        var it = Play(game, "Kiora of Salt and Sand", "{1}{G}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        var (jace, theirs) = (Put(game, "Jace Beleren"), Put(game, "Jace Beleren", P1));
        Declare(game, mine);
        Assert.Equal(("T", "Foe"), (Turned(game, mine), Blocks(game, (foe, mine))));
        Turn(game, P1);
        Set(game, theirs, 12);
        Assert.False(Loyal(game, theirs, -8, P1));
        Turn(game, P0);
        Set(game, jace, 9);
        Loyally(game, jace, -8);
        Assert.Equal("8/8 Blue Creature Leviathan", Made(game));
        Assert.Equal((true, "2/4"), (Has(game, Tokens(game)[0].Id, "Hexproof"), PT(game, it)));
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.Equal(("U", ""), (Turned(game, mine), Blocks(game, (foe, mine))));
    }

    [Fact]
    public void Avatar_of_Burgeoning_Echoes_empowers_a_Jace_token_and_gives_planeswalkers_counters_for_lands()
    {
        var game = Start("Mine");
        var jace = Put(game, "Jace Beleren");
        var it = Play(game, "Avatar of Burgeoning Echoes", "{G}{U}");
        var mine = Mine(game);
        PlayLand(game, "Forest");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Blue Planeswalker Jace", 2, 3, "2/3"), (Looks(game, token), Loyalty(game, token), Loyalty(game, jace), PT(game, it)));
        Come(game, "Forest");
        Come(game, "Forest", P1);
        Assert.Equal((1, 4), (Tokens(game).Count, Loyalty(game, token)));
        Set(game, token, 11);
        Loyally(game, token, -10);
        Assert.Equal((1, 2, 0), (Loyalty(game, token), Counters(game, mine), Counters(game, it)));
        Turn(game, P0);
        Set(game, token, 4);
        Loyally(game, token, -3);
        Assert.Equal(1, Hand(game));
        Turn(game, P0);
        Loyally(game, token, -1);
        Assert.Equal((0, 1), (Tokens(game).Count, Times(game, "surveil")));
    }

    [Fact]
    public void Cloudsteel_Kirin_keeps_its_wearers_player_from_losing()
    {
        var game = Start("Mine");
        var it = Play(game, "Cloudsteel Kirin", "{2}{W}");
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Flying")));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{5}");
        Pay(game, it, "{5}");
        Assert.Equal((mine, false, true), (game.State.Object(it).AttachedTo, Now(game, it).IsCreature, Has(game, mine, "Flying")));
        Gain(game, -25);
        Assert.Equal((-5, false, false), (Life(game), Lost(game, P0), game.State.Over));
        Put(game, "Felidar Sovereign", P1);
        Gain(game, 30, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        game.Emit(new ObjectCeased(mine));
        Settle(game);
        Assert.True(Lost(game, P0));
    }

    [Fact]
    public void Rune_of_Might_strengthens_a_creature_or_the_wearer_of_an_equipment()
    {
        var game = Start("Mine");
        var mine = Mine(game);
        Play(game, "Rune of Might", "{1}{G}");
        Assert.Equal(("3/3", true, 1), (PT(game, mine), Has(game, mine, "Trample"), Hand(game)));
        var other = Mine(game, name: "Other");
        var sword = Wear(game, "Short Sword", other);
        Wear(game, "Rune of Might", sword);
        Assert.Equal(("4/4", true, false), (PT(game, other), Has(game, other, "Trample"), Now(game, sword).IsCreature));
        game.Emit(new Attached(sword, null));
        Assert.Equal(("2/2", false), (PT(game, other), Has(game, other, "Trample")));
    }

    [Theory]
    [InlineData("Shock", 1, "3/3")]
    [InlineData("Forest", 0, "2/2")]
    public void Security_Bypass_slips_a_lone_attacker_by_and_connives(string top, int counters, string size)
    {
        var game = Start("Mine");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, 0, 9));
        Play(game, "Security Bypass", "{1}{U}");
        Assert.True(Stops2(game, foe, mine, other));
        Assert.False(Stops(game, foe, mine));
        Top(game, top);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((18, top, 0, counters, size), (Life(game, P1), GraveOf(game), Hand(game), Counters(game, mine), PT(game, mine)));
    }

    /// <summary>Whether this creature can block that one while another attacks too.</summary>
    static bool Stops2(Game game, ObjectId blocker, ObjectId attacker, ObjectId beside)
    {
        Declare(game, attacker, beside);
        var stops = Blocks(game, (blocker, attacker)) != "";
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        game.Emit(new Untapped(beside));
        Go(game, Step.Main2);
        return stops;
    }

    [Fact]
    public void Grothama_All_Devouring_is_fought_by_attackers_and_pays_in_cards()
    {
        var game = Start();
        var it = Play(game, "Grothama, All-Devouring", "{3}{G}{G}");
        Assert.Equal("10/8", PT(game, it));
        var (mine, foe, shy) = (Mine(game, 2, 12), Foe(game, 5, 5), Foe(game, 3, 3, "Shy"));
        Turn(game, P1);
        Of(game, P1).Picks["fight"] = "no";
        Declare(game, shy);
        Assert.Equal((0, Zone.Battlefield), (Damage(game, it), In(game, shy)));
        game.Emit(new CombatEnded());
        Of(game, P1).Picks.Clear();
        Declare(game, foe);
        Assert.Equal((5, Zone.Graveyard), (Damage(game, it), In(game, foe)));
        game.Emit(new CombatEnded());
        Hit(game, mine, it, 2);
        Dies(game, it);
        Assert.Equal((2, 5), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Endless_Whispers_hands_the_dead_to_the_other_player()
    {
        var game = Start();
        Play(game, "Endless Whispers", "{2}{B}{B}");
        var (mine, foe, gone) = (Mine(game), Foe(game), Mine(game, name: "Gone"));
        foreach (var id in new[] { mine, foe, gone }) Dies(game, id);
        game.MoveToZone(gone, Zone.Hand);
        Assert.Equal("Graveyard,Graveyard,Hand", Zones(game, mine, foe, gone));
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield,Hand", P1, P0), (Zones(game, mine, foe, gone), game.State.Object(mine).Controller, game.State.Object(foe).Controller));
    }

    [Fact]
    public void Lavabelly_Sliver_burns_for_each_sliver_of_yours_that_enters()
    {
        var game = Start("P1");
        var it = Play(game, "Lavabelly Sliver", "{1}{R}{W}");
        Assert.Equal(("2/2", "21:19"), (PT(game, it), Lives(game)));
        Cast(game, Creature("Mate", type: "Sliver"));
        Assert.Equal("22:18", Lives(game));
        Cast(game, Bear);
        Come(game, Creature("Rival", type: "Sliver"), P1);
        Assert.Equal("22:18", Lives(game));
        var jace = Put(game, "Jace Beleren", P1);
        Say(game, "target", "Jace Beleren");
        Cast(game, Creature("Mate", type: "Sliver"));
        Assert.Equal(("23:18", 2), (Lives(game), Loyalty(game, jace)));
    }

    [Fact]
    public void Well_Rested_rewards_untapping_once_each_turn()
    {
        var game = Start("Mine");
        var mine = Mine(game);
        Play(game, "Well Rested", "{1}{G}");
        game.Tap(mine);
        Turn(game, P1, Step.Untap);
        Assert.Equal((0, "20:20"), (Counters(game, mine), Lives(game)));
        Turn(game, P0, Step.Untap);
        Assert.Equal((2, "22:20", 1, "4/4"), (Counters(game, mine), Lives(game), Hand(game), PT(game, mine)));
        game.Tap(mine);
        game.Untap(mine);
        Settle(game);
        Assert.Equal((2, "22:20", 1), (Counters(game, mine), Lives(game), Hand(game)));
        Turn(game, P1);
        game.Tap(mine);
        game.Untap(mine);
        Settle(game);
        Assert.Equal((4, "24:20", 2), (Counters(game, mine), Lives(game), Hand(game)));
    }

    [Fact]
    public void Bio_Asset_Allocator_drains_for_each_artifact_creature_that_attacks()
    {
        var game = Start();
        var it = Play(game, "Bio-Asset Allocator", "{3}{B}{B}");
        var (robot, bear) = (Put(game, Robot("Robot"), P0), Mine(game));
        Assert.Equal(("3/4", "Mine"), (PT(game, it), Declare(game, bear)));
        Assert.Equal("20:20", Lives(game));
        game.Emit(new CombatEnded());
        Declare(game, it, robot);
        Assert.Equal("22:18", Lives(game));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Declare(game, Put(game, Robot("Theirs"), P1));
        Assert.Equal("22:18", Lives(game));
    }

    [Fact]
    public void Dionus_Elvish_Archdruid_untaps_elves_once_in_each_of_your_turns()
    {
        var game = Start();
        var it = Play(game, "Dionus, Elvish Archdruid", "{3}{G}");
        var (elf, bear) = (Mine(game, type: "Elf"), Mine(game, name: "Bear"));
        foreach (var id in new[] { it, elf, bear }) game.Tap(id);
        Settle(game);
        Assert.Equal(("UUT", "4/4 3/3 2/2"), (Turned(game, it, elf, bear), PTs(game, it, elf, bear)));
        game.Tap(elf);
        Settle(game);
        Assert.Equal(("T", 1), (Turned(game, elf), Counters(game, elf)));
        game.Untap(elf);
        Turn(game, P1);
        game.Tap(elf);
        Settle(game);
        Assert.Equal(("T", 1), (Turned(game, elf), Counters(game, elf)));
        Turn(game, P0, Step.Untap);
        game.Tap(elf);
        Settle(game);
        Assert.Equal(("U", 2), (Turned(game, elf), Counters(game, elf)));
    }

    [Fact]
    public void The_Master_Multiplied_keeps_legendary_tokens_beside_their_original()
    {
        var game = Start();
        var it = Play(game, "The Master, Multiplied", "{4}{B}{R}");
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Myriad")));
        Put(game, Legend("Hero"), P0);
        foreach (var who in new[] { P0, P0, P1, P1 }) game.CreateCopyToken(Legend("Hero"), who);
        Settle(game);
        Assert.Equal((3, 1), (On(game, "Hero"), On(game, "Hero", P1)));
        Put(game, Legend("Hero"), P0);
        Settle(game);
        Assert.Equal((3, 2), (On(game, "Hero"), Tokens(game).Count));
        game.Emit(new ObjectCeased(it));
        Settle(game);
        Assert.Equal(1, On(game, "Hero"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Master_Multiplied_saves_creature_tokens_from_your_own_triggers(bool master)
    {
        var game = Start("Pest|Victim");
        if (master) Put(game, "The Master, Multiplied");
        Put(game, "Flameshadow Conjuring");
        var token = game.CreateCopyToken(Creature("Pest"), P0);
        Mana(game);
        Cast(game, Creature("Victim"));
        Assert.Equal(2, On(game, "Victim"));
        Cast(game, "Fleshbag Marauder");
        Assert.Equal(master ? 1 : 0, On(game, "Pest"));
        var copies = Tokens(game).Count(x => x.Card.Name == "Victim");
        Begin(game, Step.End);
        Assert.Equal(master ? copies : 0, Tokens(game).Count(x => x.Card.Name == "Victim"));
        Assert.Equal(1, copies);
    }

    [Fact]
    public void Alpine_Moon_makes_their_named_lands_give_any_color_and_nothing_else()
    {
        var game = Start();
        Say(game, "name", "Tropical Island");
        var (mine, theirs, other) = (Put(game, "Tropical Island"), Put(game, "Tropical Island", P1), Put(game, "Ancient Tomb", P1));
        Play(game, "Alpine Moon", "{R}");
        Assert.Equal(("Colorless Land", "BGRUW"), (Looks(game, theirs), TapsFor(game, theirs)));
        Assert.Equal(("Colorless Land Forest Island", "GU", "C"), (Looks(game, mine), TapsFor(game, mine), TapsFor(game, other)));
        Assert.Equal("R", Taps(game, theirs, Color.Red));
    }

    // ---- Mana for some things only, and what may be cast or done ----

    /// <summary>With an empty pool, and so from what may be tapped: whether this card could be cast.</summary>
    static bool Tapping(Game game, ObjectId card)
    {
        Pool(game, "");
        return Affords(game, card);
    }

    static bool TappingFor(Game game, ObjectId source, string text = "")
    {
        Pool(game, "");
        return AffordsAbility(game, source, text);
    }

    [Fact]
    public void Eldrazi_Temple_gives_two_for_colorless_Eldrazi_alone()
    {
        var game = Start();
        var it = PlayLand(game, "Eldrazi Temple");
        Assert.Equal("C", TapsFor(game, it));
        var mimic = Held(game, "Eldrazi Mimic");
        Assert.Equal((true, false), (Tapping(game, mimic), Tapping(game, Held(game, Thing("Rock", "{2}", "Artifact")))));
        var flail = Put(game, "Conqueror's Flail");
        Mine(game);
        Assert.False(TappingFor(game, flail, "equip"));
        Put(game, "Forest");
        Assert.Equal((false, true), (Tapping(game, Held(game, Creature("Green", type: "Eldrazi", cost: "{2}{G}"))), Tapping(game, Held(game, Thing("Rock", "{2}", "Artifact")))));
        Assert.True(TappingFor(game, Put(game, "Eldrazi Displacer")));
        game.Emit(new Tapped(Id(game, "Forest")));
        Pool(game, "");
        As(game, mimic, "");
        Assert.Equal((Zone.Battlefield, true), (In(game, mimic), Tapped(game, it)));
    }

    /// <summary>The permanent or card with this name, one on the battlefield first.</summary>
    static ObjectId Id(Game game, string name) => game.State.All.Where(x => x.Card.Name.Split(" // ")[0] == name).OrderBy(x => x.Zone == Zone.Battlefield ? 0 : x.Zone == Zone.Library ? 2 : 1).First().Id;

    [Fact]
    public void Throne_of_Eldraine_pays_for_monocolored_spells_of_its_color_and_draws_for_that_color()
    {
        var game = Start(new Do(says: "Green"));
        var it = Play(game, "Throne of Eldraine", "{5}");
        Put(game, "Mountain");
        Assert.Equal((true, false, false, false), (Tapping(game, Held(game, Creature("Green", cost: "{2}{G}{G}"))), Tapping(game, Held(game, Creature("Gold", cost: "{2}{R}{G}"))),
            Tapping(game, Held(game, Creature("Red", cost: "{1}{R}"))), Tapping(game, Held(game, Thing("Rock", "{2}", "Artifact")))));
        game.Emit(new Tapped(Id(game, "Mountain")));
        Assert.Equal((false, false), (Offered(game, it, "{3}", "draw"), Offered(game, it, "{G}{G}{R}", "draw")));
        var held = Hand(game);
        Buy(game, it, "{G}{G}{G}", "draw");
        Assert.Equal((held + 2, true), (Hand(game), Tapped(game, it)));
    }

    [Fact]
    public void Shang_Chi_lets_new_creatures_act_and_makes_mana_for_creatures_abilities()
    {
        var game = Start("P1");
        var it = Play(game, "Shang-Chi, Master of Kung Fu", "{1}{G}");
        Assert.Equal("2/2", PT(game, it));
        var knight = Put(game, "Order of Leitbur");
        Assert.Equal((true, false), (TappingFor(game, knight, "+1/+0"), Tapping(game, Held(game, Creature("Pale", cost: "{W}{W}")))));
        var flail = Put(game, "Conqueror's Flail");
        Assert.False(TappingFor(game, flail, "equip"));
        Pool(game, "");
        Buy(game, knight, "", "+1/+0");
        Assert.Equal(("3/1", true), (PT(game, knight), Tapped(game, it)));
        var pinger = Cast(game, "Prodigal Sorcerer");
        Assert.Single(Abilities(game, pinger));
        game.Emit(new ObjectCeased(it));
        Assert.Empty(Abilities(game, pinger));
    }

    [Fact]
    public void Kotis_Sibsig_Champion_casts_a_creature_from_the_graveyard_once_each_of_your_turns()
    {
        var game = Start();
        var it = Play(game, "Kotis, Sibsig Champion", "{B}{G}{U}");
        var (ghoul, second) = (Grave(game, Creature("Ghoul")), Grave(game, Creature("Second")));
        Grave(game, "Shock");
        Assert.False(For(game, ghoul, "{1}{G}"));
        var last = Grave(game, "Shock");
        Say(game, "exile", "Shock|Second");
        Costs(game, ghoul, "{1}{G}");
        As(game, ghoul, "{1}{G}");
        Assert.Equal((Zone.Battlefield, Zone.Exile, Zone.Exile, 2, "5/5"), (In(game, ghoul), In(game, second), In(game, last), Counters(game, it), PT(game, it)));
        var third = Grave(game, Creature("Third") with { Keywords = ["Flash"] });
        for (var i = 0; i < 3; i++) Grave(game, "Shock");
        Assert.False(For(game, third, "{1}{G}"));
        Turn(game, P1);
        Assert.False(For(game, third, "{1}{G}"));
        Turn(game, P0);
        Assert.True(For(game, third, "{1}{G}"));
        game.MoveToZone(third, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(4, Counters(game, it));
        Cast(game, Bear);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Lurrus_of_the_Dream_Den_casts_a_cheap_permanent_from_the_graveyard_once_each_of_your_turns()
    {
        var game = Start();
        var it = Play(game, "Lurrus of the Dream-Den", "{1}{W}{B}");
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Lifelink")));
        var (rock, bear, big, shock, land, one) = (Grave(game, Thing("Rock", "{2}", "Artifact")), Grave(game, Bear), Grave(game, Creature("Big", cost: "{2}{G}")), Grave(game, "Shock"), Grave(game, "Forest"), Grave(game, "Endless One"));
        Assert.Equal((true, false, false, false), (For(game, bear, "{1}{G}"), For(game, big, "{2}{G}"), For(game, shock, "{R}"), Playable(game, land)));
        Assert.Equal(2, Ways(game, one, "{5}")[0].MaxX);
        As(game, rock, "{2}");
        Assert.Equal((Zone.Battlefield, false), (In(game, rock), For(game, bear, "{1}{G}")));
        Turn(game, P1);
        Assert.False(Playable(game, Grave(game, Creature("Quick") with { Keywords = ["Flash"] }), "{1}{G}"));
        Turn(game, P0);
        Assert.True(For(game, bear, "{1}{G}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Enkira_Hostile_Scavenger_must_be_blocked_while_equipped(bool equipped)
    {
        var game = Start();
        var it = Play(game, "Enkira, Hostile Scavenger", "{3}{B}{G}");
        Assert.Equal(("3/3", "2/2 Black Creature Zombie, 2/2 Black Creature Zombie"), (PT(game, it), Made(game)));
        Assert.All(Tokens(game), x => Assert.Equal("Walker", x.Card.Name));
        if (equipped) Wear(game, "Short Sword", it);
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal((equipped ? "Foe" : "", false), (Blocks(game), Has(game, it, "Indestructible")));
        Assert.Equal(equipped ? it : (ObjectId?)null, game.State.Object(foe).Blocking);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Enkira_Hostile_Scavenger_attacks_with_two_zombies_to_be_indestructible(int zombies, bool indestructible)
    {
        var game = Start();
        var it = Enter(game, "Enkira, Hostile Scavenger");
        Rested(game);
        Declare(game, [it, .. Tokens(game).Select(x => x.Id).Take(zombies), Mine(game)]);
        Assert.Equal(indestructible, Has(game, it, "Indestructible"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Revelation_shows_both_hands_and_is_alone_in_the_world()
    {
        var game = Start();
        var (mine, theirs, old) = (Held(game, Bear), Held(game, Bear, P1), Put(game, "Concordant Crossroads", P1));
        Assert.Equal((false, false), (Sees(game, mine, P1), Sees(game, theirs, P0)));
        var it = Play(game, "Revelation", "{G}");
        var late = Top(game, "Shock", P1);
        Draws(game, 1, P1);
        Assert.Equal((true, true, true), (Sees(game, mine, P1), Sees(game, theirs, P0), Sees(game, late, P0)));
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, it), In(game, old)));
    }

    [Fact]
    public void Solemnity_keeps_counters_from_players_and_permanents_but_planeswalkers()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var it = Play(game, "Solemnity", "{2}{W}");
        var (mine, elf, jace) = (Mine(game), Put(game, "Glistener Elf"), Put(game, "Jace Beleren"));
        As(game, "Battlegrowth", "{G}");
        Cast(game, "Attune with Aether");
        Fight(game, [elf]);
        Assert.Equal((0, 0, 0, 20), (Counters(game, mine), game.P0().Energy, game.P1().Poison, Life(game, P1)));
        Go(game, Step.Main2);
        var triskelion = Come(game, "Triskelion", P1);
        Assert.Equal((0, "1/1"), (Counters(game, triskelion), PT(game, triskelion)));
        Loyally(game, jace, 2);
        game.Emit(new ObjectCeased(it));
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(1, Counters(game, mine));
    }

    [Fact]
    public void Yasharn_Implacable_Earth_finds_lands_and_forbids_life_and_sacrifice_as_costs()
    {
        var game = Start(new Do("P1|Forest|Plains"), new Do("P0"));
        Top(game, "Plains");
        foreach (var who in new[] { P0, P1 })
        {
            Put(game, Creature("Fodder"), who);
            Put(game, "Zuran Orb", who);
            Put(game, "Forest", who);
            Put(game, "Griselbrand", who);
            game.Emit(new Tapped(Put(game, "Lotus Petal", who)));
        }
        var (rites, gut) = (Held(game, "Village Rites"), Held(game, "Gut Shot"));
        Assert.Equal((true, true), (For(game, rites, "{B}"), For(game, gut, "")));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Forest").ToList()) game.Emit(new Tapped(land.Id));
        var it = Play(game, "Yasharn, Implacable Earth", "{2}{G}{W}");
        Assert.Equal(("4/4", "Forest,Gut Shot,Plains,Village Rites"), (PT(game, it), HandOf(game)));
        Assert.Equal((false, false, true), (For(game, rites, "{B}"), For(game, gut, ""), For(game, gut, "{R}")));
        foreach (var petal in game.State.Battlefield.Where(x => x.Card.Name == "Lotus Petal").ToList()) game.Emit(new Untapped(petal.Id));
        foreach (var who in new[] { P0, P1 })
        {
            var (demon, orb) = (game.State.Battlefield.First(x => x.Card.Name == "Griselbrand" && x.Controller == who).Id, game.State.Battlefield.First(x => x.Card.Name == "Zuran Orb" && x.Controller == who).Id);
            Assert.Equal((0, 1), (Abilities(game, demon, who).Count, Abilities(game, orb, who).Count));
            Pool(game, "", who);
            Assert.False(Affords(game, Held(game, Creature("Cheap", cost: "{G}") with { Keywords = ["Flash"] }, who), who));
        }
        Say(game, "sacrifice", "Fodder", P1);
        As(game, "Diabolic Edict", "{1}{B}");
        Assert.Equal(0, On(game, "Fodder", P1));
    }

    [Fact]
    public void Stranglehold_keeps_opponents_from_searching()
    {
        var game = Start();
        Play(game, "Stranglehold", "{3}{R}");
        Cast(game, "Rampant Growth");
        Assert.Equal(1, On(game, "Forest"));
        Turn(game, P1);
        Cast(game, "Rampant Growth", P1);
        Assert.Equal((0, 40), (On(game, "Plains", P1), Library(game, P1)));
        Assert.Equal((1, 0), (game.Log.OfType<LibrarySearched>().Count(x => x.Player == P0), game.Log.OfType<LibrarySearched>().Count(x => x.Player == P1)));
    }

    [Theory]
    [InlineData(true, "0,1,0")]
    [InlineData(false, "0,1,1")]
    public void Stranglehold_skips_their_extra_turns(bool there, string turns)
    {
        var game = Start(new Do(), new Do("P1"));
        if (there) Put(game, "Stranglehold");
        Turn(game, P1);
        Cast(game, "Time Warp", P1);
        game.Run(game.State.Turn + 1);
        var taken = string.Join(",", game.Log.OfType<TurnBegan>().Select(x => x.Player.Value));
        Assert.Equal(turns, taken);
    }

    [Fact]
    public void Stranglehold_leaves_your_own_extra_turn()
    {
        var game = Start("P0");
        Put(game, "Stranglehold");
        Cast(game, "Time Warp");
        game.Run(game.State.Turn + 1);
        Assert.Equal("0,0", string.Join(",", game.Log.OfType<TurnBegan>().Select(x => x.Player.Value)));
    }

    // ---- Damage prevented ----

    [Fact]
    public void Bronze_Horse_is_safe_from_spells_that_target_it_beside_another_creature()
    {
        var game = Start("Bronze Horse");
        var it = Play(game, "Bronze Horse", "{7}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Trample")));
        Foe(game, 1, 9);
        As(game, "Shock", "{R}");
        Assert.Equal(2, Damage(game, it));
        Mine(game, 1, 9);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(2, Damage(game, it));
        Use(game, Put(game, "Prodigal Sorcerer"));
        Assert.Equal(3, Damage(game, it));
        As(game, "Pyroclasm", "{1}{R}");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Multiclass_Baldric_gives_by_class_and_shields_with_a_full_party()
    {
        var game = Start("Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Multiclass Baldric", "{1}");
        Buy(game, it, "{2}", "equip");
        string Given() => All(game, mine, "Lifelink", "Deathtouch", "Haste", "Flying");
        List<string> seen = [Given()];
        foreach (var type in new[] { "Cleric", "Rogue", "Warrior" })
        {
            Mine(game, type: type, name: type);
            seen.Add(Given());
        }
        Assert.Equal("|Lifelink|Lifelink,Deathtouch|Lifelink,Deathtouch,Haste", string.Join("|", seen));
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        var wizard = Mine(game, type: "Wizard", name: "Wizard");
        Hit(game, foe, mine, 5);
        Hit(game, foe, wizard, 1);
        Assert.Equal(("Lifelink,Deathtouch,Haste,Flying", 1, 1), (Given(), Damage(game, mine), Damage(game, wizard)));
    }

    [Fact]
    public void Sanwell_Avenger_Ace_is_safe_while_an_artifact_creature_attacks()
    {
        var game = Start();
        var it = Play(game, "Sanwell, Avenger Ace", "{1}{W}");
        var (robot, bear, foe) = (Put(game, Robot("Robot"), P0), Mine(game, 2, 9), Foe(game));
        Declare(game, robot);
        Hit(game, foe, it, 3);
        Hit(game, foe, bear, 1);
        Assert.Equal(("3/1", Zone.Battlefield, 1), (PT(game, it), In(game, it), Damage(game, bear)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(robot));
        Go(game, Step.Main2);
        Declare(game, bear);
        Hit(game, foe, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Robot", true)]
    [InlineData("Ox", false)]
    public void Sanwell_Avenger_Ace_casts_an_artifact_creature_from_the_top_six_as_it_taps(string wanted, bool cast)
    {
        var game = Start(wanted);
        var it = Put(game, "Sanwell, Avenger Ace");
        var (deep, robot, ox) = (Top(game, Creature("Deep")), Top(game, Robot("Robot")), Top(game, Creature("Ox", cost: "{2}")));
        if (wanted == "Ox") game.MoveToZone(robot, Zone.Graveyard);
        for (var i = 0; i < 4; i++) Top(game, "Shock");
        if (wanted == "Ox") Top(game, "Shock");
        for (var i = 0; i < 2; i++) Put(game, "Plains");
        Pool(game, "");
        game.Tap(it);
        Settle(game);
        Assert.Equal(cast ? "Battlefield" : "Graveyard", In(game, robot).ToString());
        Assert.Equal((Zone.Library, deep, cast ? 2 : 0), (In(game, ox), game.P0().Library[0], game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped)));
        Assert.Equal((0, "Ox"), (game.P0().Exile.Count, Names(game, game.P0().Library.TakeLast(cast ? 5 : 6)).Split(',').Single(x => x != "Shock")));
    }

    [Fact]
    public void Cyberman_Patrol_afflicts_with_every_artifact_creature()
    {
        var game = Start();
        var it = Play(game, "Cyberman Patrol", "{2}");
        var (robot, bear) = (Put(game, Robot("Robot"), P0), Mine(game));
        var foes = new[] { Foe(game, 0, 9, "A"), Foe(game, 0, 9, "B"), Foe(game, 0, 9, "C"), Foe(game, 0, 9, "D") };
        Declare(game, it, robot, bear);
        Assert.Equal(20, Life(game, P1));
        Blocks(game, (foes[0], it), (foes[3], it), (foes[1], robot), (foes[2], bear));
        Assert.Equal(("2/2", 14), (PT(game, it), Life(game, P1)));
    }

    [Fact]
    public void Hunters_Bow_shoots_as_it_enters_and_guards_its_wearer()
    {
        var game = Start(new Do("Mine|Foe"), new Do("Mine"));
        var (mine, foe) = (Mine(game, 3, 3), Foe(game, 1, 9));
        var it = Play(game, "Hunter's Bow", "{1}{G}");
        Assert.Equal((mine, 3, 0, true, true), (game.State.Object(it).AttachedTo, Damage(game, foe), Damage(game, mine), Has(game, mine, "Reach"), Has(game, mine, "Ward")));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Put(game, "Plains", P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        game.Emit(new Untapped(Id(game, "Plains")));
        Put(game, "Plains", P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        var other = Mine(game);
        Buy(game, it, "{1}", "equip");
        Assert.True(Has(game, other, "Reach"));
    }

    [Fact]
    public void Innkeepers_Talent_grows_wards_and_doubles()
    {
        var game = Start(new Do("Mine"), new Do("Mine|Plain"));
        var (mine, plain) = (Mine(game), Mine(game, name: "Plain"));
        var it = Play(game, "Innkeeper's Talent", "{1}{G}");
        Begin(game, Step.BeginCombat);
        Assert.Equal((1, false), (Counters(game, mine), Has(game, mine, "Ward")));
        Go(game, Step.Main2);
        Assert.False(Offered(game, it, "{3}{G}", "level 3"));
        Pay(game, it, "{G}", "level 2");
        var jace = Put(game, "Jace Beleren");
        Assert.Equal((true, false, true), (Has(game, mine, "Ward"), Has(game, plain, "Ward"), Has(game, jace, "Ward")));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        As(game, "Battlegrowth", "{G}");
        Assert.Equal(2, Counters(game, mine));
        Pay(game, it, "{3}{G}", "level 3");
        As(game, "Battlegrowth", "{G}");
        Cast(game, "Attune with Aether");
        Fight(game, [Put(game, "Glistener Elf")]);
        Assert.Equal((6, 4, 2), (Counters(game, mine), game.P0().Energy, game.P1().Poison));
        Say(game, "target", "Foe", P1);
        var foe = Foe(game);
        As(game, "Battlegrowth", "{G}", by: P1);
        Assert.Equal(1, Counters(game, foe));
    }

    [Fact]
    public void Cybermen_Squadron_gives_myriad_to_artifact_creatures_that_are_not_legendary()
    {
        var game = Start();
        var it = Play(game, "Cybermen Squadron", "{7}");
        var (robot, legend, bear, theirs) = (Put(game, Robot("Robot"), P0), Put(game, Robot("Chief") with { Supertypes = ["Legendary"] }, P0), Mine(game), Put(game, Robot("Theirs"), P1));
        Assert.Equal(("5/5", "True,True,False,False,False"), (PT(game, it), string.Join(",", new[] { it, robot, legend, bear, theirs }.Select(x => Has(game, x, "Myriad")))));
        Fight(game, [it, robot]);
        Assert.Equal((0, 13), (Tokens(game).Count, Life(game, P1)));
    }

    [Fact]
    public void Deification_shields_planeswalkers_of_its_type()
    {
        var game = Start(new Do(says: "Jace"), new Do());
        var it = Play(game, "Deification", "{1}{W}");
        var (jace, liliana, theirs) = (Put(game, "Jace Beleren"), Put(game, "Liliana of the Veil"), Put(game, "Jace Beleren", P1));
        Assert.Equal((true, false, false), (Has(game, jace, "Hexproof"), Has(game, liliana, "Hexproof"), Has(game, theirs, "Hexproof")));
        var (mine, foe) = (Mine(game), Foe(game));
        Hit(game, foe, jace, 2);
        Assert.Equal(1, Loyalty(game, jace));
        Hit(game, foe, jace, 9);
        Assert.Equal((Zone.Battlefield, 1), (In(game, jace), Loyalty(game, jace)));
        Hit(game, foe, liliana, 9);
        Assert.Equal(Zone.Graveyard, In(game, liliana));
        Set(game, jace, 3);
        Hit(game, foe, jace, 9);
        Assert.Equal(1, Loyalty(game, jace));
        Dies(game, mine);
        Hit(game, foe, jace, 1);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, jace), In(game, it)));
    }

    [Fact]
    public void Melira_Sylvok_Outcast_fends_off_poison_and_shrinking_and_takes_infect_away()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var it = Play(game, "Melira, Sylvok Outcast", "{1}{G}");
        var (mine, foe) = (Mine(game, 4, 4), Foe(game, 4, 4));
        var (elf, theirs) = (Put(game, "Glistener Elf"), Put(game, "Glistener Elf", P1));
        Assert.Equal(("2/2", true, false), (PT(game, it), Has(game, elf, "Infect"), Has(game, theirs, "Infect")));
        Hit(game, theirs, P0, 1);
        Hit(game, elf, P1, 1);
        Assert.Equal(("19:20", 0, 1), (Lives(game), game.P0().Poison, game.P1().Poison));
        Hit(game, theirs, mine, 1);
        Cast(game, "Skinrender");
        Turn(game, P1);
        Cast(game, "Skinrender", P1);
        Assert.Equal((0, 3, "4/4", "1/1"), (Counters(game, mine, "-1/-1"), Counters(game, foe, "-1/-1"), PT(game, mine), PT(game, foe)));
        game.Emit(new PoisonChanged(P0, 0));
        Put(game, Named("Phyrexian Vatmother"), P0);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(0, game.P0().Poison);
    }

    [Theory]
    [InlineData(true, Skip = "fault: assist is never asked about, so no other player pays, and \"if another player spent mana to cast it, you and that player each draw a card\" is not in the record")]
    [InlineData(false)]
    public void Yume_Chronicler_of_Valor_has_the_opponent_help_pay_and_both_draw(bool helps)
    {
        var game = Start();
        Play(game, "Yume, Chronicler of Valor", "{1}{W}");
        Turn(game, P1);
        Turn(game, P0);
        for (var i = 0; i < 2; i++) Put(game, "Plains", P1);
        if (!helps) Say(game, "pay", "no", P1);
        var ox = Held(game, Creature("Ox", cost: "{2}{G}"));
        if (!helps) Put(game, "Forest");
        if (!helps) Put(game, "Forest");
        Pool(game, "{G}");
        Assert.True(Affords(game, ox));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, helps ? 1 : 0, helps ? 1 : 0), (In(game, ox), Hand(game), Hand(game, P1)));
    }

    // ---- Keywords while something holds ----

    [Fact]
    public void Blast_Furnace_Hellkite_comes_for_an_artifact_and_doubles_the_strikes_of_attackers()
    {
        var game = Start();
        var rock = Stone(game, cost: "{3}");
        var it = Held(game, "Blast-Furnace Hellkite");
        Costs(game, it, "{7}{R}{R}");
        Turn(game, P1);
        Assert.False(For(game, it, "{7}{R}{R}"));
        Costs(game, it, "{4}{R}{R}", "as an offering");
        As(game, it, "{4}{R}{R}", "as an offering");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, "5/5", "Flying,DoubleStrike"), (In(game, it), In(game, rock), PT(game, it), All(game, it, "Flying", "DoubleStrike")));
        var foe = Foe(game);
        Declare(game, foe);
        Assert.False(Has(game, foe, "DoubleStrike"));
        Turn(game, P0);
        var (mine, idle) = (Mine(game), Mine(game));
        Declare(game, mine);
        Assert.Equal((true, false), (Has(game, mine, "DoubleStrike"), Has(game, idle, "DoubleStrike")));
        Blocks(game);
        Strike(game);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Blast_Furnace_Hellkite_is_offered_a_colored_artifact_for_its_colors()
    {
        var game = Start();
        Stone(game, cost: "{1}{R}{U}");
        var it = Held(game, "Blast-Furnace Hellkite");
        Costs(game, it, "{5}{R}", "as an offering");
    }

    [Fact]
    public void Bloodghast_hastens_against_ten_life_never_blocks_and_rises_with_lands()
    {
        var game = Start();
        Gain(game, -10);
        var it = Play(game, "Bloodghast", "{B}{B}");
        Assert.Equal(("2/1", false), (PT(game, it), Has(game, it, "Haste")));
        Gain(game, -9, P1);
        Assert.False(Has(game, it, "Haste"));
        Gain(game, -1, P1);
        Assert.True(Has(game, it, "Haste"));
        Dies(game, it);
        Come(game, "Forest", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        PlayLand(game, "Forest");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P1);
        Assert.False(Stops(game, it, Foe(game)));
    }

    [Fact]
    public void Erebos_Titan_is_indestructible_without_their_creatures_and_returns_for_a_discard()
    {
        var game = Start("Erebos's Titan|Trash");
        var it = Play(game, "Erebos's Titan", "{1}{B}{B}{B}");
        Mine(game);
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Indestructible")));
        game.Destroy(it);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Foe(game);
        Assert.False(Has(game, it, "Indestructible"));
        game.Destroy(it);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var (trash, corpse, mine, spell) = (Held(game, Thing("Trash", "{1}", "Artifact")), Grave(game, Creature("Corpse"), P1), Grave(game, Creature("Own")), Grave(game, "Shock", P1));
        game.MoveToZone(mine, Zone.Exile);
        game.MoveToZone(spell, Zone.Exile);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Hand), (In(game, it), In(game, trash)));
        game.MoveToZone(corpse, Zone.Exile);
        Settle(game);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, it), In(game, trash)));
    }

    [Theory]
    [InlineData("Serra Angel", "Flying")]
    [InlineData("Severed Legion", "Fear")]
    [InlineData("White Knight", "FirstStrike,Protection")]
    [InlineData("Boros Swiftblade", "DoubleStrike")]
    [InlineData("Raging Goblin", "Haste")]
    [InlineData("Bog Wraith", "Landwalk")]
    [InlineData("War Mammoth", "Trample")]
    [InlineData("Giant Spider", "")]
    public void Death_Mask_Duplicant_has_the_keywords_of_what_it_exiled(string card, string given)
    {
        var game = Start();
        var it = Play(game, "Death-Mask Duplicant", "{7}");
        var (dead, theirs) = (Grave(game, card == "War Mammoth" ? Body("War Mammoth", 3, 3, keywords: "Trample") : card == "Raging Goblin" ? Body(card, keywords: "Haste") : card == "Giant Spider" ? Body(card, keywords: "Reach") : Named(card)), Grave(game, "Serra Angel", P1));
        Assert.Equal("5/5", PT(game, it));
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, dead), In(game, theirs)));
        string Given() => string.Join(",", new[] { "Flying", "Fear", "FirstStrike", "DoubleStrike", "Haste", "Landwalk", "Protection", "Trample", "Vigilance", "Reach" }.Where(x => Now(game, it).Keywords.Any(k => k.StartsWith(x, StringComparison.OrdinalIgnoreCase) && k != "Protection" || x == "Landwalk" && k.EndsWith("walk", StringComparison.OrdinalIgnoreCase))));
        Assert.Equal(given, Given());
        game.MoveToZone(dead, Zone.Graveyard);
        Assert.Equal("", Given());
    }

    [Fact]
    public void Faithful_Pikemaster_strikes_first_on_your_turn()
    {
        var game = Start();
        var it = Play(game, "Faithful Pikemaster", "{3}{W}");
        Assert.Equal(("3/4", true, 2), (PT(game, it), Has(game, it, "FirstStrike"), game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count)));
        Turn(game, P1);
        Assert.False(Has(game, it, "FirstStrike"));
    }

    [Fact]
    public void Nadaar_Selfless_Paladin_ventures_and_leads_after_a_dungeon()
    {
        var game = Start("Nadaar, Selfless Paladin");
        var other = Mine(game);
        var it = Play(game, "Nadaar, Selfless Paladin", "{2}{W}");
        Assert.Equal(("3/3", true, 1, "2/2"), (PT(game, it), Has(game, it, "Vigilance"), game.Log.OfType<Ventured>().Count(), PT(game, other)));
        for (var i = 2; game.P0().DungeonsCompleted == 0 && i < 9; i++)
        {
            Assert.Equal("2/2", PT(game, other));
            Turn(game, P0);
            Declare(game, it);
            Assert.Equal(i, game.Log.OfType<Ventured>().Count());
        }
        Assert.Equal(("3/3", 2), (PT(game, other), Now(game, Foe(game)).Power));
        Assert.Equal(3 + Counters(game, it), Now(game, it).Power);
    }

    // ---- Creatures made greater ----

    [Fact]
    public void Angel_of_Jubilation_strengthens_nonblack_creatures_and_forbids_life_and_creatures_as_costs()
    {
        var game = Start();
        var it = Play(game, "Angel of Jubilation", "{1}{W}{W}{W}");
        var (green, black, foe) = (Mine(game), Mine(game, name: "Dark", cost: "{1}{B}"), Foe(game));
        Assert.Equal(("3/3 3/3 2/2 2/2", true), (PTs(game, it, green, black, foe), Has(game, it, "Flying")));
        foreach (var who in new[] { P0, P1 })
        {
            Assert.False(For(game, Held(game, "Village Rites", who), "{B}", by: who));
            Assert.Empty(Abilities(game, Put(game, "Griselbrand", who), who));
            Assert.False(For(game, Held(game, "Gut Shot", who), "", by: who));
            var husk = Put(game, "Nantuko Husk", who);
            Assert.Empty(Abilities(game, husk, who));
            var atog = Put(game, "Atog", who);
            Put(game, Robot("Robot"), who);
            Assert.Empty(Abilities(game, atog, who));
            Stone(game, who);
            Assert.Single(Abilities(game, atog, who));
        }
    }

    [Fact]
    public void Mirror_Box_lets_legends_stand_together_and_strengthens_those_with_one_name()
    {
        var game = Start();
        Play(game, "Mirror Box", "{3}");
        var (one, two, lone) = (Put(game, Legend("Hero"), P0), Put(game, Legend("Hero"), P0), Mine(game, name: "Lone"));
        Settle(game);
        Assert.Equal((2, "4/4 4/4 2/2"), (On(game, "Hero"), PTs(game, one, two, lone)));
        var token = game.CreateCopyToken(Creature("Lone"), P0);
        var foe = Foe(game, name: "Lone");
        Assert.Equal("3/3 2/2 2/2", PTs(game, lone, token, foe));
        var (third, theirs, twin) = (Mine(game, name: "Lone"), Put(game, Legend("Chief"), P1), Put(game, Legend("Chief"), P1));
        Assert.Equal("4/4 4/4 2/2", PTs(game, lone, third, theirs));
        Settle(game);
        Assert.Equal(1, On(game, "Chief", P1));
    }

    [Fact]
    public void Caged_Sun_strengthens_your_creatures_of_a_color_and_doubles_its_mana()
    {
        var game = Start(new Do(says: "Green"));
        Play(game, "Caged Sun", "{6}");
        Assert.Equal("3/3 2/2 2/2", PTs(game, Mine(game), Mine(game, name: "Red", cost: "{R}"), Foe(game)));
        Assert.Equal(("GG", "U", "GG", "G", "G"), (Taps(game, Put(game, "Forest")), Taps(game, Put(game, "Island")), Taps(game, Put(game, "Tropical Island"), Color.Green), Taps(game, Put(game, "Llanowar Elves")), Taps(game, Put(game, "Forest", P1))));
    }

    [Fact]
    public void Immerwolf_leads_wolves_and_werewolves_and_holds_them_in_shape()
    {
        var game = Start();
        var it = Play(game, "Immerwolf", "{1}{R}{G}");
        Assert.Equal("2/2 3/3 3/3 3/3 2/2 2/2", PTs(game, it, Mine(game, type: "Wolf"), Mine(game, type: "Werewolf"), Mine(game, type: "Wolf Werewolf"), Mine(game), Foe(game, type: "Wolf")));
        var (blue, green, robot) = (Foe(game, name: "Blue", cost: "{U}"), Foe(game, name: "Green"), Put(game, Robot("Robot"), P1));
        Assert.Equal((false, true, true), (Stops(game, blue, it), Stops(game, green, it), Stops(game, robot, it)));
        var smith = Put(game, "Village Messenger // Moonrise Intruder");
        string Face() => game.State.Object(smith).Card.Name.Split(" // ")[0];
        game.Transform(smith);
        Assert.Equal("Moonrise Intruder", Face());
        game.Transform(smith);
        Assert.Equal("Moonrise Intruder", Face());
        game.Emit(new ObjectCeased(it));
        game.Transform(smith);
        Assert.Equal("Village Messenger", Face());
    }

    [Fact]
    public void Auriok_Steelshaper_cheapens_equipping_and_leads_soldiers_and_knights_while_equipped()
    {
        var game = Start("Auriok Steelshaper");
        var it = Play(game, "Auriok Steelshaper", "{1}{W}");
        var (soldier, knight, bear, foe) = (Mine(game, type: "Soldier"), Mine(game, type: "Knight"), Mine(game), Foe(game, type: "Soldier"));
        var (flail, theirs) = (Put(game, "Conqueror's Flail"), Put(game, "Conqueror's Flail", P1));
        Assert.Equal("1/1 2/2 2/2 2/2 2/2", PTs(game, it, soldier, knight, bear, foe));
        Asks(game, flail, "{1}", "equip");
        var sword = Put(game, "Short Sword");
        Buy(game, sword, "", "equip");
        Assert.Equal("3/3 3/3 3/3 2/2 2/2", PTs(game, it, soldier, knight, bear, foe));
        Turn(game, P1);
        Asks(game, theirs, "{2}", "equip", P1);
    }

    [Fact]
    public void Infinite_Hourglass_strengthens_all_creatures_by_its_time_counters()
    {
        var game = Start();
        var it = Play(game, "Infinite Hourglass", "{4}");
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "time"));
        for (var i = 0; i < 2; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, "4/2 4/2"), (Counters(game, it, "time"), PTs(game, mine, foe)));
        Asks(game, it, "{3}", by: P1);
        Pay(game, it, "{3}");
        Assert.Equal((1, "3/2 3/2"), (Counters(game, it, "time"), PTs(game, mine, foe)));
        Go(game, Step.Main1);
        Assert.Equal((false, false), (Offered(game, it, "{3}"), Offered(game, it, "{3}", by: P1)));
    }

    [Fact]
    public void Conquerors_Flail_counts_colors_and_silences_opponents_on_your_turn()
    {
        var game = Start(new Do("Mine"), new Do("P0"));
        var it = Play(game, "Conqueror's Flail", "{2}");
        var (mine, shock) = (Mine(game), Held(game, "Shock", P1));
        Foe(game, cost: "{W}");
        Assert.True(For(game, shock, "{R}", by: P1));
        Buy(game, it, "{2}", "equip");
        Assert.Equal("3/3", PT(game, mine));
        Charm(game, cost: "{G}{U}{R}");
        Assert.Equal(("5/5", false), (PT(game, mine), For(game, shock, "{R}", by: P1)));
        Turn(game, P1);
        Assert.True(For(game, shock, "{R}", by: P1));
    }

    [Fact]
    public void Gauntlet_of_Power_strengthens_a_color_and_doubles_basic_lands_for_both()
    {
        var game = Start(new Do(says: "Green"));
        Play(game, "Gauntlet of Power", "{5}");
        Assert.Equal("3/3 2/2 3/3", PTs(game, Mine(game), Mine(game, name: "Red", cost: "{R}"), Foe(game)));
        Assert.Equal(("GG", "U", "G", "GG"), (Taps(game, Put(game, "Forest")), Taps(game, Put(game, "Island")), Taps(game, Put(game, "Tropical Island"), Color.Green), Taps(game, Put(game, "Snow-Covered Forest", P1))));
        Assert.Equal("G", InPool(game));
    }

    [Fact]
    public void Kondas_Banner_strengthens_what_shares_a_color_or_a_type_with_its_legend()
    {
        var game = Start("Hero");
        var (mine, hero) = (Mine(game), Put(game, Legend("Hero"), P0));
        var it = Play(game, "Konda's Banner", "{2}");
        var (elf, blue, other, foe) = (Mine(game, name: "Elf", type: "Elf"), Mine(game, name: "Blue", cost: "{U}"), Mine(game, name: "Other", type: "Elf", cost: "{U}"), Foe(game));
        Assert.Equal("2/2 2/2 2/2 2/2 2/2 2/2", PTs(game, hero, mine, elf, blue, other, foe));
        Say(game, "target", "Mine");
        if (Offered(game, it, "{2}", "equip"))
            Buy(game, it, "{2}", "equip");
        Assert.NotEqual(mine, game.State.Object(it).AttachedTo);
        game.Emit(new ObjectCeased(hero));
        if (Offered(game, it, "{2}", "equip"))
            Buy(game, it, "{2}", "equip");
        Assert.Null(game.State.Object(it).AttachedTo);
        hero = Put(game, Legend("Hero"), P0);
        Say(game, "target", "Hero");
        Buy(game, it, "{2}", "equip");
        Assert.Equal(hero, game.State.Object(it).AttachedTo);
        Assert.Equal("4/4 4/4 3/3 3/3 2/2 4/4", PTs(game, hero, mine, elf, blue, other, foe));
    }

    [Fact]
    public void Angel_of_Vitality_adds_to_life_gained_and_grows_at_twenty_five()
    {
        var game = Start();
        var it = Play(game, "Angel of Vitality", "{2}{W}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Gain(game, 3);
        Gain(game, 3, P1);
        Assert.Equal(("24:23", "2/2"), (Lives(game), PT(game, it)));
        Gain(game, 1);
        Assert.Equal(("26:23", "4/4"), (Lives(game), PT(game, it)));
        Gain(game, -1);
        Assert.Equal("4/4", PT(game, it));
        Gain(game, -1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Knight_of_Grace_grows_by_any_black_permanent_and_evades_black_spells()
    {
        var game = Start(new Do("Knight of Grace"), new Do());
        var it = Play(game, "Knight of Grace", "{1}{W}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "FirstStrike")));
        var foe = Foe(game, cost: "{B}");
        Assert.Equal("3/2", PT(game, it));
        Mine(game, cost: "{B}");
        Assert.Equal("3/2", PT(game, it));
        game.Emit(new ObjectCeased(foe));
        Assert.Equal("3/2", PT(game, it));
        Mine(game, name: "Plain");
        Assert.Equal((false, true, true), (Aimed(game, "Murder", it, P1), Aimed(game, "Shock", it, P1), Aimed(game, "Murder", it, P0)));
    }

    [Fact]
    public void Pride_of_the_Clouds_counts_the_other_fliers_and_forecasts_birds()
    {
        var game = Start();
        var it = Play(game, "Pride of the Clouds", "{W}{U}");
        Assert.Equal(("1/1", true), (PT(game, it), Has(game, it, "Flying")));
        Put(game, "Serra Angel");
        Put(game, "Serra Angel", P1);
        Mine(game);
        Assert.Equal("3/3", PT(game, it));
        var held = Held(game, "Pride of the Clouds");
        Assert.False(Offered(game, held, "{2}{W}{U}"));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Offered(game, held, "{2}{W}{U}"));
        Turn(game, P0, Step.Upkeep);
        Pay(game, held, "{2}{W}{U}");
        Assert.Equal(("1/1 White Blue Creature Bird", Zone.Hand, "4/4", true), (Made(game), In(game, held), PT(game, it), Has(game, Tokens(game)[0].Id, "Flying")));
        Assert.False(Offered(game, held, "{2}{W}{U}"));
    }

    [Fact]
    public void Desmond_Miles_counts_assassins_here_and_in_the_graveyard_and_surveils_his_damage()
    {
        var game = Start();
        var it = Play(game, "Desmond Miles", "{1}{B}");
        Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "Menace")));
        Mine(game, type: "Assassin");
        Grave(game, Creature("Dead", type: "Assassin"));
        Grave(game, Creature("Other"));
        Grave(game, Creature("Theirs", type: "Assassin"), P1);
        Foe(game, type: "Assassin");
        Assert.Equal("3/3", PT(game, it));
        Fight(game, [it]);
        Assert.Equal((17, 3), (Life(game, P1), game.Log.OfType<Scryed>().Where(x => x.Surveil).Sum(x => x.Top.Count + x.Bottom.Count)));
    }

    [Fact]
    public void Earthen_Ally_counts_the_colors_of_allies_and_bends_earth()
    {
        var game = Start("Island");
        var it = Play(game, "Earthen Ally", "{G}");
        Assert.Equal("1/2", PT(game, it));
        Mine(game, type: "Ally", cost: "{W}{U}{G}");
        Mine(game, cost: "{R}");
        Foe(game, type: "Ally", cost: "{B}");
        Assert.Equal("3/2", PT(game, it));
        var land = Put(game, "Island");
        game.Emit(new Tapped(land));
        Pay(game, it, "{2}{W}{U}{B}{R}{G}");
        Assert.Equal(("5/5 Colorless Creature Land Island", true, 5), (Looks(game, land), Has(game, land, "Haste"), Counters(game, land)));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land Island"), (In(game, land), Tapped(game, land), Looks(game, land)));
    }

    [Theory]
    [InlineData("{4}{G}{G}", 0)]
    [InlineData("{6}{G}{G}", 2)]
    public void Verdeloth_the_Ancient_brings_saprolings_for_x_and_strengthens_them(string mana, int saprolings)
    {
        var game = Start();
        var (tree, foe, bear) = (Mine(game, type: "Treefolk"), Foe(game, type: "Saproling"), Mine(game));
        var it = As(game, "Verdeloth the Ancient", mana);
        Assert.Equal(saprolings, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal("2/2 Green Creature Saproling", Looks(game, x.Id)));
        Assert.Equal("4/7 3/3 3/3 2/2", PTs(game, it, tree, foe, bear));
    }

    [Fact]
    public void Titanias_Song_makes_creatures_of_artifacts_until_the_end_of_the_turn_it_leaves()
    {
        var game = Start();
        var (ring, crypt, robot, blade, zero) = (Put(game, "Sol Ring"), Put(game, "Jayemdae Tome", P1), Put(game, Named("Triskelion"), P0), Put(game, "Short Sword"), Put(game, "Zuran Orb"));
        game.Emit(new Tapped(ring));
        var it = Play(game, "Titania's Song", "{3}{G}");
        Assert.Equal(("1/1 Colorless Artifact Creature", "4/4 Colorless Artifact Creature Book", "", 0), (Looks(game, ring), Looks(game, crypt), TapsFor(game, ring), Abilities(game, crypt, P1).Count));
        Assert.Equal((Zone.Graveyard, "1/1 Colorless Artifact Creature Equipment"), (In(game, zero), Looks(game, blade)));
        Assert.Single(Abilities(game, robot).DistinctBy(x => x.Text));
        Dies(game, it);
        Assert.Equal(("1/1 Colorless Artifact Creature", ""), (Looks(game, ring), TapsFor(game, ring)));
        Turn(game, P1);
        Assert.Equal(("Colorless Artifact", "C"), (Looks(game, ring), TapsFor(game, ring)));
    }

    // ---- What something else makes of a permanent ----

    [Fact]
    public void Honest_Work_makes_a_humble_merchant_of_their_creature()
    {
        var game = Start("Mine|Serra Angel");
        Mine(game);
        var angel = Put(game, "Serra Angel", P1);
        Count(game, angel, "+1/+1", 2);
        Play(game, "Honest Work", "{U}");
        Assert.Equal(("1/1 White Creature Citizen", true, 0, "", "C"), (Looks(game, angel), Tapped(game, angel), Counters(game, angel), All(game, angel, "Flying", "Vigilance"), TapsFor(game, angel)));
        var other = Put(game, "Air Elemental", P1);
        Say(game, "", "Air Elemental");
        As(game, "Honest Work", "{U}");
        Put(game, "Mirror Box", P1);
        Assert.Equal("2/2 2/2", PTs(game, angel, other));
    }

    [Fact]
    public void Lignify_roots_a_creature_and_lets_go()
    {
        var game = Start("Serra Angel");
        var angel = Put(game, "Serra Angel", P1);
        Count(game, angel, "+1/+1", 1);
        var it = Play(game, "Lignify", "{1}{G}");
        Assert.Equal(("1/5 White Creature Treefolk", "", "Green Enchantment Kindred Aura Treefolk"), (Looks(game, angel), All(game, angel, "Flying", "Vigilance"), Looks(game, it)));
        Dies(game, it);
        Assert.Equal(("5/5 White Creature Angel", "Flying,Vigilance"), (Looks(game, angel), All(game, angel, "Flying", "Vigilance")));
    }

    [Fact]
    public void Witness_Protection_makes_a_legitimate_businessperson()
    {
        var game = Start("Cloudsteel Kirin");
        var kirin = Put(game, "Cloudsteel Kirin");
        Play(game, "Witness Protection", "{U}");
        Assert.Equal(("1/1 White Green Creature Citizen", "", 0), (Looks(game, kirin), All(game, kirin, "Flying"), Abilities(game, kirin).Count));
        var other = Mine(game);
        Wear(game, "Witness Protection", other);
        Put(game, "Mirror Box");
        Assert.Equal("2/2 2/2", PTs(game, kirin, other));
    }

    [Theory]
    [InlineData("Serra Angel", "Colorless Land")]
    [InlineData("Jace Beleren", "Colorless Land")]
    [InlineData("Plains", "Colorless Land Plains")]
    public void Imprisoned_in_the_Moon_leaves_a_land_that_gives_colorless(string what, string looks)
    {
        var game = Start(what);
        var it = Put(game, what, P1);
        Play(game, "Imprisoned in the Moon", "{2}{U}");
        Settle(game);
        Assert.Equal((Zone.Battlefield, looks, "C", 0), (In(game, it), Looks(game, it), TapsFor(game, it), Abilities(game, it, P1).Count(x => x.Text.StartsWith('['))));
    }

    [Theory]
    [InlineData("Armed with Proof", "{2}{W}", "Clue", 2, "{2}")]
    [InlineData("Arterial Alchemy", "{2}{R}", "Blood", 1, "{1}{T}")]
    public void Armed_with_Proof_and_Arterial_Alchemy_make_equipment_of_their_tokens(string card, string mana, string token, int made, string cost)
    {
        var game = Start("Mine");
        var it = Play(game, card, mana);
        Assert.Equal(string.Join(", ", Enumerable.Repeat($"Colorless Artifact {(token == "Clue" ? "Clue Equipment" : "Blood Equipment")}", made)), Made(game));
        var (mine, blade) = (Mine(game), Tokens(game)[0].Id);
        Asks(game, blade, "{2}", "equip");
        Buy(game, blade, "{2}", "equip");
        Assert.Equal(("4/2", mine), (PT(game, mine), game.State.Object(blade).AttachedTo));
        Come(game, token == "Clue" ? "Thraben Inspector" : "Voldaren Epicure", P1);
        Assert.Equal($"Colorless Artifact {token}", Made(game, P1));
        Dies(game, it);
        Assert.Equal(("2/2", null), (PT(game, mine), game.State.Object(blade).AttachedTo));
        Assert.Equal($"Colorless Artifact {token}", Looks(game, blade));
        Held(game, "Forest");
        Pay(game, blade, cost, "draw");
        Assert.Equal((token == "Clue" ? 2 : 1, made - 1), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Armed_with_Proof_and_Arterial_Alchemy_leave_the_tokens_their_own_ability()
    {
        var game = Start();
        foreach (var card in new[] { "Armed with Proof", "Arterial Alchemy" }) Enter(game, card);
        Held(game, "Forest");
        foreach (var blade in Tokens(game)) Assert.True(Offered(game, blade.Id, "{2}", "draw"));
    }

    [Fact]
    public void Starfield_of_Nyx_raises_an_enchantment_each_upkeep_and_wakes_five()
    {
        var game = Start("Old");
        var it = Play(game, "Starfield of Nyx", "{4}{W}");
        var (one, two, theirs) = (Charm(game, name: "One", cost: "{2}{W}"), Charm(game, name: "Two"), Charm(game, P1));
        var aura = Wear(game, "Aether Tunnel", Mine(game));
        var old = Grave(game, Thing("Old", "{3}{G}", "Enchantment"));
        Assert.Equal("Enchantment", string.Join(" ", Now(game, one).Types));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, old));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, "4/4 Green Creature Enchantment"), (In(game, old), Looks(game, old)));
        Assert.Equal(("3/3", "2/2", false, false, false), (PT(game, one), PT(game, two), Now(game, it).IsCreature, Now(game, theirs).IsCreature, Now(game, aura).IsCreature));
        Dies(game, two);
        Assert.False(Now(game, one).IsCreature);
    }

    [Fact]
    public void Opalescence_wakes_every_other_enchantment_of_both()
    {
        var game = Start();
        var it = Play(game, "Opalescence", "{2}{W}{W}");
        var (chill, theirs, aura) = (Put(game, "Chill"), Charm(game, P1, cost: "{3}{W}{W}"), Wear(game, "Aether Tunnel", Mine(game)));
        Assert.Equal(("2/2 Blue Creature Enchantment", "5/5 White Creature Enchantment", false, false), (Looks(game, chill), Looks(game, theirs), Now(game, it).IsCreature, Now(game, aura).IsCreature));
        Costs(game, Held(game, "Shock"), "{2}{R}");
        Dies(game, it);
        Assert.Equal("Blue Enchantment", Looks(game, chill));
    }

    // ---- Equipment and Auras that give an ability ----

    [Fact]
    public void Brotherhood_Regalia_makes_an_unblockable_assassin()
    {
        var game = Start(new Do("Hero"), new Do("Hero|Mine"));
        var (mine, hero, foe) = (Mine(game), Put(game, Legend("Hero"), P0), Foe(game));
        var it = Play(game, "Brotherhood Regalia", "{2}");
        Assert.True(Stops(game, foe, hero));
        Assert.True(Offered(game, it, "{1}", "equip"));
        Buy(game, it, "{1}", "equip");
        Assert.Equal(("2/2 Green Creature Assassin Bear", true), (Looks(game, hero), Has(game, hero, "Ward")));
        Assert.Equal((false, true), (Stops(game, foe, hero), Stops(game, foe, mine)));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, hero));
        game.Emit(new ObjectCeased(hero));
        Settle(game);
        Say(game, "target", "Mine");
        Asks(game, it, "{3}", "equip");
        Buy(game, it, "{3}", "equip");
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
    }

    [Fact]
    public void Astrologians_Planisphere_grows_its_wizard_by_spells_and_the_third_card()
    {
        var game = Start("Mine");
        var it = Play(game, "Astrologian's Planisphere", "{1}{U}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal((hero, "1/1 Colorless Creature Hero Wizard"), (game.State.Object(it).AttachedTo, Looks(game, hero)));
        Cast(game, Bear);
        Cast(game, Thing("Theirs", "{1}", "Instant"), P1);
        Assert.Equal(0, Counters(game, hero));
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        Assert.Equal(1, Counters(game, hero));
        Draws(game, 2);
        Assert.Equal(1, Counters(game, hero));
        Draws(game, 1);
        Assert.Equal(2, Counters(game, hero));
        Draws(game, 1);
        Draws(game, 3, P1);
        Assert.Equal(2, Counters(game, hero));
        var mine = Mine(game);
        Buy(game, it, "{2}", "equip");
        Assert.Equal(("2/2 Green Creature Bear Wizard", "3/3 Colorless Creature Hero"), (Looks(game, mine), Looks(game, hero)));
    }

    [Theory]
    [InlineData(3, 15)]
    [InlineData(2, 20)]
    public void Blue_Mages_Cane_casts_a_copy_of_their_spell_for_three(int lands, int life)
    {
        var game = Start("Lava Axe|P1|Mine");
        var it = Play(game, "Blue Mage's Cane", "{2}{U}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal((hero, "1/3 Colorless Creature Hero Wizard"), (game.State.Object(it).AttachedTo, Looks(game, hero)));
        Rested(game);
        var (axe, mine) = (Grave(game, "Lava Axe", P1), Grave(game, "Lava Axe"));
        for (var i = 0; i < lands; i++) Put(game, "Plains");
        Pool(game, "");
        Declare(game, hero);
        Assert.Equal((Zone.Exile, Zone.Graveyard, life, lands == 3 ? 3 : 0), (In(game, axe), In(game, mine), Life(game, P1), game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped)));
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        Mine(game);
        Buy(game, it, "{2}", "equip");
        Assert.Equal("2/4 1/1", PTs(game, Id(game, "Mine"), hero));
    }

    [Theory]
    [InlineData("Eidolon of Countless Battles", true)]
    [InlineData("Serra Angel", false)]
    public void Summoners_Grimoire_brings_a_creature_as_its_shaman_attacks(string card, bool attacks)
    {
        var game = Start(card + "|Mine");
        var it = Play(game, "Summoner's Grimoire", "{3}{G}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal((hero, "1/1 Colorless Creature Hero Shaman"), (game.State.Object(it).AttachedTo, Looks(game, hero)));
        Rested(game);
        var held = Held(game, card);
        Declare(game, hero);
        Assert.Equal((Zone.Battlefield, attacks, attacks), (In(game, held), Tapped(game, held), game.State.Object(held).Attacking));
        game.Emit(new CombatEnded());
        Go(game, Step.Main2);
        var mine = Mine(game);
        Say(game, "target", "Mine");
        Buy(game, it, "{3}", "equip");
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
    }

    [Fact]
    public void Avatar_Destiny_grows_with_the_dead_and_comes_back()
    {
        var game = Start("Mine|Milled");
        Foe(game);
        var mine = Mine(game);
        foreach (var _ in new int[2]) Grave(game, Creature("Dead"));
        Grave(game, "Shock");
        Grave(game, Creature("Dead"), P1);
        var it = Play(game, "Avatar Destiny", "{2}{G}{G}");
        Assert.Equal("4/4 Green Creature Avatar Bear", Looks(game, mine));
        var deep = Top(game, Creature("Deep"));
        for (var i = 0; i < 3; i++) Top(game, "Shock");
        var milled = Top(game, Creature("Milled"));
        Dies(game, mine);
        Assert.Equal((Zone.Hand, Zone.Battlefield, deep, 4), (In(game, it), In(game, milled), game.P0().Library[0], game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Shock")));
    }

    [Fact]
    public void Skyknight_Squire_rises_at_three_counters()
    {
        var game = Start();
        var it = Play(game, "Skyknight Squire", "{1}{W}");
        Come(game, Bear);
        Come(game, Bear);
        Come(game, Bear, P1);
        Assert.Equal(("3/3 White Creature Cat Scout", false), (Looks(game, it), Has(game, it, "Flying")));
        Come(game, Bear);
        Assert.Equal(("4/4 White Creature Cat Knight Scout", true), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Lithoform_Blight_leaves_a_land_of_any_color_for_life()
    {
        var game = Start("Forest");
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Play(game, "Lithoform Blight", "{1}{B}");
        Assert.Equal(("Colorless Land", 1), (Looks(game, land), Hand(game)));
        Assert.Contains("Basic", Now(game, land).Supertypes);
        Assert.Equal(("C", 20), (Taps(game, land), Life(game)));
        game.Emit(new Untapped(land));
        var shock = Held(game, "Shock");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Say(game, "", "P1");
        As(game, shock, "");
        Assert.Equal(("19:18", true), (Lives(game), Tapped(game, land)));
    }

    [Fact]
    public void Ionas_Blessing_lets_its_creature_block_two()
    {
        var game = Start("Mine");
        var mine = Mine(game, 2, 9);
        Play(game, "Iona's Blessing", "{3}{W}");
        Assert.Equal(("4/11", true), (PT(game, mine), Has(game, mine, "Vigilance")));
        var foes = new[] { Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C") };
        Turn(game, P1);
        Fight(game, foes, [.. foes.Select(x => (mine, x))]);
        Assert.Equal((18, 4), (Life(game), Damage(game, mine)));
    }

    [Fact]
    public void Encrust_holds_a_permanent_tapped_and_still()
    {
        var game = Start("Llanowar Elves");
        var elves = Put(game, "Llanowar Elves", P1);
        Play(game, "Encrust", "{1}{U}{U}");
        Assert.Equal("", TapsFor(game, elves));
        game.Tap(elves);
        Untaps(game, P1);
        Assert.True(Tapped(game, elves));
        game.Untap(elves);
        Assert.False(Tapped(game, elves));
        var tome = Put(game, "Jayemdae Tome", P1);
        Assert.True(Offered(game, tome, "{4}", by: P1));
        Wear(game, "Encrust", tome);
        Assert.False(Offered(game, tome, "{4}", by: P1));
    }

    [Fact]
    public void Bound_in_Gold_leaves_only_mana_abilities()
    {
        var game = Start("Llanowar Elves");
        var (elves, pinger, copter) = (Put(game, "Llanowar Elves", P1), Put(game, "Prodigal Sorcerer", P1), Put(game, "Smuggler's Copter", P1));
        game.Emit(new Tapped(pinger));
        Assert.True(Offered(game, copter, text: "crew", by: P1));
        Play(game, "Bound in Gold", "{2}{W}");
        Assert.Equal(("G", false), (TapsFor(game, elves), Offered(game, copter, text: "crew", by: P1)));
        Assert.False(Stops(game, elves, Mine(game)));
        game.Emit(new Untapped(pinger));
        Assert.Single(Abilities(game, pinger, P1));
        Wear(game, "Bound in Gold", pinger);
        Assert.Empty(Abilities(game, pinger, P1));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, elves, pinger, Foe(game)));
    }

    [Fact]
    public void Fiendslayer_Paladin_is_no_target_for_their_black_or_red_spells()
    {
        var game = Start(new Do("Fiendslayer Paladin"), new Do());
        var it = Play(game, "Fiendslayer Paladin", "{1}{W}{W}");
        Mine(game);
        Assert.Equal(("2/2", "FirstStrike,Lifelink"), (PT(game, it), All(game, it, "FirstStrike", "Lifelink")));
        Assert.Equal((false, false, true, true), (Aimed(game, "Murder", it, P1), Aimed(game, "Shock", it, P1), Aimed(game, "Swords to Plowshares", it, P1), Aimed(game, "Shock", it, P0)));
        var stinger = Put(game, "Vithian Stinger", P1);
        Say(game, "target", "Fiendslayer Paladin", P1);
        Use(game, stinger, by: P1);
        Assert.Equal(1, Damage(game, it));
    }

    [Fact]
    public void Mornsong_Aria_replaces_drawing_by_finding()
    {
        var game = Start(new Do("Wanted"), new Do("Wanted"));
        Play(game, "Mornsong Aria", "{1}{B}{B}");
        foreach (var who in new[] { P0, P1 }) Put(game, Creature("Wanted"), who, Zone.Library);
        Gain(game, 3);
        Gain(game, 3, P1);
        Draws(game, 1);
        Assert.Equal(("20:20", 0), (Lives(game), Hand(game)));
        Turn(game, P1, Step.Draw);
        Assert.Equal(("20:17", 0, "Wanted"), (Lives(game), Hand(game), HandOf(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal(("17:17", "Wanted", 1), (Lives(game), HandOf(game), Hand(game, P1)));
    }

    [Fact]
    public void Nacatl_War_Pride_must_be_met_by_one_and_multiplies()
    {
        var game = Start();
        var it = Play(game, "Nacatl War-Pride", "{3}{G}{G}{G}");
        var foes = new[] { Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C") };
        game.Emit(new Tapped(foes[2]));
        Declare(game, it);
        Assert.Equal(3, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal(("3/3", true, true), (PT(game, x.Id), x.Tapped, x.Attacking)));
        Blocks(game, (foes[0], it), (foes[1], it));
        Assert.Single(game.State.Battlefield, x => x.Blocking == it);
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Nacatl_War_Pride_is_blocked_though_nobody_wants_to()
    {
        var game = Start();
        var it = Put(game, "Nacatl War-Pride");
        Foe(game, name: "A");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        foreach (var token in Tokens(game)) game.Emit(new ObjectCeased(token.Id));
        Assert.Equal("A", Blocks(game));
    }

    [Fact]
    public void Aether_Tunnel_makes_an_attacker_unblockable()
    {
        var game = Start("Mine");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.True(Stops(game, foe, mine));
        Play(game, "Aether Tunnel", "{1}{U}");
        Assert.Equal(("3/2", false), (PT(game, mine), Stops(game, foe, mine)));
    }

    [Fact]
    public void Garland_Royal_Kidnapper_keeps_a_strengthened_hostage_while_they_are_the_monarch()
    {
        var game = Start("Foe");
        var foe = Foe(game);
        var it = Play(game, "Garland, Royal Kidnapper", "{2}{U}{B}");
        Assert.Equal((P1, P0, "4/4", "3/4"), (game.State.Monarch, game.State.Object(foe).Controller, PT(game, foe), PT(game, it)));
        var mine = Mine(game);
        Assert.Equal("2/2", PT(game, mine));
        As(game, "Village Rites", "{B}");
        Assert.Equal((Zone.Battlefield, 1), (In(game, foe), new[] { mine, it }.Count(x => In(game, x) == Zone.Graveyard)));
        Assert.DoesNotContain("Foe", Of(game).Offers.Where(x => x.Names.Contains("Mine")).Select(x => x.Names).DefaultIfEmpty("").Last());
    }

    [Fact]
    public void Garland_Royal_Kidnapper_lets_the_hostage_go_when_the_crown_passes()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game);
        Enter(game, "Garland, Royal Kidnapper");
        As(game, "Diabolic Edict", "{1}{B}", by: P1);
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), game.State.Object(foe).Controller));
        var second = Enter(game, "Garland, Royal Kidnapper");
        Fight(game, [Mine(game)]);
        Assert.Equal((P0, P1, "2/2"), (game.State.Monarch, game.State.Object(foe).Controller, PT(game, foe)));
        Assert.Equal(Zone.Battlefield, In(game, second));
    }

    [Fact]
    public void Tithe_Taker_taxes_opponents_on_your_turn_and_leaves_a_spirit()
    {
        var game = Start();
        var it = Play(game, "Tithe Taker", "{1}{W}");
        Assert.Equal("2/1", PT(game, it));
        var (shock, pinger, mine, tome) = (Held(game, "Shock", P1), Put(game, "Prodigal Sorcerer", P1), Put(game, "Prodigal Sorcerer"), Put(game, "Jayemdae Tome", P1));
        Costs(game, shock, "{1}{R}", by: P1);
        Asks(game, pinger, "{1}", by: P1);
        Asks(game, tome, "{5}", by: P1);
        Assert.True(Offered(game, mine));
        Assert.Equal("G", TapsFor(game, Put(game, "Llanowar Elves", P1)));
        game.Emit(new Tapped(Id(game, "Llanowar Elves")));
        Costs(game, Held(game, "Shock"), "{R}");
        Turn(game, P1);
        Costs(game, shock, "{R}", by: P1);
        Assert.True(Offered(game, pinger, by: P1));
        Dies(game, it);
        Assert.Equal(("1/1 White Black Creature Spirit", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Fact]
    public void Frozen_in_Ice_keeps_a_creature_tapped_whatever_untaps_it()
    {
        var game = Start("Serra Angel");
        var angel = Put(game, "Serra Angel", P1);
        var it = Play(game, "Frozen in Ice", "{2}{U}");
        Assert.Equal((true, "", "4/4"), (Tapped(game, angel), All(game, angel, "Flying", "Vigilance"), PT(game, angel)));
        Untaps(game, P1);
        game.Untap(angel);
        Assert.True(Tapped(game, angel));
        Dies(game, it);
        game.Untap(angel);
        Assert.False(Tapped(game, angel));
    }

    [Fact]
    public void Abyssal_Persecutor_keeps_opponents_alive_until_it_goes()
    {
        var game = Start();
        var it = Play(game, "Abyssal Persecutor", "{2}{B}{B}");
        Assert.Equal(("6/6", "Flying,Trample"), (PT(game, it), All(game, it, "Flying", "Trample")));
        Gain(game, -25, P1);
        game.Emit(new PoisonChanged(P1, 10));
        Settle(game);
        game.Win(P0);
        Assert.Equal((-5, false, false), (Life(game, P1), Lost(game, P1), game.State.Over));
        Dies(game, it);
        Assert.True(Lost(game, P1));
    }

    [Fact]
    public void Abyssal_Persecutor_does_not_save_its_controller()
    {
        var game = Start();
        Put(game, "Abyssal Persecutor");
        Gain(game, -20);
        Assert.Equal((true, P1), (Lost(game, P0), game.State.Winner));
    }

    [Fact]
    public void Rakdos_Riteknife_feeds_on_creatures_and_has_a_player_sacrifice_as_many()
    {
        var game = Start("Mine");
        var it = Play(game, "Rakdos Riteknife", "{2}");
        var mine = Mine(game);
        Buy(game, it, "{2}", "equip");
        Say(game, "sacrifice", "Food");
        for (var i = 1; i < 3; i++)
        {
            Mine(game, name: "Food");
            game.Emit(new Untapped(mine));
            Pay(game, mine, "{T}", "blood");
            Assert.Equal((i, $"{2 + i}/2", 0), (Counters(game, it, "blood"), PT(game, mine), On(game, "Food")));
        }
        for (var i = 0; i < 3; i++) Foe(game);
        Say(game, "target", "P1");
        Pay(game, it, "{B}{R}", "sacrifice this");
        Assert.Equal((Zone.Graveyard, 1, Zone.Battlefield), (In(game, it), On(game, "Foe", P1), In(game, mine)));
    }

    [Fact]
    public void Draconic_Destiny_makes_a_fiery_dragon_and_comes_back()
    {
        var game = Start("Mine");
        var mine = Mine(game);
        var it = Play(game, "Draconic Destiny", "{1}{R}{R}");
        Assert.Equal(("3/3 Green Creature Bear Dragon", "Flying,Haste"), (Looks(game, mine), All(game, mine, "Flying", "Haste")));
        Pay(game, mine, "{1}");
        Assert.Equal("4/3", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, mine));
        Dies(game, mine);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Flaring_Flame_Kin_flares_while_enchanted()
    {
        var game = Start();
        var it = Play(game, "Flaring Flame-Kin", "{2}{R}");
        Wear(game, "Short Sword", it);
        Assert.Equal(("3/3", false, false), (PT(game, it), Has(game, it, "Trample"), Offered(game, it, "{R}")));
        var aura = Wear(game, "Aether Tunnel", it, P1);
        Assert.Equal(("6/5", true), (PT(game, it), Has(game, it, "Trample")));
        Pay(game, it, "{R}");
        Assert.Equal("7/5", PT(game, it));
        Dies(game, aura);
        Assert.Equal(("4/3", false, false), (PT(game, it), Has(game, it, "Trample"), Offered(game, it, "{R}")));
    }

    [Fact]
    public void Heliods_Punishment_is_worked_off_in_four_tasks()
    {
        var game = Start("Serra Angel");
        var angel = Put(game, "Serra Angel", P1);
        var it = Play(game, "Heliod's Punishment", "{1}{W}");
        Assert.Equal((4, ""), (Counters(game, it, "task"), All(game, angel, "Flying", "Vigilance")));
        Assert.False(Stops(game, angel, Mine(game)));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, [angel]);
        Combat(game, Step.DeclareAttackers, [angel]);
        Assert.False(game.State.Object(angel).Attacking);
        Turn(game, P1);
        Assert.Empty(Abilities(game, it));
        for (var left = 3; left >= 0; left--)
        {
            Assert.Equal(Zone.Battlefield, In(game, it));
            game.Emit(new Untapped(angel));
            Pay(game, angel, "{T}", by: P1);
            if (left > 0) Assert.Equal(left, Counters(game, it, "task"));
        }
        Assert.Equal((Zone.Graveyard, "Flying,Vigilance"), (In(game, it), All(game, angel, "Flying", "Vigilance")));
    }

    [Theory]
    [InlineData("Forest", 1, 0)]
    [InlineData("Shock", 0, 1)]
    public void Glowcap_Lantern_shows_the_top_card_and_explores(string top, int hand, int counters)
    {
        var game = Start("Mine");
        var it = Play(game, "Glowcap Lantern", "{G}");
        var mine = Mine(game);
        var card = Top(game, top);
        Settle(game);
        Assert.False(Sees(game, card, P0));
        Buy(game, it, "{2}", "equip");
        Assert.Equal((true, false), (Sees(game, card, P0), Sees(game, card, P1)));
        Declare(game, mine);
        Assert.Equal((hand, counters), (Hand(game), Counters(game, mine)));
    }

    [Fact]
    public void Ichormoon_Gauntlet_teaches_planeswalkers_and_adds_counters()
    {
        var game = Start("Mine");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        var jace = Put(game, "Jace Beleren");
        Play(game, "Ichormoon Gauntlet", "{2}{U}");
        Set(game, jace, 3);
        Say(game, "proliferate", "Mine|Jace Beleren");
        Loyally(game, jace, 0);
        Assert.Equal((2, 4), (Counters(game, mine), Loyalty(game, jace)));
        Cast(game, Bear);
        Assert.Equal(2, Counters(game, mine));
        Cast(game, Thing("Rune", "{1}", "Sorcery"));
        Assert.Equal(3, Counters(game, mine));
        Turn(game, P0);
        Set(game, jace, 12);
        Loyally(game, jace, -12);
        game.Run(game.State.Turn + 1);
        Assert.Equal("0,0,0", string.Join(",", game.Log.OfType<TurnBegan>().Select(x => x.Player.Value)));
    }

    [Theory]
    [InlineData(10, "12/12")]
    [InlineData(9, "2/2")]
    public void Nerd_Rage_rewards_a_full_hand(int cards, string size)
    {
        var game = Start("Mine");
        var mine = Mine(game);
        Play(game, "Nerd Rage", "{2}{U}");
        Assert.Equal(2, Hand(game));
        Draws(game, cards - 2);
        Declare(game, mine);
        Assert.Equal(size, PT(game, mine));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Assert.Equal((cards, "2/2"), (Hand(game), PT(game, mine)));
    }

    [Fact]
    public void Avarice_Amulet_draws_for_its_wearer_and_changes_hands_as_they_die()
    {
        var game = Start("Mine");
        var it = Play(game, "Avarice Amulet", "{4}");
        var mine = Mine(game);
        Buy(game, it, "{2}", "equip");
        Assert.Equal(("4/2", true), (PT(game, mine), Has(game, mine, "Vigilance")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Dies(game, mine);
        Assert.Equal((Zone.Battlefield, P1), (In(game, it), game.State.Object(it).Controller));
        Foe(game);
        Turn(game, P1);
        Assert.True(Offered(game, it, "{2}", "equip", P1));
    }

    [Fact]
    public void Curious_Obsession_draws_for_its_attacker_and_goes_in_a_lazy_turn()
    {
        var game = Start("Mine");
        var mine = Mine(game);
        var it = Play(game, "Curious Obsession", "{U}");
        Assert.Equal("3/3", PT(game, mine));
        Fight(game, [mine]);
        Assert.Equal((17, 1), (Life(game, P1), Hand(game)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Quintessential_Katana_untaps_heals_and_leaps_to_ninjas()
    {
        var game = Start("Mine");
        var it = Play(game, "Quintessential Katana", "{W}");
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Asks(game, it, "{2}", "equip");
        Buy(game, it, "{2}", "equip");
        Assert.Equal("3/3", PT(game, mine));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((false, 22, 3), (Tapped(game, mine), Life(game), Damage(game, foe)));
        Come(game, Bear);
        Come(game, Creature("Theirs", type: "Ninja"), P1);
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        var ninja = Come(game, Creature("Ninja", type: "Ninja"));
        Assert.Equal((ninja, "3/3"), (game.State.Object(it).AttachedTo, PT(game, ninja)));
    }

    [Fact]
    public void Dire_Flail_strengthens_and_is_crafted_into_a_blunderbuss()
    {
        var game = Start("Mine|Stone");
        var it = Play(game, "Dire Flail // Dire Blunderbuss", "{R}");
        var (mine, stone) = (Mine(game), Stone(game));
        Asks(game, it, "{1}", "equip");
        Buy(game, it, "{1}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{3}{R}{R}", "craft"));
        Turn(game, P0);
        Pay(game, it, "{3}{R}{R}", "craft");
        Assert.Equal((Zone.Battlefield, Zone.Exile, "Dire Blunderbuss"), (In(game, it), In(game, stone), game.State.Object(it).Card.Name));
        Pay(game, it, "{1}", "equip");
        Assert.Equal("5/2", PT(game, mine));
        Stone(game);
        var foe = Foe(game, 1, 9);
        Say(game, "target", "Foe");
        Declare(game, mine);
        Assert.Equal((5, 0, Zone.Battlefield), (Damage(game, foe), On(game, "Stone"), In(game, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Go(game, Step.Main2);
        Declare(game, mine);
        Assert.Equal((5, Zone.Battlefield), (Damage(game, foe), In(game, it)));
    }

    [Fact]
    public void Bear_Umbra_untaps_lands_and_dies_for_its_creature()
    {
        var game = Start("Foe");
        var foe = Foe(game);
        var it = Play(game, "Bear Umbra", "{2}{G}{G}");
        var (mine, theirs) = (Put(game, "Forest"), Put(game, "Plains", P1));
        foreach (var land in new[] { mine, theirs }) game.Emit(new Tapped(land));
        Assert.Equal("4/4", PT(game, foe));
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("TU", Turned(game, mine, theirs));
        Hit(game, mine, foe, 4);
        Assert.Equal((Zone.Battlefield, 0, Zone.Graveyard, "2/2"), (In(game, foe), Damage(game, foe), In(game, it), PT(game, foe)));
    }

    // ---- Abilities lost ----

    [Fact]
    public void Overwhelming_Splendor_humbles_one_players_creatures_and_stops_their_abilities()
    {
        var game = Start("P1");
        var (angel, mine) = (Put(game, "Serra Angel", P1), Put(game, "Serra Angel"));
        var (tome, jace, land) = (Put(game, "Jayemdae Tome", P1), Put(game, "Jace Beleren", P1), Put(game, "Forest", P1));
        Play(game, "Overwhelming Splendor", "{6}{W}{W}");
        Count(game, angel, "+1/+1", 1);
        Assert.Equal(("2/2", "", "4/4", "Flying,Vigilance"), (PT(game, angel), All(game, angel, "Flying", "Vigilance"), PT(game, mine), All(game, mine, "Flying", "Vigilance")));
        Turn(game, P1);
        Assert.Equal((false, true, "G"), (Offered(game, tome, "{4}", by: P1), Loyal(game, jace, 2, P1), TapsFor(game, land)));
        Cast(game, "Elvish Visionary", P1);
        Assert.Equal((0, 0, 3), (Hand(game, P1), Counters(game, Cast(game, "Triskelion", P1)), Counters(game, Come(game, "Triskelion"))));
        Assert.True(Offered(game, Put(game, "Jayemdae Tome"), "{4}"));
    }

    [Fact]
    public void Humility_humbles_all_creatures_and_later_effects_apply()
    {
        var game = Start();
        var (angel, theirs) = (Put(game, "Serra Angel"), Put(game, "Serra Angel", P1));
        var it = Play(game, "Humility", "{2}{W}{W}");
        Assert.Equal(("1/1 1/1", "", ""), (PTs(game, angel, theirs), All(game, angel, "Flying", "Vigilance"), All(game, theirs, "Flying", "Vigilance")));
        Cast(game, "Elvish Visionary");
        Assert.Equal((0, Zone.Battlefield, 0), (Hand(game), In(game, Id(game, "Elvish Visionary")), Counters(game, Cast(game, "Triskelion"))));
        Wear(game, "Draconic Destiny", angel);
        Assert.Equal(("2/2", true), (PT(game, angel), Has(game, angel, "Flying")));
        Assert.Equal("", TapsFor(game, Put(game, "Llanowar Elves")));
        Dies(game, it);
        Assert.Equal(("5/5 4/4", "Flying,Vigilance"), (PTs(game, angel, theirs), All(game, theirs, "Flying", "Vigilance")));
    }

    [Fact]
    public void Stasis_Field_leaves_a_helpless_defender()
    {
        var game = Start("Serra Angel");
        var angel = Put(game, "Serra Angel", P1);
        Play(game, "Stasis Field", "{1}{U}");
        Assert.Equal(("0/2 White Creature Angel", "Defender"), (Looks(game, angel), All(game, angel, "Flying", "Vigilance", "Defender")));
        Wear(game, "Draconic Destiny", angel);
        Assert.Equal(("1/3", "Flying,Defender"), (PT(game, angel), All(game, angel, "Flying", "Vigilance", "Defender")));
    }

    [Fact]
    public void Duskmourns_Domination_takes_a_weakened_creature()
    {
        var game = Start("Serra Angel");
        var angel = Put(game, "Serra Angel", P1);
        var it = Play(game, "Duskmourn's Domination", "{4}{U}{U}");
        Assert.Equal((P0, "1/4", ""), (game.State.Object(angel).Controller, PT(game, angel), All(game, angel, "Flying", "Vigilance")));
        Dies(game, it);
        Assert.Equal((P1, "4/4", "Flying,Vigilance"), (game.State.Object(angel).Controller, PT(game, angel), All(game, angel, "Flying", "Vigilance")));
    }

    [Fact]
    public void Yixlid_Jailer_silences_graveyards()
    {
        var game = Start("P1");
        var (think, ghast) = (Grave(game, "Think Twice"), Grave(game, "Bloodghast"));
        Grave(game, "Riftstone Portal");
        var theirs = Grave(game, "Think Twice", P1);
        Assert.Equal((true, true), (For(game, think, "{2}{U}", "with flashback"), For(game, theirs, "{2}{U}", "with flashback", P1)));
        var it = Play(game, "Yixlid Jailer", "{1}{B}");
        Assert.Equal(("2/1", false, false), (PT(game, it), For(game, think, "{2}{U}", "with flashback"), For(game, theirs, "{2}{U}", "with flashback", P1)));
        Assert.Equal("U", TapsFor(game, Put(game, "Island")));
        PlayLand(game, "Forest");
        Assert.Equal(Zone.Graveyard, In(game, ghast));
        var visionary = Put(game, "Doomed Traveler");
        Dies(game, visionary);
        Assert.Equal(1, On(game, "Spirit"));
        var narcomoeba = Top(game, "Narcomoeba");
        game.MoveToZone(narcomoeba, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, narcomoeba));
        Dies(game, it);
        Assert.True(For(game, think, "{2}{U}", "with flashback"));
    }

    [Fact]
    public void Spider_Man_No_More_leaves_a_citizen_who_defends()
    {
        var game = Start("Serra Angel");
        var angel = Put(game, "Serra Angel", P1);
        Play(game, "Spider-Man No More", "{1}{U}");
        Assert.Equal(("1/1 White Creature Citizen", "Defender"), (Looks(game, angel), All(game, angel, "Flying", "Vigilance", "Defender")));
    }

    [Theory]
    [InlineData("Shivan Dragon", true)]
    [InlineData("Serra Angel", false)]
    public void Ray_of_Frost_freezes_and_silences_red_creatures(string card, bool red)
    {
        var game = Start(card);
        var it = Put(game, card, P1);
        Turn(game, P1);
        Play(game, "Ray of Frost", "{1}{U}");
        Assert.Equal((red, !red), (Tapped(game, it), Has(game, it, "Flying")));
        game.Tap(it);
        Untaps(game, P1);
        Assert.True(Tapped(game, it));
    }

    [Fact]
    public void The_Masamune_strikes_first_forces_a_block_and_doubles_deaths()
    {
        var game = Start("Blood Artist|P1");
        var (artist, foe) = (Put(game, "Blood Artist"), Foe(game));
        var (other, it) = (Put(game, "Blood Artist"), Play(game, "The Masamune", "{3}"));
        Wear(game, "Short Sword", other);
        Say(game, "target", "Blood Artist");
        Buy(game, it, "{2}", "equip");
        var host = game.State.Object(it).AttachedTo.Value;
        Assert.False(Has(game, host, "FirstStrike"));
        Say(game, "target", "P1");
        Declare(game, host);
        Assert.Equal((true, "Foe"), (Has(game, host, "FirstStrike"), Blocks(game)));
        game.Emit(new CombatEnded());
        var before = Life(game, P1);
        Dies(game, foe);
        Assert.Equal(before - 3, Life(game, P1));
        game.Emit(new ObjectCeased(host == artist ? other : artist));
        Dies(game, host);
        Assert.Equal(before - 5, Life(game, P1));
    }

    // ---- What an attachment or a leader gives ----

    [Fact]
    public void Eldrazi_Conscription_makes_an_annihilator()
    {
        var game = Start("Mine");
        var mine = Mine(game);
        var it = Play(game, "Eldrazi Conscription", "{8}");
        Assert.Equal(("12/12 Green Creature Bear", true, "Colorless Enchantment Kindred Aura Eldrazi"), (Looks(game, mine), Has(game, mine, "Trample"), Looks(game, it)));
        for (var i = 0; i < 3; i++) Foe(game);
        Declare(game, mine);
        Assert.Equal(1, On(game, "Foe", P1));
    }

    [Fact]
    public void Dagger_of_the_Worthy_afflicts()
    {
        var game = Start("Mine");
        var it = Play(game, "Dagger of the Worthy", "{2}");
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Buy(game, it, "{2}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Armguard_Familiar_wards_itself_and_its_wearer()
    {
        var game = Start(new Do("Mine"), new Do("Mine|Armguard Familiar"));
        var it = Play(game, "Armguard Familiar", "{1}{U}");
        Assert.Equal(("2/1", true), (PT(game, it), Has(game, it, "Ward")));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var mine = Mine(game);
        Pay(game, it, "{4}");
        Assert.Equal((mine, false, "4/3"), (game.State.Object(it).AttachedTo, Now(game, it).IsCreature, PT(game, mine)));
        Put(game, "Plains", P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        game.Emit(new Untapped(Id(game, "Plains")));
        Put(game, "Plains", P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal((Zone.Graveyard, true), (In(game, mine), Now(game, it).IsCreature || game.State.Object(it).AttachedTo is null));
    }

    [Fact]
    public void Kaheera_the_Orphanguard_leads_five_kinds()
    {
        var game = Start();
        var it = Play(game, "Kaheera, the Orphanguard", "{1}{G}{W}");
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Vigilance")));
        foreach (var type in new[] { "Cat", "Elemental", "Nightmare", "Dinosaur", "Beast", "Cat Beast" })
        {
            var one = Mine(game, type: type);
            Assert.Equal(("3/3", true), (PT(game, one), Has(game, one, "Vigilance")));
        }
        foreach (var one in new[] { Mine(game), Foe(game, type: "Cat") }) Assert.Equal(("2/2", false), (PT(game, one), Has(game, one, "Vigilance")));
    }

    [Fact]
    public void Brenard_Ginger_Sculptor_bakes_golems_of_the_dead()
    {
        var game = Start();
        var it = Play(game, "Brenard, Ginger Sculptor", "{1}{G}{W}{U}");
        var (golem, food, angel) = (Mine(game, type: "Golem"), Put(game, Robot("Cookie", type: "Food"), P0), Put(game, "Serra Angel"));
        Assert.Equal(("3/3 4/4 4/4 4/4", true, false), (PTs(game, it, golem, food, angel), Has(game, golem, "Trample"), Has(game, angel, "Trample")));
        Assert.Equal("2/2", PT(game, Foe(game, type: "Golem")));
        Dies(game, angel);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal((Zone.Exile, "3/3 White Artifact Creature Angel Food Golem", "Flying,Vigilance,Trample"), (In(game, angel), Looks(game, token), All(game, token, "Flying", "Vigilance", "Trample")));
        Rested(game);
        Pay(game, token, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
        Dies(game, Foe(game));
        Say(game, "exile", "no");
        Dies(game, golem);
        Assert.Equal((0, Zone.Graveyard), (Tokens(game).Count, In(game, golem)));
    }

    [Fact]
    public void Goblin_King_leads_all_other_goblins_over_mountains()
    {
        var game = Start();
        var it = Play(game, "Goblin King", "{1}{R}{R}");
        var (mine, theirs, bear, foe) = (Mine(game, type: "Goblin"), Foe(game, type: "Goblin"), Mine(game), Foe(game, name: "Wall"));
        Assert.Equal("2/2 3/3 3/3 2/2", PTs(game, it, mine, theirs, bear));
        Assert.True(Stops(game, foe, mine));
        Put(game, "Mountain", P1);
        Assert.Equal((false, true, true), (Stops(game, foe, mine), Stops(game, foe, it), Stops(game, foe, bear)));
    }

    [Fact]
    public void Brothers_Yamazaki_stand_in_pairs()
    {
        var game = Start();
        var (one, two) = (Play(game, "Brothers Yamazaki", "{2}{R}"), default(ObjectId));
        Assert.Equal(("2/1", false), (PT(game, one), Has(game, one, "Haste")));
        two = Cast(game, "Brothers Yamazaki");
        Assert.Equal((2, "4/3 4/3", true, true), (On(game, "Brothers Yamazaki"), PTs(game, one, two), Has(game, one, "Haste"), Has(game, two, "Haste")));
        var foe = Foe(game, 0, 9);
        Declare(game, two);
        Blocks(game, (foe, two));
        Assert.Equal("5/4", PT(game, two));
        game.Emit(new CombatEnded());
        Come(game, "Brothers Yamazaki");
        Assert.Equal(1, On(game, "Brothers Yamazaki"));
    }

    [Fact]
    public void Brothers_Yamazaki_help_each_other_across_the_table()
    {
        var game = Start();
        Assert.Equal("4/3 4/3", PTs(game, Put(game, "Brothers Yamazaki"), Put(game, "Brothers Yamazaki", P1)));
    }

    [Theory]
    [InlineData("Lava Axe", false)]
    [InlineData("Divination", true)]
    public void Glamdring_counts_spells_in_the_graveyard_and_casts_one_for_damage(string card, bool cast)
    {
        var game = Start("Mine|P1");
        var it = Play(game, "Glamdring", "{2}");
        var mine = Mine(game);
        Grave(game, "Shock");
        Grave(game, "Divination");
        Grave(game, Creature("Dead"));
        Grave(game, "Shock", P1);
        Asks(game, it, "{3}", "equip");
        Buy(game, it, "{3}", "equip");
        Assert.Equal(("4/2", true), (PT(game, mine), Has(game, mine, "FirstStrike")));
        var held = Held(game, card);
        Fight(game, [mine]);
        Assert.Equal((cast ? Zone.Graveyard : Zone.Hand, cast ? 2 : 1, 16), (In(game, held), Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Akki_Underling_grows_with_a_hand_of_seven()
    {
        var game = Start();
        var it = Play(game, "Akki Underling", "{1}{R}");
        Draws(game, 6);
        Draws(game, 7, P1);
        Assert.Equal(("2/1", false), (PT(game, it), Has(game, it, "FirstStrike")));
        Draws(game, 1);
        Assert.Equal(("4/2", true), (PT(game, it), Has(game, it, "FirstStrike")));
    }
    // ---- Siblings of what was mended ----

    [Theory]
    [InlineData("Spectacle Mage", "Blaze", "{3}{R}", 4)]
    [InlineData("Spectacle Mage", "Blaze", "{2}{R}", 2)]
    public void Spectacle_Mage_cheapens_an_x_spell_by_the_x_chosen(string card, string spell, string mana, int most)
    {
        var game = Start("P1");
        Put(game, card);
        Assert.Equal(most, Ways(game, Held(game, spell), mana)[0].MaxX);
    }

    [Fact]
    public void Serra_Paragon_casts_an_x_spell_from_the_graveyard_for_no_more_than_three()
    {
        var game = Start();
        Put(game, "Serra Paragon");
        Assert.Equal(3, Ways(game, Grave(game, "Endless One"), "{6}")[0].MaxX);
    }

    [Theory]
    [InlineData("Vorinclex, Monstrous Raider", false, 2)]
    [InlineData("Vorinclex, Monstrous Raider", true, 0)]
    public void Vorinclex_doubles_the_poison_you_give_and_halves_an_opponents(string card, bool theirs, int poison)
    {
        var game = Start();
        Put(game, card, theirs ? P1 : P0);
        Fight(game, [Put(game, "Glistener Elf")]);
        Assert.Equal(poison, game.P1().Poison);
    }

    [Theory]
    [InlineData("Solemnity", 0)]
    [InlineData("Innkeeper's Talent", 2)]
    public void Experience_counters_are_counters_a_player_gets(string card, int experience)
    {
        var game = Start();
        var it = Put(game, card);
        if (card == "Innkeeper's Talent")
        {
            Pay(game, it, "{G}", "level 2");
            Pay(game, it, "{3}{G}", "level 3");
        }
        Put(game, "Ezuri, Claw of Progress");
        Come(game, Bear);
        Assert.Equal(experience, game.P0().CountersOf("experience"));
    }

    [Theory]
    [InlineData("Angel of Jubilation", false)]
    [InlineData("Yasharn, Implacable Earth", false)]
    [InlineData("Chill", true)]
    public void Wild_Cantor_makes_no_mana_where_no_creature_may_be_sacrificed(string card, bool pays)
    {
        var game = Start();
        Put(game, card);
        Put(game, "Wild Cantor");
        Rested(game);
        Assert.Equal(pays, Tapping(game, Held(game, Creature("Dark", cost: "{B}"))));
    }

    [Fact]
    public void Eater_of_Virtue_gives_the_very_protection_of_what_it_exiled()
    {
        var game = Start("Mine");
        var it = Put(game, "Eater of Virtue");
        var knight = Put(game, "White Knight");
        Say(game, "target", "White Knight");
        Buy(game, it, "{1}", "equip");
        Dies(game, knight);
        Assert.Equal(Zone.Exile, In(game, knight));
        var mine = Mine(game);
        Say(game, "target", "Mine");
        Buy(game, it, "{1}", "equip");
        Assert.Equal((true, false, true), (Has(game, mine, "FirstStrike"), Stops(game, Foe(game, name: "Dark", cost: "{B}"), mine), Stops(game, Foe(game), mine)));
    }

    [Fact]
    public void Dress_Down_leaves_a_creature_without_the_counters_it_enters_with()
    {
        var game = Start();
        Put(game, "Dress Down");
        Put(game, "Mikaeus, the Lunarch");
        Pool(game, "{6}");
        Assert.Equal(0, Counters(game, Cast(game, "Triskelion")));
    }

    [Theory]
    [InlineData("Divination", true)]
    [InlineData("Serra Angel", false)]
    public void Break_Open_turns_up_no_manifested_sorcery(string card, bool faceDown)
    {
        var game = Start();
        var top = Top(game, card, P1);
        Turn(game, P1);
        Cast(game, "Soul Summons", P1);
        Turn(game, P0);
        Cast(game, "Break Open");
        Assert.Equal((Zone.Battlefield, faceDown, faceDown), (In(game, top), game.State.Object(top).FaceDown, game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(top))));
    }

}
