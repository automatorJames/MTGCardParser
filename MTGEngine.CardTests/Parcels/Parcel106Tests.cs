using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 106: ability words (metalcraft, threshold, landfall, council votes and the like), exhaust and power-up, channel, imprint, and planeswalkers.</summary>
public sealed class Parcel106Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        // "land:Main2": plays a land in that step, and else passes.
                        case ChooseAction act when state.ActivePlayer == act.Player && pick == "land:" + state.Step: return DecisionResponse.Choose(Math.Max(0, act.Options.FindIndex(x => x is PlayLand)));
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne { AnyName: not null }: return new DecisionResponse(Text: pick);
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : "ability of " + (state.Stack.FirstOrDefault(y => y.Id == x.Ability)?.Source is { } source ? state.Object(source)?.Card.Name : "");

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static string Surveiled(Game game) => Scried(game, surveil: true);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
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

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Crew" or "Blight" or "Forage")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    static void Top1(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
    }

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Takes the modes with these words, in turn; else answers as its <see cref="Do"/>.</summary>
    sealed class Modes(Do rest, params string[] words) : IDecisionMaker
    {
        int _at;

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne one && one.Prompt.StartsWith("Choose a mode") && _at < words.Length
            ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(words[_at], StringComparison.OrdinalIgnoreCase)) is var found && _at++ >= 0 ? found : 0) : rest.Decide(state, decision);
    }

    /// <summary>The mana in a pool: "WWC".</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x).Trim('{', '}'), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    /// <summary>What tapping it by hand puts into an empty pool.</summary>
    static string Yields(Game game, ObjectId id, string color = "")
    {
        var who = game.State.Object(id).Controller;
        game.TapsForManaByHand = [who];
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == id && (color == "" || x.Color is { } c && ManaCost.Symbol(c).Contains(color))), who);
        game.TapsForManaByHand = [];
        return Pooled(game, who);
    }

    static ObjectId Token(Game game, string name = "Token", PlayerId? of = null, int power = 1, int toughness = 1, string type = "Bear") => Put(game, Body(name, power, toughness, type, "") with { IsToken = true }, of ?? P0);

    static ObjectId Wonder(Game game, PlayerId? of = null, string name = "Wonder") => Put(game, Thing(name, "", "Land"), of ?? P0);

    static void Poison(Game game, PlayerId who, int count = 1) => game.Emit(new PoisonChanged(who, count));

    /// <summary>Where each is, "Gone" for a token that has left.</summary>
    static string Places(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => game.State.Object(x) is { } there ? there.Zone.ToString() : "Gone"));

    static int Happened<T>(Game game, Func<T, bool> which = null) => game.Log.OfType<T>().Count(x => which?.Invoke(x) ?? true);

    /// <summary>Puts this many creature cards (or others) into a graveyard.</summary>
    static void Bury(Game game, int count, PlayerId? of = null, params string[] types)
    {
        for (var i = 0; i < count; i++) Grave(game, Thing("Husk", "{1}", types.Length == 0 ? ["Creature"] : types), of);
    }

    static ObjectId[] Stones(Game game, int count) => [.. Enumerable.Range(0, count).Select(_ => Stone(game))];

    static void Energy(Game game, int count) => game.Emit(new EnergyChanged(P0, count));

    /// <summary>A spell of the other player's that does nothing but aim at what this names, cast and resolved.</summary>
    static ObjectId Aimed(Game game, string spell = "Shock") => Cast(game, spell, P1);

    /// <summary>A turn after this one, taken as an extra one where that is due, and up to its main phase.</summary>
    static void Extra(Game game)
    {
        var who = game.ExtraTurns.Pop();
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, who, true));
        foreach (var step in new[] { Step.Untap, Step.Upkeep, Step.Draw, Step.Main1 }) Go(game, step);
    }

    /// <summary>A land comes onto the battlefield.</summary>
    static ObjectId Landfall(Game game, string name = "Plains", PlayerId? of = null) => Come(game, Named(name), of ?? P0);

    /// <summary>One lands of each of these types is there.</summary>
    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names) Tire(game, Put(game, Named(name), P0));
    }

    static GameObject Emblem(Game game) => Assert.Single(game.State.Emblems);

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static void Set(Game game, ObjectId walker, int loyalty) => game.Emit(new CountersChanged(walker, "loyalty", loyalty - Loyalty(game, walker)));

    /// <summary>
    /// Activates the loyalty ability with these words by its change, in a new turn if this one's is used, and sees that its loyalty changes by that, and that one less isn't enough.
    /// </summary>
    static void Loyal(Game game, ObjectId walker, int change, string words = "", int with = 0, bool settle = true)
    {
        if (with > 0) Set(game, walker, with);
        List<ActivateAbility> Offered() => Abilities(game, walker).Where(x => x.Text.StartsWith($"[{change:+#;-#;0}]") && x.Text.Contains(words, StringComparison.OrdinalIgnoreCase)).ToList();
        if (Abilities(game, walker).Count == 0) Turn(game, P0);
        var before = Loyalty(game, walker);
        if (change < 0)
        {
            Set(game, walker, -change - 1);
            Assert.Empty(Offered());
            Set(game, walker, before);
        }
        game.Take(Assert.Single(Offered()), P0);
        Assert.Equal(before + change, Loyalty(game, walker));
        if (settle)
            Settle(game);
    }

    static ObjectId Walker(Game game, string name = "Walker", PlayerId? of = null, string cost = "{2}", int loyalty = 9) => Put(game, Thing(name, cost, "Planeswalker") with { Loyalty = loyalty }, of ?? P0);

    [Theory]
    [InlineData("Stone|Rock|Foe", 1, 2, 0)]
    [InlineData("Stone|Rock|Foe|Other", 2, 2, 0)]
    [InlineData("Stone|Foe|Other", 1, 1, 1)]
    [InlineData("Foe|Other", 0, 0, 2)]
    public void Nyssa_of_Traken_gives_up_artifacts_to_tap_and_draw(string wants, int tapped, int drawn, int left)
    {
        var game = Start(new Do(wants, few: true));
        Stone(game);
        Stone(game, name: "Rock");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Nyssa of Traken", "{3}{U}");
        for (var i = 0; i < 9; i++) Held(game, "Forest");
        Declare(game, it);
        Assert.Equal((tapped, 9 + drawn, left), (new[] { foe, other }.Count(x => Tapped(game, x)), Hand(game), On(game, "Stone") + On(game, "Rock")));
        Turn(game, P1);
        Assert.Equal(9 + drawn, Hand(game));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(2, 1)]
    public void Alpharael_Stonechosen_wards_with_a_card_at_random(int cards, int toughness)
    {
        var game = Start(null, new Do("Alpharael, Stonechosen"));
        var it = Play(game, "Alpharael, Stonechosen", "{3}{B}{B}");
        for (var i = 0; i < cards; i++) Held(game, "Forest", P1);
        Aimed(game);
        Assert.Equal((toughness, Math.Max(0, cards - 1)), (3 - Damage(game, it), Hand(game, P1)));
        Assert.DoesNotContain(Of(game, P1).Asked.OfType<ChooseTargets>(), x => x.Prompt.Contains("discard", StringComparison.OrdinalIgnoreCase));

    }

    [Theory]
    [InlineData("nothing", 15)]
    [InlineData("land", 15)]
    [InlineData("creature", 7)]
    [InlineData("warp", 7)]
    public void Alpharael_Stonechosen_takes_half_of_a_life_where_something_has_gone(string gone, int life)
    {
        var game = Start();
        var it = Come(game, Named("Alpharael, Stonechosen"));
        if (gone == "land") Dies(game, Put(game, "Plains", P1));
        if (gone == "creature") Dies(game, Foe(game));
        if (gone == "warp") As(game, "Starbreach Whale", "{1}{U}", "with warp");
        game.ChangeLife(P1, -5, "test");
        Declare(game, it);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Creature", false)]
    [InlineData("Sorcery", true)]
    [InlineData("Enchantment", true)]
    public void Saruman_of_Many_Colors_wards_with_a_spell(string type, bool hit)
    {
        var game = Start(null, new Do("Saruman of Many Colors"));
        var it = Play(game, "Saruman of Many Colors", "{3}{W}{U}{B}");
        var (card, land) = (Held(game, Trick(type: type), P1), Held(game, "Forest", P1));
        Aimed(game);
        Assert.Equal((hit ? 2 : 0, hit ? Zone.Graveyard : Zone.Hand, Zone.Hand), (Damage(game, it), In(game, card), In(game, land)));
    }

    [Fact]
    public void Saruman_of_Many_Colors_casts_what_the_second_spell_mills()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        Put(game, "Saruman of Many Colors");
        var (old, small) = (Grave(game, Trick("{3}"), P1), Grave(game, Creature("Ox", cost: "{1}"), P1));
        Deck(game, "Rune:4:Instant Lightning_Bolt".Replace("Lightning_Bolt", "Plains"), P1);
        var bolt = Grave(game, "Lightning Bolt", P1);
        Grave(game, Trick("{2}", "Enchantment", "Small"), P1);
        Spell(game, "{4}");
        Assert.Equal((4, 20), (Buried(game, P1), Life(game, P1)));
        Spell(game, "{2}");
        Assert.Equal((5, 17, Zone.Exile), (Buried(game, P1), Life(game, P1), In(game, bolt)));
        Assert.Equal("Lightning Bolt,Small", string.Join(",", Of(game).Asked.OfType<ChooseTargets>().First().Candidates.Select(x => Name(game.State, x)).Order()));
        Spell(game, "{2}");
        Assert.Equal((5, 17), (Buried(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData("hand", "{2}{2}{R}", null)]
    [InlineData("grave", "{R}{R}", "with flashback")]
    public void Conflagrate_divides_x_damage(string from, string mana, string way)
    {
        var game = Start(new Do("Foe|P1", number: 2));
        var (foe, held) = (Foe(game, 1, 1), new[] { Held(game, "Forest"), Held(game, "Forest"), Held(game, "Forest") });
        var it = from == "hand" ? Held(game, "Conflagrate") : Grave(game, "Conflagrate");
        Say(game, "damage", "1");
        As(game, it, mana, way);
        Assert.Equal((Zone.Graveyard, 19), (In(game, foe), Life(game, P1)));
        Assert.Equal(from == "hand" ? (3, Zone.Graveyard) : (1, Zone.Exile), (held.Count(x => In(game, x) == Zone.Hand), In(game, it)));
    }

    [Fact]
    public void Conflagrate_flashed_back_is_no_larger_than_the_hand()
    {
        var game = Start(new Do("P1"));
        Held(game, "Forest");
        Held(game, "Forest");
        Held(game, "Forest");
        As(game, Grave(game, "Conflagrate"), "{R}{R}", "with flashback");
        Assert.Equal((0, 17), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Razorfield_Ripper_grows_who_attacks_by_the_energy()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Razorfield Ripper", "{2}{W}");
        Declare(game, it, mine);
        Assert.Equal((1, "4/4", "2/2"), (game.P0().Energy, PT(game, it), PT(game, mine)));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal("3/3", PT(game, it));
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal((mine, false, 1), (game.State.Object(it).AttachedTo.Value, Now(game, it).IsCreature, game.P0().Energy));
        Declare(game, mine);
        Assert.Equal((2, "4/4"), (game.P0().Energy, PT(game, mine)));
    }

    [Fact]
    public void Razorfield_Ripper_is_attached_and_taken_off_for_mana_or_energy()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Put(game, "Razorfield Ripper");
        Energy(game, 2);
        Assert.False(Offered(game, it, "{1}"));
        Energy(game, 4);
        Pay(game, it);
        Assert.Equal((mine, 3, false), (game.State.Object(it).AttachedTo.Value, game.P0().Energy, Now(game, it).IsCreature));
        Pool(game, "");
        Say(game, "Choose a mode", "unattach");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((null, 0, true), (game.State.Object(it).AttachedTo, game.P0().Energy, Now(game, it).IsCreature));
    }

    [Fact]
    public void Page_Loose_Leaf_finds_a_spell_for_another_Page()
    {
        var game = Start();
        var it = Play(game, "Page, Loose Leaf", "{2}");
        Assert.Equal(("C", "0/2"), (TapsFor(game, it), PT(game, it)));
        Held(game, "Forest");
        Assert.False(Offered(game, it));
        var (page, deck) = (Held(game, "Page, Loose Leaf"), Deck(game, "Ox:3 Plains Rune:1:Sorcery Bolt:1:Instant"));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "Forest,Rune", "Ox,Plains", "Bolt"), (In(game, page), HandOf(game), Bottoms(game, 2), Tops(game, 1)));
    }

    [Theory]
    [InlineData("none", false)]
    [InlineData("Foe", false)]
    [InlineData("Mine", true)]
    [InlineData("Stone", true)]
    public void Moonsnare_Prototype_needs_another_to_tap(string with, bool pays)
    {
        var game = Start();
        var it = Play(game, "Moonsnare Prototype", "{U}");
        ObjectId? other = with switch { "Mine" => Mine(game), "Stone" => Stone(game), "Foe" => Foe(game), _ => null };
        var spell = Held(game, Trick("{1}"));
        Assert.Equal(pays, For(game, spell, ""));
        if (!pays) return;
        As(game, spell, "");
        Assert.Equal("TT", Turned(game, it, other.Value));
    }

    [Theory]
    [InlineData("top", "Rock")]
    [InlineData("bottom", "Plains")]
    public void Moonsnare_Prototype_sends_a_permanent_to_its_owners_library(string where, string top)
    {
        var game = Start(new Do("Rock", yes: where != "top"), new Do(yes: where == "top"));
        var (rock, land) = (Put(game, Thing("Rock", "{2}", "Artifact"), P1), Put(game, "Mountain", P1));
        game.Emit(new ControlChanged(rock, P0));
        var it = Held(game, "Moonsnare Prototype");

        Pay(game, it, "{4}{U}");
        Assert.Equal((Zone.Graveyard, Zone.Library, top, where == "bottom" ? "Rock" : "Plains"), (In(game, it), In(game, rock), Tops(game, 1, P1), Bottoms(game, 1, P1)));
        Assert.DoesNotContain("Mountain", Offer(game));
    }

    [Fact]
    public void Saiba_Trespassers_holds_two_creatures_down()
    {
        var game = Start(new Do("Foe|Other"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Held(game, "Saiba Trespassers");
        Pay(game, it, "{3}{U}");
        Assert.Equal((Zone.Graveyard, "TT", "Foe,Other"), (In(game, it), Turned(game, foe, other), Offer(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TT", Turned(game, foe, other));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("UU", Turned(game, foe, other));
        Turn(game, P0);
        Assert.Equal("3/5", PT(game, Play(game, "Saiba Trespassers", "{4}{U}")));
    }

    [Theory]
    [InlineData("Creature")]
    [InlineData("Planeswalker")]
    public void Loot_the_Anomaly_hits_the_harder_for_what_is_given_up(string type)
    {
        var game = Start(new Do("Other"));
        var it = Play(game, "Loot, the Anomaly", "{2}{B}");
        var other = Put(game, Thing("Other", "{2}", type) with { Loyalty = type == "Creature" ? null : 3 }, P0);
        Stone(game);
        Assert.Equal("-2/4", PT(game, it));
        Bury(game, 6);
        Assert.False(Offered(game, it));
        Bury(game, 1);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "-4/4"), (In(game, other), PT(game, it)));
        Assert.False(Offered(game, it));
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal("-2/4", PT(game, it));
        Fight(game, [it]);
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Barbarian_Ring_burns_at_threshold()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        var it = PlayLand(game, "Barbarian Ring");
        Assert.Equal("R", Yields(game, it));
        Settle(game);
        Assert.Equal((19, 20), (Life(game), Life(game, P1)));
        game.Emit(new Untapped(it));
        Bury(game, 6);
        Assert.False(Offered(game, it, "{R}", "threshold"));
        Bury(game, 1);
        Pay(game, it, "{R}{T}", "threshold");
        Assert.Equal((2, Zone.Graveyard, 19), (Damage(game, foe), In(game, it), Life(game)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Cephalid_Coliseum_turns_over_a_hand_at_threshold(string who)
    {
        var game = Start(new Do(who));
        var player = who == "P0" ? P0 : P1;
        var it = PlayLand(game, "Cephalid Coliseum");
        Assert.Equal("U", Yields(game, it));
        Settle(game);
        Assert.Equal(19, Life(game));
        game.Emit(new Untapped(it));
        Held(game, "Swamp", player);
        Bury(game, 6);
        Assert.False(Offered(game, it, "{U}", "threshold"));
        Bury(game, 1);
        var (library, buried) = (Library(game, player), Buried(game, player));
        Pay(game, it, "{U}{T}", "threshold");
        Assert.Equal((3, 1, 3 + (player == P0 ? 1 : 0)), (library - Library(game, player), Hand(game, player), Buried(game, player) - buried));
    }

    [Fact]
    public void Skirsdag_High_Priest_calls_a_Demon_once_a_creature_has_died()
    {
        var game = Start();
        var (one, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Skirsdag High Priest", "{1}{B}");
        var two = Mine(game, name: "Two");
        Assert.False(Offered(game, it));
        Dies(game, Token(game, of: P1));
        game.Emit(new Tapped(two));
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(two));
        Pay(game, it, "{T}");
        Assert.Equal(("TTU", "5/5 Black Creature Demon"), (Turned(game, one, two, foe), Made(game)));
        Assert.True(Has(game, Tokens(game).Single().Id, "Flying"));
        Turn(game, P0, Step.Untap);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("{3}", 0)]
    [InlineData("{1}", 2)]
    [InlineData("", 3)]
    public void Invasion_Submersible_rises_once_for_mana_or_helpers(string mana, int helpers)
    {
        var game = Start(new Do("Foe|Mine|Stone|Rock"));
        var foe = Foe(game);
        var it = Play(game, "Invasion Submersible", "{2}{U}");
        Assert.Equal((Zone.Hand, "Foe"), (In(game, foe), Offer(game)));
        ObjectId[] help = [Mine(game), Stone(game), Stone(game, name: "Rock")];
        Tire(game, [it, .. help[helpers..]]);
        Assert.Equal(helpers > 0, Offered(game, it, "{2}", "exhaust"));
        if (helpers == 2) Assert.False(Offered(game, it, "", "exhaust"));
        Pool(game, mana);
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("exhaust", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(("3/3 Blue Artifact Creature Vehicle", 3, "TTT"), (Looks(game, it), Counters(game, it), Turned(game, help)));
        Turn(game, P0);
        Assert.Equal("3/3 Blue Artifact Creature Vehicle", Looks(game, it));
        Assert.False(Offered(game, it, "{3}", "exhaust"));
    }

    [Fact]
    public void Dino_DNA_makes_a_Dinosaur_of_what_it_holds()
    {
        var game = Start(new Do("Serra Angel"));
        var it = Play(game, "Dino DNA", "{1}");
        var (angel, tome) = (Grave(game, "Serra Angel", P1), Grave(game, Thing("Tome", "{1}", "Artifact"), P1));
        Put(game, Creature("Lost"), P0, Zone.Exile);
        OnlyAsASorcery(game, it, "{1}", "exile target");
        Pay(game, it, "{1}{T}", "exile target");
        Assert.Equal((Zone.Exile, "Serra Angel"), (In(game, angel), Offer(game)));
        OnlyAsASorcery(game, it, "{6}", "copy");
        Pay(game, it, "{6}", "copy");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Serra Angel", "6/6 Green Creature Dinosaur", "Flying,Trample,Vigilance", "Serra Angel", Zone.Exile), (token.Card.Name, Looks(game, token.Id), Kw(game, token.Id), Offer(game), In(game, angel)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Atarka_Pummeler_lends_menace_with_eight_power(int power, bool can)
    {
        var game = Start();
        var it = Play(game, "Atarka Pummeler", "{4}{R}");
        var (mine, foe) = (Mine(game, power), Foe(game, 9, 9));
        Assert.Equal(can, Offered(game, it, "{3}{R}{R}"));
        if (!can) return;
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal((true, true, false), (Has(game, it, "Menace"), Has(game, mine, "Menace"), Has(game, foe, "Menace")));
        Turn(game, P1);
        Assert.Equal((false, false), (Has(game, it, "Menace"), Has(game, mine, "Menace")));
    }

    [Fact]
    public void Marshals_Pathcruiser_drives_itself_once()
    {
        var game = Start();
        Deck(game, "Ox:3 Rune:1:Land Island");
        var it = Play(game, "Marshals' Pathcruiser", "{3}");
        Assert.Equal(("Island", "Colorless Artifact Vehicle"), (HandOf(game), Looks(game, it)));
        var crew = Mine(game, 5);
        Pay(game, it, "", "crew");
        Assert.Equal(("T", "6/5 Colorless Artifact Creature Vehicle"), (Turned(game, crew), Looks(game, it)));
        Turn(game, P0);
        Pay(game, it, "{W}{U}{B}{R}{G}", "exhaust");
        Assert.Equal((2, "8/7 Colorless Artifact Creature Vehicle"), (Counters(game, it), Looks(game, it)));
        Turn(game, P0);
        Assert.Equal("8/7 Colorless Artifact Creature Vehicle", Looks(game, it));
        Assert.False(Offered(game, it, "{W}{U}{B}{R}{G}", "exhaust"));
    }

    [Theory]
    [InlineData("odd", false, "{1}{U}{G}", "Odd,Lone")]
    [InlineData("even", true, "{1}{W}{U}{B}{R}{G}", "Even,Zero")]
    public void Thanos_the_Mad_Titan_destroys_the_odd_or_the_even(string says, bool later, string mana, string gone)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Thanos, the Mad Titan", "{R}{W}{B}");
        Assert.Equal("4/4 Deathtouch,Lifelink", Is(game, it));
        ObjectId[] all = [Foe(game, name: "Odd", cost: "{3}"), Mine(game, name: "Lone", cost: "{G}"), Foe(game, name: "Even", cost: "{1}{G}"), Mine(game, name: "Zero", cost: "")];
        var stone = Put(game, Thing("Stone", "{3}", "Artifact"), P1);
        if (later) Turn(game, P0);
        Assert.False(Offered(game, it, mana.Replace("{1}", "{W}")));
        Pay(game, it, mana);
        Assert.Equal((gone, "6/6", Zone.Battlefield), (string.Join(",", all.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name)), PT(game, it), In(game, stone)));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{1}{W}{U}{B}{R}{G}"));
    }

    [Theory]
    [InlineData(false, "{6}")]
    [InlineData(true, "{7}{R}")]
    public void Iron_Fist_Hero_for_Hire_divides_five_damage(bool later, string mana)
    {
        var game = Start(new Do("Foe|P1", number: 2));
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Iron Fist, Hero for Hire", "{1}{R}");
        Assert.True(Has(game, it, "Trample"));
        if (later) Turn(game, P0);
        Pay(game, it, mana);
        Assert.Equal((5, 5, "7/7"), (Damage(game, foe) + 20 - Life(game, P1), Counters(game, it), PT(game, it)));
        Assert.True(Damage(game, foe) > 0 && Life(game, P1) < 20);
        Spell(game, "{1}");
        Assert.Equal("8/8", PT(game, it));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{7}{R}"));
    }

    [Theory]
    [InlineData(false, "{3}")]
    [InlineData(true, "{4}{R}")]
    public void Extremis_Elite_grows_and_burns_once(bool later, string mana)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Extremis Elite", "{1}{R}");
        if (later) Turn(game, P0);
        Pay(game, it, mana);
        Assert.Equal((2, "4/4", 19), (Counters(game, it), PT(game, it), Life(game, P1)));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{4}{R}"));
    }

    [Theory]
    [InlineData(false, "{3}{U}")]
    [InlineData(true, "{5}{U}{U}{U}")]
    public void Kang_the_Conqueror_takes_a_turn_without_powering_up(bool later, string mana)
    {
        var game = Start();
        var it = Play(game, "Kang the Conqueror", "{2}{U}{U}");
        var elite = Put(game, "Extremis Elite");
        if (later) Turn(game, P0);
        Assert.True(Has(game, it, "Flying"));
        Pay(game, it, mana);
        Assert.Equal((1, "5/6", P0), (Counters(game, it), PT(game, it), game.ExtraTurns.Single()));
        Assert.True(Offered(game, elite, "{4}{R}"));
        Extra(game);
        Assert.False(Offered(game, elite, "{4}{R}"));
        Turn(game, P1);
        Assert.True(Offered(game, elite, "{4}{R}"));
        Turn(game, P0);
        Assert.True(Offered(game, elite, "{4}{R}"));
        Assert.False(Offered(game, it, "{5}{U}{U}{U}"));
    }

    [Fact]
    public void Boom_Scholar_makes_others_exhaust_cheaper_and_lends_trample()
    {
        var game = Start(new Do(few: true), new Do(few: true));
        var it = Play(game, "Boom Scholar", "{1}{R}{G}");
        var (sub, theirs, copter, foe) = (Put(game, "Invasion Submersible"), Put(game, "Invasion Submersible", P1), Put(game, "Smuggler's Copter"), Foe(game));
        Tire(game, copter, it);
        Assert.True(Offered(game, sub, "{1}", "exhaust"));
        Tire(game, foe);
        Assert.False(Offered(game, theirs, "{1}", "exhaust", P1));
        Assert.True(Offered(game, theirs, "{2}", "exhaust", P1));
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{R}{G}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.Equal(("5/5", "True,True,True,False,False"), (PT(game, it), string.Join(",", new[] { it, sub, copter, theirs, foe }.Select(x => Has(game, x, "Trample")))));
        Turn(game, P0);
        Assert.Equal((false, 2), (Has(game, copter, "Trample"), Counters(game, it)));
        Assert.False(Offered(game, it, "{4}{R}{G}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quicksilver_Brash_Blur_may_begin_on_the_battlefield(bool yes)
    {
        IDecisionMaker[] agents = [new Do(yes: yes), new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named("Quicksilver, Brash Blur"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], agents, seed: 1, handSize: 1, shuffle: false);
        Assert.Equal((yes ? 1 : 0, yes ? 0 : 1), (On(game, "Quicksilver, Brash Blur"), Hand(game)));
    }

    [Theory]
    [InlineData(false, "{4}")]
    [InlineData(true, "{4}{R}")]
    public void Quicksilver_Brash_Blur_powers_up_to_strike_twice(bool later, string mana)
    {
        var game = Start();
        var it = Play(game, "Quicksilver, Brash Blur", "{R}");
        Assert.True(Has(game, it, "Haste"));
        if (later) Turn(game, P0);
        Pay(game, it, mana);
        Assert.Equal((1, 1), (Counters(game, it), Counters(game, it, "double strike")));
        Assert.Equal("2/2 DoubleStrike,Haste", Is(game, it));
        Turn(game, P0);
        Assert.Equal("2/2 DoubleStrike,Haste", Is(game, it));
        Assert.False(Offered(game, it, "{4}{R}"));
    }

    [Fact]
    public void Skyserpent_Seeker_finds_two_lands_once()
    {
        var game = Start();
        var it = Play(game, "Skyserpent Seeker", "{G}{U}");
        var deck = Deck(game, "Ox:3 Plains Bull:2 Island Elk:1");
        Pay(game, it, "{4}");
        Assert.Equal(("Battlefield,Battlefield", "TT", "Bull,Ox", "Elk", 1), (Places(game, deck[1], deck[3]), Turned(game, deck[1], deck[3]), Bottoms(game, 2), Tops(game, 1), Counters(game, it)));
        Assert.Equal("2/2 Deathtouch,Flying", Is(game, it));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{4}"));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Glistening_Sphere_gives_three_mana_against_the_corrupted(int poison, bool three)
    {
        var game = Start();
        Poison(game, P1, poison);
        var it = Play(game, "Glistening Sphere", "{3}");
        Assert.Equal((true, poison + 1), (Tapped(game, it), game.P1().Poison));
        Assert.Equal("BGRUW", TapsFor(game, it));
        Assert.True(For(game, Held(game, Trick("{G}")), ""));
        Assert.Equal(three, For(game, Held(game, Trick("{R}{R}{R}")), ""));
        Assert.False(For(game, Held(game, Trick("{R}{R}{G}")), ""));
        if (!three) return;
        As(game, Trick("{U}{U}{U}"), "");
        Assert.True(Tapped(game, it));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Brotherhood_Scribe_makes_energy_with_metalcraft(int stones, bool can)
    {
        var game = Start();
        var it = Play(game, "Brotherhood Scribe", "{1}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Stones(game, stones);
        Stone(game, P1);
        Assert.Equal(can, Offered(game, it));
        if (!can) return;
        Pay(game, it, "{T}");
        Assert.Equal((1, "2/4 3/3 2/2"), (game.P0().Energy, PTs(game, it, mine, foe)));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal((2, "1/3 2/2 2/2"), (game.P0().Energy, PTs(game, it, mine, foe)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Dragon_Grip_comes_at_any_time_beside_a_strong_creature(int power, bool quick)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, power);
        Foe(game, 5, 5);
        var card = Held(game, "Dragon Grip");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(quick, For(game, card, "{2}{R}"));
        Begin(game, Step.Main1);
        Assert.True(For(game, card, "{2}{R}"));
        if (quick) Begin(game, Step.Upkeep, P1);
        As(game, card, "{2}{R}");
        Assert.Equal((mine, $"{power + 2}/2 FirstStrike"), (game.State.Object(card).AttachedTo.Value, Is(game, mine)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    public void To_the_Slaughter_takes_a_creature_and_a_planeswalker_at_delirium(int types, int gone)
    {
        var game = Start(new Do("P1"), new Do("Foe|Walker"));
        foreach (var type in new[] { "Artifact", "Land", "Sorcery", "Instant" }.Take(types)) Bury(game, 1, null, type);
        Bury(game, 1, null, "Artifact");
        ObjectId[] all = [Foe(game), Put(game, Thing("Walker", "{2}", "Planeswalker") with { Loyalty = 3 }, P1)];
        var (other, stone) = (Foe(game, name: "Other"), Stone(game, P1));
        Play(game, "To the Slaughter", "{2}{B}");
        Assert.Equal((gone, "Battlefield,Battlefield"), (all.Count(x => In(game, x) == Zone.Graveyard), Places(game, other, stone)));
        Assert.Contains("Foe", Offer(game, "", P1));
    }

    [Fact]
    public void To_the_Slaughter_at_delirium_takes_what_there_is()
    {
        var game = Start(new Do("P1"));
        foreach (var type in new[] { "Artifact", "Land", "Sorcery", "Creature" }) Bury(game, 1, null, type);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Play(game, "To the Slaughter", "{2}{B}");
        Assert.Single(new[] { foe, other }, x => In(game, x) == Zone.Graveyard);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Courageous_Resolve_keeps_from_losing_at_five_life(int life, bool saved)
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        game.ChangeLife(P0, life - 20, "test");
        game.ChangeLife(P1, 40, "test");
        Put(game, "Test of Endurance", P1);
        var hand = Hand(game);
        Play(game, "Courageous Resolve", "{2}{W}");
        Assert.Equal(hand + 1, Hand(game));
        Fight(game, [mine], (foe, mine));
        Assert.Null(game.State.Object(foe).Blocking);
        Assert.Equal(58, Life(game, P1));
        Cast(game, "Shock", P1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Damage(game, mine)));
        Assert.DoesNotContain("Mine", Offer(game, "", P1));
        Hit(game, foe, P0, 3, false);
        Assert.Equal(saved ? 5 : 3, Life(game));
        if (!saved) return;
        Poison(game, P0, 10);
        Begin(game, Step.Upkeep, P1);
        Assert.False(game.State.Over);
        Begin(game, Step.Main1);
        Turn(game, P1);
        Settle(game);
        Assert.True(game.State.Over);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Courageous_Resolve_lets_no_opponent_win_at_five_life(int life, bool saved)
    {
        var game = Start(new Do(few: true));
        game.ChangeLife(P0, life - 20, "test");
        game.ChangeLife(P1, 40, "test");
        Put(game, "Test of Endurance", P1);
        Play(game, "Courageous Resolve", "{2}{W}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(!saved, game.State.Over);
    }

    [Theory]
    [InlineData(2, 20)]
    [InlineData(3, 16)]
    public void Molten_Psyche_burns_for_the_cards_drawn(int stones, int life)
    {
        var game = Start();
        Stones(game, stones);
        Draws(game, 1, P1);
        Held(game, "Swamp", P1);
        Held(game, "Swamp", P1);
        Held(game, "Mountain");
        Play(game, "Molten Psyche", "{1}{R}{R}");
        Assert.Equal((1, 3, 20, life), (Hand(game), Hand(game, P1), Life(game), Life(game, P1)));
        Assert.Equal((40, 39), (Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(3, 18)]
    [InlineData(4, 16)]
    public void Craters_Claws_deals_two_more_beside_a_strong_creature(int power, int life)
    {
        var game = Start(new Do("P1", number: 2));
        Mine(game, power);
        Foe(game, 6, 6);
        As(game, "Crater's Claws", "{2}{R}");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "BBB")]
    public void Dark_Petition_gives_mana_with_spell_mastery(int spells, string mana)
    {
        var game = Start(new Do("Murder"));
        Bury(game, spells, null, "Instant");
        Bury(game, 2);
        var murder = Top(game, "Murder");
        Deck(game, "Ox:3 Bull:2");
        Play(game, "Dark Petition", "{3}{B}{B}");
        Assert.Equal((Zone.Hand, mana), (In(game, murder), Pooled(game)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Gideons_Phalanx_is_indestructible_with_spell_mastery(int spells, bool hard)
    {
        var game = Start();
        Bury(game, spells, null, "Sorcery");
        Bury(game, 1);
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Gideon's Phalanx", "{5}{W}{W}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("2/2 White Creature Knight", 4)), Made(game));
        Assert.All(Tokens(game), x => Assert.Equal((true, hard), (Has(game, x.Id, "Vigilance"), Has(game, x.Id, "Indestructible"))));
        Assert.Equal((hard, false), (Has(game, mine, "Indestructible"), Has(game, foe, "Indestructible")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Theory]
    [InlineData(1, "Battlefield,Graveyard,Graveyard")]
    [InlineData(2, "Battlefield,Battlefield,Graveyard")]
    public void Dark_Dabbling_shields_the_others_with_spell_mastery(int spells, string after)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Bury(game, spells, null, "Instant");
        Bury(game, 1);
        Play(game, "Dark Dabbling", "{2}{B}");
        Assert.Equal(1, Hand(game));
        Cast(game, "Day of Judgment");
        Assert.Equal((after, true), (Places(game, mine, other, foe), Tapped(game, mine)));
    }

    [Theory]
    [InlineData(6, "BBB")]
    [InlineData(7, "BBBBB")]
    public void Cabal_Ritual_gives_two_more_at_threshold(int cards, string mana)
    {
        var game = Start();
        Bury(game, cards);
        Play(game, "Cabal Ritual", "{1}{B}");
        Assert.Equal(mana, Pooled(game));
    }

    [Theory]
    [InlineData(6, false, 16)]
    [InlineData(7, false, 14)]
    [InlineData(6, true, 20)]
    [InlineData(7, true, 14)]
    public void Lightning_Surge_cant_be_prevented_at_threshold(int cards, bool shielded, int life)
    {
        var game = Start(new Do("P1"));
        Bury(game, cards);
        if (shielded) Cast(game, "Safe Passage", P1);
        Play(game, "Lightning Surge", "{3}{R}{R}");
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Lightning_Surge_hits_a_creature_from_the_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9);
        Bury(game, 6);
        var it = Grave(game, "Lightning Surge");
        As(game, it, "{5}{R}{R}", "with flashback");
        Assert.Equal((4, Zone.Exile), (Damage(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 3)]
    public void Far_Wanderings_finds_three_lands_at_threshold(int cards, int lands)
    {
        var game = Start();
        Bury(game, cards);
        Deck(game, "Rune:0:Land Ox:3");
        Play(game, "Far Wanderings", "{2}{G}");
        Assert.Equal((lands, 42 - lands), (On(game, "Forest"), Library(game)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData(6, "")]
    [InlineData(7, "1/1 White Creature Spirit, 1/1 White Creature Spirit")]
    public void Kirtars_Wrath_leaves_two_Spirits_at_threshold(int cards, string made)
    {
        var game = Start();
        Bury(game, cards);
        var (mine, bones, stone) = (Mine(game), Put(game, "Drudge Skeletons", P1), Stone(game));
        Use(game, bones, by: P1);
        Play(game, "Kirtar's Wrath", "{4}{W}{W}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", made), (Places(game, mine, bones, stone), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(1, "Battlefield,Battlefield", 2)]
    [InlineData(0, "Graveyard,Graveyard", 0)]
    public void Twinstrike_destroys_hellbent(int held, string after, int damage)
    {
        var game = Start(new Do("Foe|Other"));
        var (foe, other, third) = (Foe(game, 5, 5), Foe(game, 5, 5, "Other"), Foe(game, name: "Third"));
        for (var i = 0; i < held; i++) Held(game, "Forest");
        Play(game, "Twinstrike", "{3}{B}{R}");
        Assert.Equal((after, damage, damage, 0), (Places(game, foe, other), Damage(game, foe), Damage(game, other), Damage(game, third)));
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(0, 17)]
    public void Demonfire_cant_be_stopped_hellbent(int held, int life)
    {
        foreach (var how in new[] { "Cancel", "Safe Passage" })
        {
            var game = Start(new Do("P1", number: 3), new Do("Demonfire"));
            for (var i = 0; i < held; i++) Held(game, "Forest");
            if (how == "Safe Passage") Cast(game, how, P1);
            As(game, "Demonfire", "{3}{R}", settle: false);
            if (how == "Cancel") Cast(game, how, P1, settle: false);
            Settle(game);
            Assert.Equal(life, Life(game, P1));
        }
    }

    [Theory]
    [InlineData(2, Zone.Exile)]
    [InlineData(4, Zone.Battlefield)]
    public void Demonfire_exiles_what_would_die(int toughness, Zone after)
    {
        var game = Start(new Do("Foe", number: 3));
        var (foe, other) = (Foe(game, 2, toughness), Foe(game, name: "Other"));
        As(game, "Demonfire", "{3}{R}");
        Assert.Equal(after, In(game, foe));
        Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, other));
        if (after == Zone.Exile) return;
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(1, "Opt,Opt")]
    [InlineData(0, "Murder")]
    public void Infernal_Tutor_finds_the_same_or_anything_hellbent(int held, string after)
    {
        var game = Start(new Do("Murder|Opt"));
        for (var i = 0; i < held; i++) Held(game, "Opt");
        Top(game, "Opt");
        Top(game, "Murder");
        Play(game, "Infernal Tutor", "{1}{B}");
        Assert.Equal((after, 41), (HandOf(game), Library(game)));
        if (held > 0) Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Any(o => game.State.Object(o).Zone == Zone.Hand));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Admirals_Order_is_cheap_after_an_attack(bool attacked)
    {
        var game = Start(new Do("Trick"));
        var mine = Mine(game);
        if (attacked) Fight(game, [mine]);
        Begin(game, Step.Main2);
        var theirs = Spell(game, "{3}", by: P1, settle: false);
        var it = Held(game, "Admiral's Order");
        Assert.Equal(attacked, For(game, it, "{U}"));
        if (!attacked) Assert.False(For(game, it, "{U}{U}"));
        As(game, it, attacked ? "{U}" : "{1}{U}{U}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, 1), (In(game, theirs), In(game, it), Happened<Countered>(game)));
    }

    [Theory]
    [InlineData("{2}{B}{B}{B}", 4)]
    [InlineData("{3}{B}{B}", 0)]
    public void Cauldrons_Gift_mills_for_three_black(string mana, int milled)
    {
        var game = Start(new Do("Fish"));
        Deck(game, "Fish:5 Bull:2 Elk:1 Cow:1");
        var old = Grave(game, Creature("Ox"));
        As(game, "Cauldron's Gift", mana);
        Assert.Equal((44 - milled, milled > 0 ? 1 : 0, milled > 0 ? Zone.Graveyard : Zone.Battlefield), (Library(game), On(game, "Fish"), In(game, old)));
        Assert.Equal((1, "3/3"), (Counters(game, game.Find(milled > 0 ? "Fish" : "Ox", Zone.Battlefield).Id), PT(game, game.Find(milled > 0 ? "Fish" : "Ox", Zone.Battlefield).Id)));
    }

    [Fact]
    public void Cauldrons_Gift_may_return_nothing()
    {
        var game = Start(new Do(few: true, yes: false));
        var old = Grave(game, Creature("Ox"));
        As(game, "Cauldron's Gift", "{4}{B}");
        Assert.Equal(Zone.Graveyard, In(game, old));
    }

    [Theory]
    [InlineData("shield", 1, 0)]
    [InlineData("+1/+1", 0, 1)]
    public void Contractual_Safeguard_shares_a_kind_of_counter(string kind, int shields, int growth)
    {
        var game = Start(new Do("Mine", says: kind));
        var (mine, other, third, foe) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Third"), Foe(game));
        Count(game, mine, "+1/+1", 2);
        Play(game, "Contractual Safeguard", "{2}{W}");
        Assert.Equal(($"1,{shields},{shields},0", $"2,{growth},{growth},0"), (Counted(game, "shield", mine, other, third, foe), Counted(game, "+1/+1", mine, other, third, foe)));
        Cast(game, "Day of Judgment");
        Assert.Equal(("Battlefield," + (shields > 0 ? "Battlefield" : "Graveyard"), 0), (Places(game, mine, other), Counters(game, mine, "shield")));
    }

    [Fact]
    public void Contractual_Safeguard_gives_no_shield_outside_the_main_phase()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Count(game, other, "+1/+1", 2);
        Begin(game, Step.Upkeep);
        Play(game, "Contractual Safeguard", "{2}{W}");
        Assert.Equal(("0,0", "1,2"), (Counted(game, "shield", mine, other), Counted(game, "+1/+1", mine, other)));
    }

    [Theory]
    [InlineData(false, "Ox")]
    [InlineData(true, "Ox,Plains")]
    public void Follow_the_Lumarets_takes_two_after_life_gained(bool gained, string hand)
    {
        var game = Start(new Do("Ox|Plains|Elk"));
        if (gained) Gain(game, 1);
        Deck(game, "Rune:1:Sorcery Ox:3 Plains Stone:2:Artifact Elk:1");
        Play(game, "Follow the Lumarets", "{1}{G}");
        Assert.Equal((hand, "Elk"), (HandOf(game), Tops(game, 1)));
        Assert.Equal(gained ? "Rune,Stone" : "Plains,Rune,Stone", Bottoms(game, gained ? 2 : 3));
    }

    [Fact]
    public void Slimefoots_Survey_finds_two_lands_with_basic_types_and_looks_at_x()
    {
        var game = Start(new Do("Steam Vents|Swamp|Bull"));
        Lands(game, "Forest", "Forest");
        Top(game, Thing("Waste", "", "Land"));
        var (vents, swamp) = (Top(game, "Steam Vents"), Top(game, "Swamp"));
        Play(game, "Slimefoot's Survey", "{4}{G}");
        Assert.Equal(("Battlefield,Battlefield", "TT"), (Places(game, vents, swamp), Turned(game, vents, swamp)));
        Assert.DoesNotContain("Waste", Of(game).Asked.OfType<ChooseTargets>().First(x => x.Candidates.Any(c => Name(game.State, c) == "Swamp")).Candidates.Select(x => Name(game.State, x)));
        Assert.Equal(4, Of(game).Asked.OfType<ChooseTargets>().Last().Candidates.Count);
    }

    [Fact]
    public void Slimefoots_Survey_keeps_one_of_x_on_top()
    {
        var game = Start(new Do("Keep"));
        Lands(game, "Swamp", "Island", "Plains");
        foreach (var id in game.State.Player(P0).Library) game.MoveToZone(id, Zone.Exile);
        Deck(game, "Ox:3 Bull:2 Keep:1");
        Play(game, "Slimefoot's Survey", "{4}{G}");
        Assert.Equal(("Keep", "Bull,Ox"), (Tops(game, 1), Bottoms(game, 2)));
    }

    [Theory]
    [InlineData("Foe", "Foe", "Graveyard")]
    [InlineData("Foe", "Stone", "both")]
    public void Councils_Judgment_exiles_what_gets_the_votes(string mine, string theirs, string what)
    {
        var game = Start(new Do(mine), new Do(theirs));
        var (own, foe, stone, land) = (Mine(game), Put(game, Creature("Foe") with { Keywords = ["Hexproof"] }, P1), Stone(game, P1), Put(game, "Plains", P1));
        var other = Foe(game, name: "Other");
        Play(game, "Council's Judgment", "{1}{W}{W}");
        Assert.Equal((Zone.Exile, what == "both" ? Zone.Exile : Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, stone), In(game, other)));
        Assert.Equal(("Foe,Other,Stone", "Foe,Other,Stone"), (Offer(game, "vote"), Offer(game, "vote", P1)));
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    public void The_Ancient_One_waits_for_eight_permanent_cards(int cards, bool can)
    {
        var game = Start(new Do("Ox|P1"));
        Bury(game, cards);
        Bury(game, 3, null, "Instant");
        var it = Play(game, "The Ancient One", "{U}{B}");
        Assert.Equal(("8/8", can ? "The Ancient One" : ""), (PT(game, it), Declare(game, it)));
        Turn(game, P1);
        var foe = Foe(game);
        game.Emit(new Untapped(it));
        Declare(game, foe);
        Assert.Equal(can ? "The Ancient One" : "", Blocks(game, (it, foe)));
    }

    [Theory]
    [InlineData("Ox:3", 3)]
    [InlineData("Plains", 0)]
    public void The_Ancient_One_mills_by_the_card_discarded(string card, int milled)
    {
        var game = Start(new Do("Ox|P1"));
        var it = Put(game, "The Ancient One");
        Deck(game, card);
        Pay(game, it, "{2}{U}{B}");
        Assert.Equal((0, 1, milled, 40 - milled), (Hand(game), Buried(game), Buried(game, P1), Library(game, P1)));
    }

    [Theory]
    [InlineData("", "{16}", "{10}")]
    [InlineData("Forest Island Swamp Forest", "{10}", "{4}")]
    [InlineData("Forest Island Swamp Plains Mountain", "{6}", "")]
    public void Draco_costs_less_for_each_basic_land_type(string lands, string cost, string upkeep)
    {
        foreach (var pays in new[] { true, false })
        {
            var game = Start(new Do(yes: pays));
            Lands(game, lands.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            var it = Play(game, "Draco", cost);
            Assert.Equal("9/9 Flying", Is(game, it));
            Pool(game, upkeep);
            Begin(game, Step.Upkeep);
            Assert.Equal((pays ? Zone.Battlefield : Zone.Graveyard, pays ? 0 : game.P0().Pool.Total), (In(game, it), game.P0().Pool.Total));
            if (upkeep == "") continue;
            Pool(game, TooLittle(upkeep).First());
            Begin(game, Step.Upkeep);
            Assert.Equal(Zone.Graveyard, In(game, it));
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Puresteel_Paladin_equips_for_nothing_with_metalcraft(int stones, bool free)
    {
        var game = Start(new Do("Mine"));
        var (mine, it) = (Mine(game), Play(game, "Puresteel Paladin", "{W}{W}"));
        Stones(game, stones);
        Assert.Equal(0, Hand(game));
        var sword = Play(game, "Short Sword", "{1}");
        Assert.Equal(1, Hand(game));
        Come(game, Named("Short Sword"), P1);
        Assert.Equal(1, Hand(game));
        Assert.Equal(free, Offered(game, sword));
        Assert.True(Offered(game, sword, "{1}"));
        if (!free) return;
        Assert.Equal(2, Abilities(game, sword).Count);
        Pool(game, "");
        game.Take(Abilities(game, sword).Single(), P0);
        Settle(game);
        Assert.Equal((mine, "3/3"), (game.State.Object(sword).AttachedTo.Value, PT(game, mine)));
    }

    [Fact]
    public void Puresteel_Paladin_may_draw_no_card()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Puresteel Paladin");
        Play(game, "Short Sword", "{1}");
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData("Forest", "Forest", false)]
    [InlineData("Forest Island", "Island", false)]
    [InlineData("Forest", "Island", true)]
    [InlineData("", "Forest", true)]
    public void Magnigoth_Treefolk_walks_by_its_lands(string mine, string theirs, bool stopped)
    {
        var game = Start();
        var it = Play(game, "Magnigoth Treefolk", "{4}{G}");
        Lands(game, mine.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Put(game, theirs, P1);
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal(("2/6", stopped ? "Foe" : ""), (PT(game, it), Blocks(game, (foe, it))));
    }

    [Theory]
    [InlineData(1, "Foe")]
    [InlineData(2, "")]
    public void Etched_Champion_is_protected_from_colors_with_metalcraft(int stones, string blocks)
    {
        var game = Start(null, new Do("Etched Champion"));
        var it = Play(game, "Etched Champion", "{3}");
        Stones(game, stones);
        var (foe, golem) = (Foe(game), Foe(game, 1, 1, "Golem", "Golem", "{3}"));
        Declare(game, it);
        Assert.Equal(blocks, Blocks(game, (foe, it)));
        game.Emit(new CombatEnded());
        Combat(game, Step.Main2, []);
        game.Emit(new Untapped(it));
        Assert.Equal("Golem", Declare(game, it) == "Etched Champion" ? Blocks(game, (golem, it)) : "");
        Aimed(game);
        Assert.Equal(stones == 2 ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (stones < 2) return;
        Aimed(game, "Scour from Existence");
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("nothing", 18, 0, 2)]
    [InlineData("mine", 16, 4, 2)]
    [InlineData("theirs", 18, 0, 2)]
    public void Aether_Revolt_adds_two_to_noncombat_damage(string gone, int life, int big, int own)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Aether Revolt", "{2}{R}{R}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        if (gone != "nothing") Dies(game, gone == "mine" ? Stone(game) : Stone(game, P1));
        Cast(game, "Attune with Aether");
        Assert.Equal((2, life), (game.P0().Energy, Life(game, P1)));
        Hit(game, mine, foe, 2);
        Assert.Equal(big == 4 ? 4 : 2, Damage(game, foe));
        Hit(game, it, mine, 2);
        Assert.Equal(own, Damage(game, mine));
        Hit(game, foe, P0, 2, false);
        Fight(game, [mine]);
        Assert.Equal((18, life - 2), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, "3/5", "")]
    [InlineData(3, "5/7", "Spire Serpent")]
    public void Spire_Serpent_attacks_with_metalcraft(int stones, string size, string attacks)
    {
        var game = Start();
        var it = Play(game, "Spire Serpent", "{4}{U}");
        Stones(game, stones);
        Stone(game, P1);
        Assert.Equal((size, true, attacks), (PT(game, it), Has(game, it, "Defender"), Declare(game, it)));
    }

    [Theory]
    [InlineData(6, "2/3", false)]
    [InlineData(7, "5/3", true)]
    public void Otarian_Juggernaut_must_attack_at_threshold(int cards, string size, bool must)
    {
        var game = Start();
        var it = Play(game, "Otarian Juggernaut", "{4}");
        Bury(game, cards);
        Bury(game, 2, P1);
        var wall = Foe(game, 0, 9, "Wall", "Wall");
        Assert.Equal((size, must ? "Otarian Juggernaut" : ""), (PT(game, it), Declare(game)));
        if (!must) return;
        Assert.Equal("", Blocks(game, (wall, it)));
        Strike(game);
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("discard")]
    [InlineData("sacrifice")]
    public void Souls_of_the_Lost_grow_with_the_permanent_cards_buried(string how)
    {
        var game = Start(new Do("Ox|Stone", says: how));
        Bury(game, 2);
        Bury(game, 1, null, "Instant");
        Bury(game, 1, P1);
        ObjectId paid = how == "discard" ? Held(game, Creature("Ox")) : Stone(game);
        var it = Play(game, "Souls of the Lost", "{1}{B}");
        Assert.Equal((Zone.Graveyard, "3/4"), (In(game, paid), PT(game, it)));
        Dies(game, Mine(game));
        Assert.Equal("4/5", PT(game, it));
        Dies(game, it);
        Assert.Equal("5/6", PT(game, it));
    }

    [Fact]
    public void Souls_of_the_Lost_want_something_given_up()
    {
        var game = Start();
        Assert.False(Castable(game, Held(game, "Souls of the Lost"), "{1}{B}"));
    }

    [Fact]
    public void Omnath_Locus_of_the_Void_keeps_mana_as_colorless()
    {
        var game = Start();
        var it = Play(game, "Omnath, Locus of the Void", "{7}");
        Assert.Equal("6/6", PT(game, it));
        Landfall(game);
        Assert.Equal(("CC", "8/8"), (Pooled(game), PT(game, it)));
        Landfall(game, of: P1);
        Assert.Equal("CC", Pooled(game));
        Pool(game, "{G}{R}");
        Go(game, Step.BeginCombat);
        Assert.Equal(("CC", "8/8"), (Pooled(game), PT(game, it)));
        Turn(game, P1);
        Assert.Equal(("CC", "8/8"), (Pooled(game), PT(game, it)));
        Dies(game, it);
        Turn(game, P0);
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData(true, "3/2 Colorless Creature Eldrazi Horror")]
    [InlineData(false, "")]
    public void Extricator_of_Sin_may_trade_a_permanent_for_a_Horror(bool yes, string made)
    {
        var game = Start(new Do("Stone", yes: yes));
        var (stone, land) = (Stone(game), Put(game, "Plains"));
        Tire(game, land);
        Play(game, "Extricator of Sin // Extricator of Flesh", "{2}{W}");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield, made), (In(game, stone), In(game, land), Made(game)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Extricator_of_Sin_turns_at_delirium_and_trades_creatures(int types, bool turned)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Extricator of Sin // Extricator of Flesh");
        foreach (var type in new[] { "Artifact", "Land", "Sorcery", "Instant" }.Take(types)) Bury(game, 2, null, type);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("0/3", PT(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal(turned ? "3/5 Colorless Creature Eldrazi Horror" : "0/3 White Creature Cleric Human", Looks(game, it));
        if (!turned) return;
        Begin(game, Step.Main1);
        Assert.True(Has(game, it, "Vigilance"));
        Assert.False(Offered(game, it, "{2}"));
        var mine = Mine(game);
        Assert.False(Has(game, mine, "Vigilance"));
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, "3/2 Colorless Creature Eldrazi Horror"), (In(game, mine), Made(game)));
        Assert.True(Has(game, Tokens(game).Single().Id, "Vigilance"));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{2}"));
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(8, 1)]
    public void Starving_Revenant_drains_for_cards_drawn_at_eight(int cards, int drained)
    {
        var game = Start(new Do(few: true));
        Bury(game, cards);
        Bury(game, 2, null, "Instant");
        Deck(game, "Ox:3 Bull:2");
        var it = Play(game, "Starving Revenant", "{2}{B}{B}");
        Assert.Equal(("2", "4/4"), (Surveiled(game), PT(game, it)));
        var kept = 2 - (Buried(game) - cards - 2);
        Assert.Equal((kept, 20 - 3 * kept + drained * kept, 20 - drained * kept), (Hand(game), Life(game), Life(game, P1)));
        var (life, theirs) = (Life(game), Life(game, P1));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((life + 2 * drained, theirs - 2 * drained), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void The_Everflowing_Well_turns_at_eight_permanent_cards(int cards, bool turned)
    {
        var game = Start(new Do("Stone"));
        Bury(game, cards);
        Deck(game, "Ox:3 Bull:2 Elk:1 Cow:1");
        var it = Play(game, "The Everflowing Well // The Myriad Pools", "{2}{U}");
        Assert.Equal(("Cow,Elk", cards + 2), (HandOf(game), Buried(game)));
        Begin(game, Step.Upkeep, P1);
        Assert.False(game.State.Object(it).Transformed);
        Begin(game, Step.Upkeep);
        Assert.Equal(turned ? "Colorless Artifact Land" : "Blue Artifact", Looks(game, it));
        if (!turned) return;
        Begin(game, Step.Main1);
        Assert.Equal("U", TapsFor(game, it));
        var stone = Stone(game);
        As(game, Creature("Whale", 7, 7, "Whale", "{U}"), "");
        Assert.Equal(("7/7 Blue Creature Whale", 2), (Looks(game, stone), On(game, "Whale")));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, stone));
        Turn(game, P0);
        As(game, Creature("Crab", 1, 1, "Crab", "{U}"), "{U}");
        Assert.Equal("Colorless Artifact", Looks(game, stone));
    }

    [Theory]
    [InlineData("nothing", 0)]
    [InlineData("stone", 0)]
    [InlineData("token", 1)]
    public void Seance_Board_counts_the_ends_of_turns_with_a_death(string died, int counters)
    {
        var game = Start();
        var it = Play(game, "Séance Board", "{2}");
        if (died == "stone") Dies(game, Stone(game));
        if (died == "token") Dies(game, Token(game, of: P1));
        Begin(game, Step.End, P1);
        Assert.Equal(counters, Counters(game, it, "soul"));
        if (counters == 0) return;
        Count(game, it, "soul", 1);
        Assert.False(For(game, Held(game, Creature("Ox", cost: "{R}{R}")), ""));
        Assert.False(For(game, Held(game, Trick("{R}{R}{R}")), ""));
        Assert.False(For(game, Held(game, Trick("{R}{G}")), ""));
        Begin(game, Step.Main1);
        Assert.False(For(game, Held(game, Creature("Ox", cost: "{R}{R}")), ""));
        Assert.True(For(game, Held(game, Creature("Imp", type: "Demon", cost: "{R}{R}")), ""));
        Assert.True(For(game, Held(game, Creature("Ghost", type: "Spirit", cost: "{W}{W}")), ""));
        Assert.False(For(game, Held(game, Trick("{R}{G}")), ""));
        Assert.False(For(game, Held(game, Trick("{R}{R}{R}")), ""));
        Assert.True(For(game, Held(game, Trick("{U}{U}", "Instant")), ""));
        As(game, Trick("{R}{R}"), "");
        Assert.True(Tapped(game, it));
    }

    [Theory]
    [InlineData("Ox:3", true, true, "Battlefield")]
    [InlineData("Plains", true, true, "Battlefield")]
    [InlineData("Ox:3", true, false, "bottom")]
    [InlineData("Rune:1:Instant", true, true, "bottom")]
    [InlineData("Ox:3", false, true, "top")]
    public void Aid_from_the_Cowl_helps_after_a_loss(string card, bool lost, bool enters, string where)
    {
        var game = Start(new Do(no: enters ? null : "battlefield"));
        Play(game, "Aid from the Cowl", "{3}{G}{G}");
        var id = Deck(game, card)[0];
        if (lost) Dies(game, Token(game));
        else Dies(game, Foe(game));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Library, In(game, id));
        Begin(game, Step.End);
        var library = game.State.Player(P0).Library;
        Assert.Equal(where, In(game, id) != Zone.Library ? In(game, id).ToString() : library[0] == id ? "top" : library[^1] == id ? "bottom" : "within");
    }

    [Fact]
    public void Aid_from_the_Cowl_may_leave_the_card_on_top()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Aid from the Cowl");
        Deck(game, "Ox:3");
        Dies(game, Token(game));
        Begin(game, Step.End);
        Assert.Equal("Ox", Tops(game, 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lara_Croft_Tomb_Raider_digs_up_a_legend_and_a_Treasure(bool attacks)
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Lara Croft, Tomb Raider", "{G}{U}{R}");
        Assert.Equal("3/4 FirstStrike,Reach", Is(game, it));
        var relic = Grave(game, Thing("Relic", "{3}", "Artifact") with { Supertypes = ["Legendary"] }, P1);
        Grave(game, Thing("Plain", "{1}", "Artifact"), P1);
        Grave(game, Creature("Hero") with { Supertypes = ["Legendary"] });
        Declare(game, attacks ? [it] : []);
        Assert.Equal(attacks ? (Zone.Exile, 1, "Relic") : (Zone.Graveyard, 0, null), (In(game, relic), Counters(game, relic, "discovery"), Offer(game)));
        Go(game, Step.DeclareBlockers);
        Assert.Empty(Tokens(game));
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        Assert.Equal(attacks ? "Colorless Artifact Treasure" : "", Made(game));
        if (!attacks) return;
        Go(game, Step.Main2);
        As(game, relic, "{3}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, relic), game.State.Object(relic).Controller));
        var second = Put(game, Thing("Second", "{1}", "Artifact"), P0, Zone.Exile);
        game.Emit(new CountersChanged(second, "discovery", 1));
        Assert.False(For(game, second, "{1}"));
    }

    [Fact]
    public void Nesting_Dragon_lays_an_Egg_that_hatches()
    {
        var game = Start();
        var it = Play(game, "Nesting Dragon", "{3}{R}{R}");
        Assert.Equal("5/4 Flying", Is(game, it));
        Landfall(game, of: P1);
        Assert.Empty(Tokens(game));
        Landfall(game);
        var egg = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("0/2 Red Creature Dragon Egg", "0/2 Defender"), (Looks(game, egg), Is(game, egg)));
        Dies(game, egg);
        var whelp = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 Red Creature Dragon", "2/2 Flying"), (Looks(game, whelp), Is(game, whelp)));
        Pay(game, whelp, "{R}");
        Assert.Equal("3/2", PT(game, whelp));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, whelp));
        Dies(game, whelp);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ugins_Labyrinth_keeps_a_great_colorless_card(bool yes)
    {
        var game = Start(new Do("Giant", yes: yes, few: !yes));
        var giant = Held(game, Creature("Giant", 9, 9, cost: "{7}"));
        Held(game, Creature("Small", cost: "{6}"));
        Held(game, Creature("Green", cost: "{6}{G}"));
        var it = PlayLand(game, "Ugin's Labyrinth");
        Assert.Equal((yes ? Zone.Exile : Zone.Hand, yes ? "CC" : "C"), (In(game, giant), Yields(game, it)));
        game.Emit(new Untapped(it));
        if (!yes) return;
        Pay(game, it, "{T}", "return the exiled card");
        Assert.Equal(Zone.Hand, In(game, giant));
        game.Emit(new Untapped(it));
        Assert.Equal("C", Yields(game, it));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Tato_Farmer_may_take_rad_counters_for_a_land(bool yes, int rads)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Tato Farmer", "{2}{G}");
        Landfall(game, of: P1);
        Assert.Equal(0, game.P0().CountersOf("rad"));
        Landfall(game);
        Assert.Equal((rads, 0), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
    }

    [Fact]
    public void Tato_Farmer_plants_a_land_milled_this_turn()
    {
        var game = Start(new Do("P1|Island", yes: false));
        var it = Play(game, "Tato Farmer", "{2}{G}");
        Grave(game, "Mountain", P1);
        Assert.False(Offered(game, it));
        var island = Deck(game, "Island Ox:1", P1)[0];
        Cast(game, "Thought Scour");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, P0, true), (In(game, island), game.State.Object(island).Controller, Tapped(game, island)));
    }

    [Theory]
    [InlineData("Frontline Medic", "{2}{W}")]
    [InlineData("Boros Elite", "{W}")]
    [InlineData("Sontaran General", "{4}{R}")]
    public void Battalion_wants_two_more_attackers(string card, string mana)
    {
        var game = Start(new Do("Foe"));
        var (one, two, home) = (Mine(game), Mine(game, name: "Two"), Mine(game, name: "Home"));
        var foe = Foe(game, 1, 9);
        var it = Play(game, card, mana);
        string Shown() => card switch
        {
            "Frontline Medic" => string.Concat(new[] { it, one, home, foe }.Select(x => Has(game, x, "Indestructible") ? "I" : "-")),
            "Boros Elite" => PTs(game, it, one),
            _ => Blocks(game, (foe, it)),
        };
        Declare(game, it, one);
        Assert.Equal(card switch { "Frontline Medic" => "----", "Boros Elite" => "1/1 2/2", _ => "Foe" }, Shown());
        Turn(game, P0, Step.Untap, Step.Main1);
        Declare(game, one, two, home);
        Assert.Equal(card switch { "Frontline Medic" => "----", "Boros Elite" => "1/1 2/2", _ => "" }, Shown());
        Turn(game, P0, Step.Untap, Step.Main1);
        Declare(game, it, one, two);
        Assert.Equal(card switch { "Frontline Medic" => "III-", "Boros Elite" => "3/3 2/2", _ => "" }, Shown());
        Turn(game, P1);
        Assert.Equal((false, card == "Boros Elite" ? "1/1" : PT(game, it)), (Has(game, it, "Indestructible"), PT(game, it)));
    }

    [Theory]
    [InlineData("{X}{R}", 0, Zone.Graveyard)]
    [InlineData("{X}{R}", 3, Zone.Stack)]
    [InlineData("{R}", 0, Zone.Stack)]
    public void Frontline_Medic_counters_an_X_spell_unless_paid(string cost, int left, Zone after)
    {
        var game = Start(new Do("Trick"));
        var it = Put(game, "Frontline Medic");
        var spell = Held(game, Trick(cost, "Instant"), P1);
        Pool(game, "{1}{R}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(), P1);
        Pool(game, $"{{{left}}}", P1);
        Assert.Equal(cost.Contains('X'), Abilities(game, it).Count == 1);
        if (!cost.Contains('X')) return;
        game.Take(Abilities(game, it).Single(), P0);
        ResolveTop(game);
        Assert.Equal((after, Zone.Graveyard, 0), (In(game, spell), In(game, it), game.P1().Pool.Total));
    }

    [Fact]
    public void Battlefield_Thaumaturge_saves_by_targets_and_hides_when_aimed_at()
    {
        var game = Start(new Do("Battlefield Thaumaturge|Mine"));
        var it = Play(game, "Battlefield Thaumaturge", "{1}{U}");
        Aimed(game, "Giant Growth");
        Assert.False(Has(game, it, "Hexproof"));
        Assert.False(For(game, Held(game, Trick("{3}")), "{2}"));
        var breath = Held(game, "Frost Breath");
        Assert.False(For(game, breath, "{U}"));
        Assert.True(For(game, breath, "{1}{U}"));
        var mine = Mine(game);
        As(game, breath, "{U}", settle: false);
        Top1(game);
        Assert.Equal((true, false), (Has(game, it, "Hexproof"), Has(game, mine, "Hexproof")));
        Settle(game);
        Turn(game, P1);
        Assert.False(Has(game, it, "Hexproof"));
    }

    [Fact]
    public void Clever_Lumimancer_grows_for_each_spell_cast_or_copied()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Clever Lumimancer", "{W}");
        Assert.Equal("0/1", PT(game, it));
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal("0/1", PT(game, it));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("2/3", PT(game, it));
        var shock = Cast(game, "Shock", settle: false);
        Assert.Equal(Zone.Stack, In(game, shock));
        game.CheckStateAndTriggers();
        Settle(game);
        Assert.Equal("4/5", PT(game, it));
        Cast(game, "Shock", settle: false);
        Cast(game, "Twincast");
        Assert.Equal("10/11", PT(game, it));
        Turn(game, P1);
        Assert.Equal("0/1", PT(game, it));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Raphael_Ninja_Destroyer_turns_damage_into_mana_that_lasts(int amount)
    {
        var game = Start();
        var it = Play(game, "Raphael, Ninja Destroyer", "{2}{R}{R}");
        Pool(game, "");
        var foe = Foe(game, 1, 1);
        Hit(game, foe, it, amount);
        Assert.Equal((new string('R', amount), amount < 4 ? Zone.Battlefield : Zone.Graveyard), (Pooled(game), In(game, it)));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Go(game, Step.BeginCombat);
        Go(game, Step.Main2);
        Assert.Equal(new string('R', amount), Pooled(game));
        Turn(game, P1);
        Assert.Equal("", Pooled(game));
    }

    [Fact]
    public void Raphael_Ninja_Destroyer_must_be_blocked()
    {
        var game = Start();
        var it = Put(game, "Raphael, Ninja Destroyer");
        var foe = Foe(game);
        Declare(game, it);
        Blocks(game);
        Assert.Equal(it, game.State.Object(foe).Blocking);
    }

    [Fact]
    public void Nissa_Resurgent_Animist_finds_an_Elf_for_the_second_land()
    {
        var game = Start(new Do(says: "blue"));
        Play(game, "Nissa, Resurgent Animist", "{2}{G}");
        Deck(game, "Ox:3 Plains Opt Opt".Replace("Opt", "Rune:1:Instant"));
        Landfall(game, of: P1);
        Assert.Equal("", Pooled(game));
        Landfall(game);
        Assert.Equal(("U", 0), (Pooled(game), Hand(game)));
        Top(game, Creature("Sprite", type: "Elemental"));
        Deck(game, "Ox:3 Plains");
        Landfall(game);
        Assert.Equal(("UU", "Sprite", "Ox,Plains"), (Pooled(game), HandOf(game), Bottoms(game, 2)));
        Top(game, Creature("Archer", type: "Elf"));
        Landfall(game);
        Assert.Equal(("UUU", "Sprite"), (Pooled(game), HandOf(game)));
        Turn(game, P0);
        Landfall(game);
        Assert.Equal("Sprite", HandOf(game));
        Landfall(game);
        Assert.Equal("Archer,Sprite", HandOf(game));
    }

    [Theory]
    [InlineData("Ox", "Ox", "Ox")]
    [InlineData("Ox", "Rune", "Ox,Rune")]
    public void Custodi_Squire_returns_what_gets_the_votes(string mine, string theirs, string back)
    {
        var game = Start(new Do(mine), new Do(theirs));
        Grave(game, Creature("Ox"));
        Grave(game, Thing("Rune", "{1}", "Enchantment"));
        Grave(game, Trick());
        Grave(game, Creature("Alien"), P1);
        var it = Play(game, "Custodi Squire", "{4}{W}");
        Assert.Equal((back, "Ox,Rune", "Ox,Rune", true), (HandOf(game), Offer(game), Offer(game, "", P1), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Ox", Zone.Battlefield)]
    [InlineData("Rune", Zone.Exile)]
    public void Clone_Shell_hatches_what_it_hid(string wants, Zone after)
    {
        var game = Start(new Do(wants));
        Deck(game, "Bull:2 Rune:1:Sorcery Ox:3 Plains Elk:1");
        var it = Play(game, "Clone Shell", "{5}");
        var hidden = game.State.Object(Assert.Single(game.State.Player(P0).Exile));
        Assert.Equal((wants, true, "Elk", 44), (hidden.Card.Name == wants || hidden.OriginalCard?.Name == wants ? wants : hidden.Card.Name, hidden.FaceDown, Tops(game, 1), Library(game)));
        Assert.Equal(wants == "Ox" ? "Bull,Plains,Rune" : "Bull,Ox,Plains", Bottoms(game, 3));
        Dies(game, it);
        Assert.Equal((after, false, P0), (In(game, hidden.Id), game.State.Object(hidden.Id).FaceDown, game.State.Object(hidden.Id).Controller));
    }

    [Fact]
    public void Hatchery_Spider_finds_a_green_permanent_as_it_is_cast()
    {
        var game = Start(new Do("Elder|Grey|Bull|Ox"));
        Bury(game, 3);
        Bury(game, 2, null, "Land");
        Bury(game, 2, P1);
        Deck(game, "Grey:1 Bull:2");
        Top(game, Creature("Elder", cost: "{3}{G}"));
        var ox = Top(game, Creature("Ox", cost: "{2}{G}"));
        var it = Put(game, "Hatchery Spider", P0, Zone.Hand);
        As(game, it, "{5}{G}{G}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, Zone.Battlefield, "Bull", "Elder,Grey"), (In(game, it), In(game, ox), Tops(game, 1), Bottoms(game, 2)));
        Settle(game);
        Assert.Equal("5/7 Reach", Is(game, it));
    }

    [Theory]
    [InlineData("aid", "aid", 2, false)]
    [InlineData("aid", "fellowship", 1, true)]
    [InlineData("fellowship", "fellowship", 0, true)]
    public void Elrond_of_the_White_Council_gains_creatures_or_grows_them(string mine, string theirs, int counters, bool gained)
    {
        var game = Start(new Do("Mine", says: mine), new Do("Foe", says: theirs));
        var (own, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Elrond of the White Council", "{3}{G}{U}");
        Assert.Equal((gained ? P0 : P1, P1, $"{counters},{counters},{(gained ? counters : 0)},0"), (game.State.Object(foe).Controller, game.State.Object(other).Controller, Counted(game, "+1/+1", it, own, foe, other)));
        if (!gained) return;
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("Mine", Declare(game, foe, own).Replace("Other", ""));
    }

    [Theory]
    [InlineData(true, 20, Zone.Graveyard)]
    [InlineData(false, 14, Zone.Battlefield)]
    public void Indoraptor_the_Perfect_Hybrid_asks_for_a_creature(bool gives, int life, Zone after)
    {
        var game = Start(null, new Do("Foe", yes: gives));
        Hit(game, Mine(game), P1, 3);
        game.ChangeLife(P1, 3, "test");
        var (foe, token) = (Foe(game), Token(game, of: P1));
        var it = As(game, "Indoraptor, the Perfect Hybrid", "{1}{G}{R}");
        Assert.Equal((3, "6/4 Menace"), (Counters(game, it), Is(game, it).Replace("Bloodthirst,", "")));
        Hit(game, foe, it, 1);
        Assert.Equal((life, after, Zone.Battlefield), (Life(game, P1), In(game, foe), In(game, token)));
    }

    [Fact]
    public void Indoraptor_the_Perfect_Hybrid_bites_who_has_only_a_token()
    {
        var game = Start();
        var it = As(game, "Indoraptor, the Perfect Hybrid", "{1}{B}{R}");
        Assert.Equal("3/1", PT(game, it));
        var token = Token(game, of: P1);
        Hit(game, token, it, 1);
        Assert.Equal((17, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), In(game, it), In(game, token)));
    }

    [Fact]
    public void Sontaran_General_goads_one_creature_that_cant_block()
    {
        var game = Start(new Do("Foe"), new Do());
        var (one, two) = (Mine(game), Mine(game, name: "Two"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Put(game, "Sontaran General");
        Assert.Equal("5/5 Haste,Trample", Is(game, it));
        Declare(game, it, one, two);
        Assert.Equal("Foe,Other", Offer(game));
        Assert.Equal("Other", Blocks(game, (foe, it), (other, it)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe", Declare(game));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("", Declare(game));
    }

    [Fact]
    public void Omnath_Locus_of_Creation_answers_each_land_of_a_turn()
    {
        var game = Start();
        Play(game, "Omnath, Locus of Creation", "{R}{G}{W}{U}");
        Assert.Equal(1, Hand(game));
        var (mine, theirs, foe) = (Walker(game), Walker(game, "Theirs", P1), Foe(game, 9, 9));
        string Now() { var now = $"{Lives(game)} {string.Concat(Pooled(game).Order())} {Loyalty(game, mine)} {Loyalty(game, theirs)} {Damage(game, foe)}"; Pool(game, ""); return now; }
        Landfall(game, of: P1);
        Assert.Equal("20:20  9 9 0", Now());
        Landfall(game);
        Assert.Equal("24:20  9 9 0", Now());
        Landfall(game);
        Assert.Equal("24:20 GRUW 9 9 0", Now());
        Landfall(game);
        Assert.Equal("24:16  9 5 0", Now());
        Landfall(game);
        Assert.Equal("24:16  9 5 0", Now());
        Turn(game, P1);
        Landfall(game);
        Assert.Equal("28:16  9 5 0", Now());
    }

    [Fact]
    public void Ashling_Flame_Dancer_answers_each_spell_of_a_turn()
    {
        var game = Start();
        var it = Play(game, "Ashling, Flame Dancer", "{2}{R}{R}");
        var (foe, mine, walker) = (Foe(game, 9, 9), Mine(game), Walker(game, of: P1));
        var card = Held(game, "Swamp");
        Deck(game, "Ox:3");
        Spell(game, "{1}", "Artifact");
        Assert.Equal("Swamp", HandOf(game));
        Spell(game, "{1}");
        Assert.Equal(("Ox", Zone.Graveyard, 20, 0), (HandOf(game), In(game, card), Life(game, P1), Damage(game, foe)));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(("Forest", 18, 2, 0, 0, 9), (HandOf(game), Life(game, P1), Damage(game, foe), Damage(game, mine), Damage(game, it), Loyalty(game, walker)));
        Spell(game, "{1}");
        Assert.Equal((18, "RRRR"), (Life(game, P1), Pooled(game)));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Go(game, Step.BeginCombat);
        Assert.Equal("RRRR", Pooled(game));
        Spell(game, "{1}");
        Assert.Equal(18, Life(game, P1));
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        Turn(game, P1);
        Assert.Equal("RR", Pooled(game));
    }

    [Fact]
    public void Ashling_Flame_Dancer_draws_with_nothing_to_discard()
    {
        var game = Start();
        Put(game, "Ashling, Flame Dancer");
        Spell(game, "{1}");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Rumor_Gatherer_scries_then_draws()
    {
        var game = Start();
        Play(game, "Rumor Gatherer", "{1}{W}{W}");
        Assert.Equal(("", 0), (Scried(game), Hand(game)));
        Come(game, Creature("Foe"), P1);
        Come(game, Thing("Stone", "{1}", "Artifact"));
        Assert.Equal(("", 0), (Scried(game), Hand(game)));
        Come(game, Creature("One"));
        Assert.Equal(("1", 0), (Scried(game), Hand(game)));
        Come(game, Creature("Two"));
        Assert.Equal(("1", 1), (Scried(game), Hand(game)));
        Come(game, Creature("Three"));
        Assert.Equal(("1,1", 1), (Scried(game), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sanar_Innovative_First_Year_exiles_a_card_of_each_color(bool yes)
    {
        var game = Start(new Do("Blue|Red", yes: yes, few: !yes));
        var it = Play(game, "Sanar, Innovative First-Year", "{2}{U}{R}");
        Assert.Equal("2/4", PT(game, it));
        Put(game, Creature("Ally", cost: "{W}"), P1);
        foreach (var id in game.State.Player(P0).Library) game.MoveToZone(id, Zone.Exile);
        game.State.Player(P0).Exile.ToList().ForEach(x => game.MoveToZone(x, Zone.Graveyard));
        Top(game, Creature("Deep", cost: "{U}"));
        var red = Top(game, Creature("Red", cost: "{1}{R}"));
        Top(game, "Plains");
        var blue = Top(game, Thing("Blue", "{U}", "Instant"));
        Go(game, Step.Main2);
        Assert.Equal(4, Library(game));
        var shuffled = Happened<LibraryShuffled>(game);
        Turn(game, P0, Step.Main1);
        Assert.Equal((yes ? "Exile,Exile" : "Library,Library", yes ? 2 : 4, 1), (Places(game, blue, red), Library(game), Happened<LibraryShuffled>(game) - shuffled));
        if (!yes) return;
        Assert.False(For(game, red, ""));
        As(game, red, "{1}{R}");
        Assert.Equal(Zone.Battlefield, In(game, red));
        Turn(game, P1);
        Assert.False(For(game, blue, "{U}"));
    }

    [Fact]
    public void Sanar_Innovative_First_Year_reveals_as_many_as_there_are_colors()
    {
        var game = Start(new Do("Blue"));
        Put(game, "Sanar, Innovative First-Year");
        var blue = Top(game, Thing("Blue", "{U}", "Instant"));
        Deck(game, "Ox:3 Bull:2");
        Turn(game, P0, Step.Main1);
        Assert.Equal(Zone.Library, In(game, blue));
    }

    [Theory]
    [InlineData("Ox:3", true, 17)]
    [InlineData("Plains", true, 20)]
    [InlineData("Ox:3", false, 20)]
    public void Ruin_Raider_takes_a_card_for_life_after_an_attack(string card, bool attacked, int life)
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Ruin Raider", "{2}{B}");
        var top = Deck(game, card)[0];
        if (attacked) Fight(game, [mine]);
        Go(game, Step.End);
        Assert.Equal((life, attacked ? Zone.Hand : Zone.Library), (Life(game), In(game, top)));
    }

    [Theory]
    [InlineData("Ox:3", true, "2/2 Colorless Creature Enchantment Bear")]
    [InlineData("Plains", true, "Colorless Enchantment Land Plains")]
    [InlineData("Ox:3", false, null)]
    [InlineData("Rune:2:Enchantment", true, null)]
    public void Arbiter_of_the_Ideal_manifests_a_card_as_it_untaps(string card, bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Arbiter of the Ideal", "{4}{U}{U}");
        Assert.Equal("4/5 Flying", Is(game, it));
        var top = Deck(game, card)[0];
        Tire(game, it);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(looks is null ? Zone.Library : Zone.Battlefield, In(game, top));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(top));
        if (looks is null) return;
        Assert.Equal((looks, 1), (Looks(game, top), Counters(game, top, "manifestation")));
        Count(game, top, "manifestation", -1);
        Assert.Equal(looks, Looks(game, top));
    }

    [Theory]
    [InlineData("Plains", "")]
    [InlineData("Mountain", "R")]
    public void Koth_the_Geomancer_burns_for_a_land(string land, string mana)
    {
        var game = Start();
        var it = Play(game, "Koth, the Geomancer", "{2}{R}");
        Assert.Equal("3/2 Reach", Is(game, it));
        Landfall(game, "Mountain", P1);
        Assert.Equal((20, ""), (Life(game, P1), Pooled(game)));
        Landfall(game, land);
        Assert.Equal(("20:19", mana), (Lives(game), Pooled(game)));
    }

    [Theory]
    [InlineData("Main1", 9)]
    [InlineData("Main2", 20)]
    [InlineData("none", 9)]
    public void Moraug_Fury_of_Akoum_gives_a_combat_for_a_land(string step, int damage)
    {
        var game = Start();
        game.ChangeLife(P1, 40, "test");
        Play(game, "Moraug, Fury of Akoum", "{4}{R}{R}");
        Mine(game, 1);
        Held(game, "Mountain");
        Say(game, "Choose an action", "land:" + step);
        game.PlayTurn(P0);
        Assert.Equal((60 - damage, step == "none" ? 1 : 2), (Life(game, P1), game.StepsBegunThisTurn(Step.BeginCombat)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Moraug_Fury_of_Akoum_wants_the_main_phase(bool main)
    {
        var game = Start();
        Put(game, "Moraug, Fury of Akoum");
        Begin(game, main ? Step.Main2 : Step.EndCombat);
        Put(game, "Mountain");
        game.CheckStateAndTriggers();
        Assert.Equal(main ? 1 : 0, game.State.Stack.Count);
    }

    [Fact]
    public void Bruce_Banner_draws_twice_over()
    {
        var game = Start(new Do(number: 2));
        var it = Play(game, "Bruce Banner // The Incredible Hulk", "{U}");
        OnlyAsASorcery(game, it, "{4}", "draw");
        Pool(game, "{4}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("draw", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((2, 0, true), (Hand(game), game.P0().Pool.Total, Tapped(game, it)));
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{2}{R}{R}{G}{G}", "transform");
        Pay(game, it, "{2}{R}{R}{G}{G}", "transform");
        Assert.Equal(("8/8 Reach,Trample", 0), (Is(game, it), Counters(game, it)));
        Hit(game, it, it, 1);
        Assert.Equal("9/9", PT(game, it));
    }

    [Theory]
    [InlineData(true, 60 - 7 - 9)]
    [InlineData(false, 60 - 8)]
    public void The_Incredible_Hulk_attacks_again_when_hurt(bool blocked, int life)
    {
        var game = Start();
        game.ChangeLife(P1, 40, "test");
        var it = Put(game, "Bruce Banner // The Incredible Hulk");
        Pay(game, it, "{2}{R}{R}{G}{G}", "transform");
        var foe = Foe(game, 1, 1);
        Of(game, P1).Rest.Blocking = blocked ? [(foe, it)] : [];
        game.PlayTurn(P0);
        Assert.Equal((life, blocked ? 1 : 0, blocked ? 2 : 1), (Life(game, P1), Counters(game, it), game.StepsBegunThisTurn(Step.BeginCombat)));
    }

    [Theory]
    [InlineData("Plains")]
    [InlineData("Ox")]
    public void Silvan_Reveler_plants_a_land_it_discards(string card)
    {
        var game = Start(new Do(card));
        Held(game, card == "Ox" ? "Swamp" : "Opt");
        var id = Top(game, card == "Ox" ? Creature("Ox") : Named(card));
        Play(game, "Silvan Reveler", "{2}{G}{U}");
        Assert.Equal(card == "Plains" ? (Zone.Battlefield, true, 1) : (Zone.Graveyard, false, 1), (In(game, id), Tapped(game, id), Hand(game)));
    }

    [Theory]
    [InlineData("Silvan Reveler", "{1}{G}{U}", Zone.Hand)]
    [InlineData("Akoum Firebird", "{4}{R}{R}", Zone.Battlefield)]
    public void A_land_brings_a_creature_back_from_the_graveyard(string card, string cost, Zone after)
    {
        foreach (var (pool, yes, back) in new[] { (cost, true, true), (TooLittle(cost).First(), true, false), (cost, false, false) })
        {
            var game = Start(new Do(yes: yes));
            var it = Grave(game, card);
            Pool(game, pool);
            Landfall(game, of: P1);
            Assert.Equal(Zone.Graveyard, In(game, it));
            Tire(game, Put(game, "Plains"));
            Settle(game);
            Assert.Equal((back ? after : Zone.Graveyard, back ? 0 : Symbols(pool).Sum(x => int.TryParse(x, out var n) ? n : 1)), (In(game, it), game.P0().Pool.Total));
        }
    }

    [Fact]
    public void Akoum_Firebird_must_attack()
    {
        var game = Start();
        var it = As(game, "Akoum Firebird", "{2}{R}{R}");
        Assert.Equal("3/3 Flying,Haste", Is(game, it));
        Pool(game, "{4}{R}{R}");
        Landfall(game);
        Assert.Equal(6, game.P0().Pool.Total);
        Assert.Equal("Akoum Firebird", Declare(game));
    }

    [Fact]
    public void Mimic_Vat_holds_one_dead_creature_and_copies_it()
    {
        var game = Start();
        var it = Play(game, "Mimic Vat", "{3}");
        Dies(game, Token(game));
        Assert.Empty(game.State.Player(P0).Exile);
        var (foe, mine) = (Put(game, "Serra Angel", P1), Mine(game));
        Dies(game, foe);
        Assert.Equal(Zone.Exile, In(game, foe));
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, Zone.Exile, "Serra Angel"), (In(game, foe), In(game, mine), GraveOf(game, P1)));
        Of(game).Picks["exile"] = "no";
        Dies(game, Put(game, "Serra Angel"));
        Assert.Equal(Zone.Exile, In(game, mine));
        Pay(game, it, "{3}{T}");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Mine", "2/2 Haste", Zone.Exile), (token.Card.Name, Is(game, token.Id), In(game, mine)));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal(Zone.Exile, In(game, mine));
    }

    [Theory]
    [InlineData("{3}", 20)]
    [InlineData("{R}", 18)]
    [InlineData("{1}{G}", 18)]
    [InlineData("{1}{R}", 18)]
    public void Thought_Prison_hurts_for_color_or_mana_value(string cost, int life)
    {
        var game = Start(new Do("P1|Held"));
        var (held, land) = (Held(game, Trick("{1}{R}", name: "Held"), P1), Held(game, "Plains", P1));
        Held(game, Creature("Ox", cost: "{5}"), P1);
        Play(game, "Thought Prison", "{5}");
        Assert.Equal((Zone.Exile, Zone.Hand), (In(game, held), In(game, land)));
        Assert.DoesNotContain("Plains", Offer(game, "nonland") ?? Offer(game));
        Spell(game, cost, by: P1);
        Assert.Equal($"20:{life}", Lives(game));
        Spell(game, cost);
        Assert.Equal($"{life}:{life}", Lives(game));
    }

    [Fact]
    public void Thought_Prison_may_be_empty()
    {
        var game = Start(new Do("P1", yes: false));
        var held = Held(game, Trick("{1}{R}", name: "Held"), P1);
        Play(game, "Thought Prison", "{5}");
        Assert.Equal(Zone.Hand, In(game, held));
        Spell(game, "{1}{R}", by: P1);
        Assert.Equal(20, Life(game, P1));
    }

    [Theory]
    [InlineData("carnage", "carnage", true)]
    [InlineData("carnage", "homage", false)]
    [InlineData("homage", "homage", false)]
    public void Coercive_Portal_destroys_or_draws(string mine, string theirs, bool destroyed)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var it = Play(game, "Coercive Portal", "{4}");
        var hard = Mine(game, keywords: "Indestructible");
        ObjectId[] all = [it, Mine(game), Foe(game), Charm(game, P1)];
        var land = Put(game, "Plains", P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((destroyed ? 4 : 0, destroyed ? 0 : 1, Zone.Battlefield, Zone.Battlefield), (all.Count(x => In(game, x) == Zone.Graveyard), Hand(game), In(game, land), In(game, hard)));
        Assert.Equal(destroyed ? 1 : 0, Happened<Sacrificed>(game));
    }

    [Theory]
    [InlineData("Ox:3", "Bull:2", 2)]
    [InlineData("Plains", "Bull:2", 1)]
    [InlineData("Plains", "Plains", 0)]
    public void Innocuous_Researcher_investigates_what_is_revealed(string mine, string theirs, int clues)
    {
        var game = Start();
        var it = Play(game, "Innocuous Researcher", "{3}{G}");
        Deck(game, mine);
        Deck(game, theirs, P1);
        Declare(game, it);
        Assert.Equal((clues, mine.Split(':')[0], theirs.Split(':')[0]), (On(game, "Clue"), HandOf(game), HandOf(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Innocuous_Researcher_untaps_lands_for_no_more_spells(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Innocuous Researcher");
        var (land, stone, spell) = (Put(game, "Plains"), Stone(game), Held(game, Trick("{1}", "Instant")));
        Tire(game, land, stone);
        Go(game, Step.End);
        Assert.Equal((yes ? "UT" : "TT", !yes), (Turned(game, land, stone), For(game, spell, "{1}")));
        Turn(game, P1);
        Assert.Equal(!yes, For(game, spell, "{1}"));
        Turn(game, P0);
        Assert.True(For(game, spell, "{1}"));
    }

    [Fact]
    public void Emberheart_Challenger_exiles_a_card_for_the_first_aim_of_a_turn()
    {
        var game = Start(new Do("Emberheart Challenger"), new Do("Emberheart Challenger"));
        var it = Play(game, "Emberheart Challenger", "{1}{R}");
        Assert.True(Has(game, it, "Haste"));
        var (ox, bull) = (Deck(game, "Ox:3 Bull:2") is var deck ? (deck[0], deck[1]) : default);
        Aimed(game, "Giant Growth");
        Assert.Equal(Zone.Library, In(game, ox));
        Cast(game, "Giant Growth");
        Assert.Equal((Zone.Exile, Zone.Library, "9/9"), (In(game, ox), In(game, bull), PT(game, it)));
        Cast(game, "Giant Growth");
        Assert.Equal(Zone.Library, In(game, bull));
        Assert.True(For(game, ox, "{3}"));
        Assert.False(For(game, ox, "{2}"));
        Turn(game, P1);
        Assert.False(For(game, ox, "{3}"));
        Cast(game, "Giant Growth");
        Assert.Equal(Zone.Exile, In(game, bull));
    }

    [Theory]
    [InlineData("Messenger Jays", "{4}{U}", "feather", "feather", "4/3", 20, 1, "")]
    [InlineData("Messenger Jays", "{4}{U}", "feather", "quill", "3/2", 20, 1, "")]
    [InlineData("Messenger Jays", "{4}{U}", "quill", "quill", "2/1", 20, 1, "")]
    [InlineData("Orchard Elemental", "{5}{G}", "sprout", "sprout", "6/6", 20, 1, "")]
    [InlineData("Orchard Elemental", "{5}{G}", "sprout", "harvest", "4/4", 23, 1, "")]
    [InlineData("Orchard Elemental", "{5}{G}", "harvest", "harvest", "2/2", 26, 1, "")]
    [InlineData("Lieutenants of the Guard", "{4}{W}", "strength", "strength", "4/4", 20, 1, "")]
    [InlineData("Lieutenants of the Guard", "{4}{W}", "strength", "numbers", "3/3", 20, 1, "1/1 White Creature Soldier")]
    [InlineData("Lieutenants of the Guard", "{4}{W}", "numbers", "numbers", "2/2", 20, 1, "1/1 White Creature Soldier, 1/1 White Creature Soldier")]
    public void A_council_dilemma_counts_every_vote(string card, string mana, string mine, string theirs, string size, int life, int hand, string made)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Held(game, "Swamp");
        var it = Play(game, card, mana);
        Assert.Equal((size, life, hand, made), (PT(game, it), Life(game), Hand(game), Made(game)));
        var quills = new[] { mine, theirs }.Count(x => x == "quill");
        Assert.Equal((quills, 40 - quills), (Buried(game), Library(game)));
        Assert.Equal(card == "Messenger Jays", Has(game, it, "Flying"));
    }

    [Fact]
    public void Kalastria_Healer_drains_for_each_Ally()
    {
        var game = Start();
        Play(game, "Kalastria Healer", "{1}{B}");
        Assert.Equal("21:19", Lives(game));
        Come(game, Creature("Foe", type: "Ally"), P1);
        Come(game, Creature("Bear"));
        Assert.Equal("21:19", Lives(game));
        Come(game, Creature("Friend", type: "Ally"));
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("{W}", 2)]
    [InlineData("{W}{U}", 3)]
    [InlineData("{2}", 1)]
    public void Prismatic_Undercurrents_finds_a_land_for_each_color(string other, int found)
    {
        var game = Start();
        if (other != "") Put(game, Thing("Other", other, "Artifact"), P0);
        Put(game, Thing("Theirs", "{B}", "Artifact"), P1);
        Top(game, Thing("Waste", "", "Land"));
        Play(game, "Prismatic Undercurrents", "{3}{G}");
        Assert.Equal(string.Join(",", Enumerable.Repeat("Forest", found)), HandOf(game));
        var lands = new[] { Held(game, "Swamp"), Held(game, "Swamp"), Held(game, "Swamp") };
        Land(game, lands[0]);
        Assert.True(Playable(game, lands[1]));
        Land(game, lands[1]);
        Assert.False(Playable(game, lands[2]));
    }

    [Fact]
    public void Territorial_Bruntar_digs_a_spell_up_for_this_turn()
    {
        var game = Start();
        var it = Play(game, "Territorial Bruntar", "{4}{R}{R}");
        Assert.Equal("6/6 Reach", Is(game, it));
        var deck = Deck(game, "Plains Ox:3 Bull:2");
        Tire(game, Landfall(game));
        Assert.Equal("Exile,Exile,Library", Places(game, deck));
        Assert.Equal((false, false, true), (Playable(game, deck[0]), For(game, deck[1], "{2}"), For(game, deck[1], "{3}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, deck[1], "{3}"));
        Landfall(game);
        As(game, deck[2], "{2}");
        Assert.Equal(Zone.Battlefield, In(game, deck[2]));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Ixhel_Scion_of_Atraxa_takes_cards_of_the_corrupted(int poison, bool taken)
    {
        var game = Start();
        var it = Play(game, "Ixhel, Scion of Atraxa", "{1}{W}{B}{G}");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        Poison(game, P1, poison);
        var deck = new[] { Top(game, "Plains", P1), Top(game, Creature("Red", cost: "{1}{R}{R}"), P1) };
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Library, In(game, deck[1]));
        Begin(game, Step.End);
        Assert.Equal(taken ? Zone.Exile : Zone.Library, In(game, deck[1]));
        if (!taken) return;

        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, true, Zone.Library), (For(game, deck[1], "{2}"), For(game, deck[1], "{G}{G}{G}"), In(game, deck[0])));
        As(game, deck[1], "{G}{G}{G}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, deck[1]), game.State.Object(deck[1]).Controller));
    }

    [Fact]
    public void Ixhel_Scion_of_Atraxa_poisons_twice_and_plays_their_land()
    {
        var game = Start();
        var it = Put(game, "Ixhel, Scion of Atraxa");
        Poison(game, P1, 1);
        Fight(game, [it]);
        Assert.Equal((3, 18), (game.P1().Poison, Life(game, P1)));
        var land = game.State.Player(P1).Library[0];
        Go(game, Step.End);
        Assert.Equal((true, true, false), (game.State.Object(land).FaceDown, game.State.Object(land).IsKnownTo(P0), game.State.Object(land).IsKnownTo(P1)));
        Turn(game, P0);
        Land(game, land);
        Assert.Equal(P0, game.State.Object(land).Controller);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Thranduils_Company_grows_a_creature_for_a_land(bool elf)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: elf ? "Elf" : "Bear");
        Play(game, "Thranduil's Company", "{2}{G}{U}");
        Foe(game, type: "Elf");
        PlayLand(game, "Plains");
        Assert.Equal(("4/4 Vigilance", "Mine,Thranduil's Company"), (Is(game, mine), Offer(game)));
        Assert.Equal(elf, Playable(game, Held(game, "Plains")));
        Turn(game, P1);
        Assert.Equal("4/4", Is(game, mine));
    }

    [Fact]
    public void Strong_the_Brutish_Thespian_thrives_on_radiation()
    {
        var game = Start(null, new Do("Strong, the Brutish Thespian"));
        var it = Play(game, "Strong, the Brutish Thespian", "{4}{G}{G}");
        Hit(game, Foe(game), it, 2);
        Assert.Equal((3, 0, 3, "10/10"), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad"), Counters(game, it), PT(game, it)));
        Deck(game, "Ox:3 Plains Bull:2");
        Turn(game, P0, Step.Main1);
        Assert.Equal((22, 3, 1), (Life(game), Buried(game), game.P0().CountersOf("rad")));
        game.Emit(new PlayerCountersChanged(P1, "rad", 1));
        Deck(game, "Ox:3", P1);
        Turn(game, P1, Step.Main1);
        Assert.Equal(19, Life(game, P1));
        As(game, Held(game, "Shock", P1), "{R}{2}", by: P1, left: 2);
        Assert.Equal((2, 0), (Damage(game, it), game.P1().Pool.Total));
    }

    [Fact]
    public void Strong_the_Brutish_Thespian_radiates_as_it_dies()
    {
        var game = Start();
        var it = Put(game, "Strong, the Brutish Thespian");
        Hit(game, Foe(game), it, 7);
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), game.P0().CountersOf("rad")));
    }

    [Fact]
    public void Fear_of_Sleep_Paralysis_stuns_for_good()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Fear of Sleep Paralysis", "{5}{U}");
        Assert.Equal(("6/6 Flying", true, 1), (Is(game, it), Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 1), (Tapped(game, foe), Counters(game, foe, "stun")));
        Come(game, Thing("Charm", "{1}", "Enchantment"), P1);
        Assert.Equal(1, Counters(game, foe, "stun"));
        Come(game, Thing("Charm", "{1}", "Enchantment"));
        Assert.Equal((2, 0), (Counters(game, foe, "stun"), Counters(game, other, "stun")));
        var mine = Mine(game);
        Count(game, mine, "stun", 1);
        Tire(game, mine);
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, 0), (Tapped(game, mine), Counters(game, mine, "stun")));
        Dies(game, it);
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, 1), (Tapped(game, foe), Counters(game, foe, "stun")));
    }

    [Fact]
    public void Fear_of_Sleep_Paralysis_sees_a_room_fully_unlocked()
    {
        var game = Start(new Do("Foe", few: true));
        var foe = Foe(game);
        Enter(game, "Fear of Sleep Paralysis");
        var room = Cast(game, "Derelict Attic // Widow's Walk", settle: false);
        ResolveTop(game);

        Settle(game);
        Assert.Equal(2, Counters(game, foe, "stun"));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Settle(game);
        Assert.Equal(3, Counters(game, foe, "stun"));
    }

    [Fact]
    public void Zariel_Archduke_of_Avernus_makes_a_Devil_and_a_second_combat()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Zariel, Archduke of Avernus", "{2}{R}{R}");
        Assert.Equal(4, Loyalty(game, it));
        Loyal(game, it, 1);
        Assert.Equal(("3/2 Haste", "2/2"), (Is(game, mine), Is(game, foe)));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, mine));
        Loyal(game, it, 0);
        Assert.Equal("1/1 Red Creature Devil", Made(game));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(1, Damage(game, foe));
        Dies(game, foe);
        Loyal(game, it, -6, with: 7);
        Emblem(game);
        game.PlayTurn(P0);
        Assert.Equal((16, 2), (Life(game, P1), game.StepsBegunThisTurn(Step.BeginCombat)));
    }

    [Fact]
    public void Gideon_Jura_draws_attacks_destroys_and_fights()
    {
        var game = Start(new Do("Foe|Still"));
        var (foe, still, mine) = (Foe(game), Foe(game, name: "Still"), Mine(game));
        var it = Play(game, "Gideon Jura", "{3}{W}{W}");
        Assert.Equal(6, Loyalty(game, it));
        Loyal(game, it, 2);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe,Still", Declare(game));
        Assert.All(new[] { foe, still }, x => Assert.Equal(TargetRef.Of(it), game.State.Object(x).AttackTarget));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("", Declare(game));
        Turn(game, P0);
        Tire(game, foe, mine);
        Loyal(game, it, -2);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, "Foe,Mine"), (In(game, foe), In(game, still), Offer(game)));
        Loyal(game, it, 0);
        Assert.Equal("6/6 White Creature Planeswalker Gideon Human Soldier", Looks(game, it));
        var left = Loyalty(game, it);
        Hit(game, still, it, 3);
        Assert.Equal((0, left), (Damage(game, it), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal("White Planeswalker Gideon", Looks(game, it));
        Hit(game, still, it, 3);
        Assert.Equal(left - 3, Loyalty(game, it));
    }

    [Fact]
    public void Thomil_the_Destroyer_raises_the_Lord_of_the_Pit()
    {
        var game = Start(new Do("Zombie"));
        var it = Play(game, "Thomil, the Destroyer", "{3}{B}{B}");
        Assert.Equal(4, Loyalty(game, it));
        Loyal(game, it, 2);
        Assert.Equal("2/2 Black Creature Zombie", Made(game));
        Turn(game, P0);
        Loyal(game, it, 0);
        Assert.Equal(("", "BBB"), (Made(game), Pooled(game)));
        Turn(game, P0);
        Loyal(game, it, 0);
        Assert.Equal("", Pooled(game));
        Loyal(game, it, -5);
        var lord = Assert.Single(Tokens(game));
        Assert.Equal(("Lord of the Pit", "7/7 Black Creature Demon", "7/7 Flying,Trample", 7), (lord.Card.Name, Looks(game, lord.Id), Is(game, lord.Id), lord.ManaValue));
        var mine = Mine(game);
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 20), (In(game, mine), Life(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal((13, 1), (Life(game), Tokens(game).Count));
    }

    [Fact]
    public void Thomil_the_Destroyer_may_keep_the_creature()
    {
        var game = Start(new Do(yes: false));
        var (mine, it) = (Mine(game), Put(game, "Thomil, the Destroyer"));
        Loyal(game, it, 0);
        Assert.Equal((Zone.Battlefield, ""), (In(game, mine), Pooled(game)));
    }

    [Theory]
    [InlineData("{1}{R}{R}{W}", 5, 20)]
    [InlineData("{1}{R}{W}{W}", 5, 20)]
    [InlineData("{1}{R}{W}", 3, 18)]
    public void Nahiri_the_Unforgiving_may_be_cast_for_life(string mana, int loyalty, int life)
    {
        var game = Start();
        var it = As(game, "Nahiri, the Unforgiving", mana);
        Assert.Equal((loyalty, life), (Loyalty(game, it), Life(game)));
    }

    [Fact]
    public void Nahiri_the_Unforgiving_provokes_and_loots()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, it) = (Foe(game), Foe(game, name: "Other"), Put(game, "Nahiri, the Unforgiving"));
        Loyal(game, it, 1, "attacks");
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe", Declare(game));
        Assert.NotEqual(TargetRef.Of(it), game.State.Object(foe).AttackTarget);
        Turn(game, P0);
        var card = Held(game, "Swamp");
        Loyal(game, it, 1, "discard");
        Assert.Equal((Zone.Graveyard, "Forest"), (In(game, card), HandOf(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("", Declare(game));
    }

    [Theory]
    [InlineData("Serra Angel", "4/4 Flying,Haste,Vigilance")]
    [InlineData("Short Sword", null)]
    public void Nahiri_the_Unforgiving_forges_a_copy_from_the_graveyard(string card, string shown)
    {
        var game = Start(new Do(card));
        var it = Put(game, "Nahiri, the Unforgiving");
        var id = Grave(game, card);
        Grave(game, Thing("Tome", "{1}", "Artifact"));
        Grave(game, Creature("Great", cost: "{6}"));
        Grave(game, Creature("Theirs"), P1);
        Grave(game, Creature("Small", cost: "{5}"));
        Set(game, it, 6);
        Loyal(game, it, 0);
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Exile, card, string.Join(",", new[] { card, "Small" }.Order())), (In(game, id), token.Card.Name, Offer(game)));
        Assert.True(Has(game, token.Id, "Haste"));
        if (shown is not null) Assert.Equal(shown, Is(game, token.Id));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Chandra_Acolyte_of_Flame_feeds_red_walkers_and_makes_Elementals()
    {
        var game = Start();
        var (red, blue, theirs) = (Walker(game, "Red", cost: "{R}"), Walker(game, "Blue", cost: "{U}"), Walker(game, "Theirs", P1, "{R}"));
        var it = Play(game, "Chandra, Acolyte of Flame", "{1}{R}{R}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("loyalty counter")), P0);
        Settle(game);
        Assert.Equal((5, 10, 9, 9), (Loyalty(game, it), Loyalty(game, red), Loyalty(game, blue), Loyalty(game, theirs)));
        Loyal(game, it, 0, "elemental");
        Assert.Equal("1/1 Red Creature Elemental, 1/1 Red Creature Elemental", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Go(game, Step.End);
        Assert.Equal((0, 2), (Tokens(game).Count, Happened<Sacrificed>(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chandra_Acolyte_of_Flame_casts_a_spell_again(bool yes)
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: yes));
        var it = Put(game, "Chandra, Acolyte of Flame");
        var bolt = Grave(game, "Lightning Bolt");
        Grave(game, Trick("{4}"));
        Grave(game, Creature("Ox"));
        Grave(game, "Shock", P1);
        Pool(game, "{R}");
        Loyal(game, it, -2);
        Assert.Equal(yes ? (17, Zone.Exile, 0) : (20, Zone.Graveyard, 1), (Life(game, P1), In(game, bolt), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Cat", true, true)]
    [InlineData("Cat", false, false)]
    [InlineData("Bear", true, false)]
    public void Ajani_Nacatl_Pariah_turns_when_a_Cat_dies(string type, bool yes, bool turned)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ajani, Nacatl Pariah // Ajani, Nacatl Avenger", "{1}{W}");
        Assert.Equal(("1/2", "2/1 White Creature Cat Warrior"), (PT(game, it), Made(game)));
        Dies(game, Foe(game, type: "Cat"));
        Assert.Equal("1/2", PT(game, it));
        Dies(game, type == "Cat" ? Tokens(game)[0].Id : Mine(game));
        Assert.Equal(turned ? ("White Red Planeswalker Ajani", 3) : ("1/2 White Creature Cat Warrior", 0), (Looks(game, it), Loyalty(game, it)));
    }

    static ObjectId Avenger(Game game)
    {
        var it = Put(game, "Ajani, Nacatl Pariah // Ajani, Nacatl Avenger");
        Settle(game);
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(3, Loyalty(game, it));
        return it;
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 17)]
    public void Ajani_Nacatl_Avenger_grows_Cats_and_makes_one_that_strikes(bool red, int life)
    {
        var game = Start(new Do("P1"));
        var it = Avenger(game);
        var (cat, mine) = (Mine(game, name: "Cat", type: "Cat"), Mine(game));
        Loyal(game, it, 2);
        Assert.Equal("1,0", Counted(game, "+1/+1", cat, mine));
        if (red) Put(game, Thing("Ember", "{R}", "Enchantment"), P0);
        Loyal(game, it, 0);
        Assert.Equal(("2/1 White Creature Cat Warrior", life), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Ajani_Nacatl_Avenger_leaves_one_of_each()
    {
        var game = Start(null, new Do("Foe|Stone|Charm|Walker"));
        var it = Avenger(game);
        ObjectId[] kept = [Foe(game), Stone(game, P1), Charm(game, P1), Walker(game, of: P1), Put(game, "Plains", P1), Mine(game), Stone(game)];
        ObjectId[] gone = [Foe(game, name: "Other"), Stone(game, P1, "Rock"), Charm(game, P1, "Hex"), Walker(game, "Second", P1)];
        Loyal(game, it, -4, with: 5);
        Assert.All(kept, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.All(gone, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.Equal(4, Happened<Sacrificed>(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Feroz_Ulgrothas_Warden_puts_a_permanent_down_and_bans(bool yes)
    {
        var game = Start(new Do("Ox|Swamp", yes: yes, few: !yes));
        var it = Play(game, "Feroz, Ulgrotha's Warden", "{3}{G}{W}{U}");
        Assert.Equal(5, Loyalty(game, it));
        Loyal(game, it, 2);
        Assert.Equal("1/1 Blue Creature Bird, 1/1 Blue Creature Bird", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        var (ox, great, rune) = (Held(game, Creature("Ox", cost: "{4}")), Held(game, Creature("Great", cost: "{5}")), Held(game, Trick()));
        Loyal(game, it, 0);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, Zone.Hand, Zone.Hand, yes ? 3 : 4), (In(game, ox), In(game, great), In(game, rune), Hand(game)));
        if (yes) Assert.Equal("Forest,Ox", Offer(game));
        Loyal(game, it, -7, with: 7);
        var ban = Assert.Single(Tokens(game), x => x.Card.Name == "Feroz's Ban");
        Assert.Equal(("Colorless Artifact", 6), (Looks(game, ban.Id), ban.ManaValue));
        var bull = Held(game, Creature("Bull", cost: "{1}"));
        Assert.Equal((false, true, true), (For(game, bull, "{2}"), For(game, bull, "{3}"), For(game, rune, "{1}")));
    }

    [Theory]
    [InlineData("{1}{U}{U}", false)]
    [InlineData("{1}{U}{U}{2}", true)]
    public void Jace_Mirror_Mage_mirrors_himself_kicked(string mana, bool kicked)
    {
        var game = Start(new Do(yes: kicked));
        var it = As(game, "Jace, Mirror Mage", mana);
        Assert.Equal((4, kicked ? 1 : 0), (Loyalty(game, it), Tokens(game).Count));
        if (!kicked) return;
        var copy = Tokens(game)[0];
        Assert.Equal(("Jace, Mirror Mage", 1, false), (copy.Card.Name, Loyalty(game, copy.Id), Now(game, copy.Id).Supertypes.Contains("Legendary")));
        Loyal(game, copy.Id, 1);
        Assert.Equal(("2", 2), (Scried(game), Loyalty(game, copy.Id)));
    }

    [Theory]
    [InlineData("Ox:3", 1)]
    [InlineData("Plains", 4)]
    [InlineData("Ox:5", 0)]
    public void Jace_Mirror_Mage_loses_what_the_card_costs(string card, int left)
    {
        var game = Start();
        var it = Put(game, "Jace, Mirror Mage");
        var id = Deck(game, card)[0];
        Loyal(game, it, 0);
        Assert.Equal((Zone.Hand, left, left == 0 ? Zone.Graveyard : Zone.Battlefield), (In(game, id), Loyalty(game, it), In(game, it)));
        Assert.True(game.State.Object(id).IsKnownTo(P1));
    }

    [Fact]
    public void Teferi_Timeless_Voyager_sends_a_creature_up_and_the_rest_away()
    {
        var game = Start(new Do("Foe|P1"));
        var (foe, other, mine, stone) = (Foe(game), Foe(game, name: "Other"), Mine(game), Stone(game, P1));
        var it = Play(game, "Teferi, Timeless Voyager", "{4}{U}{U}");
        Assert.Equal(4, Loyalty(game, it));
        Loyal(game, it, 1);
        Assert.Equal(1, Hand(game));
        Loyal(game, it, -3);
        Assert.Equal("Foe", Tops(game, 1, P1));
        Loyal(game, it, -8, with: 9);
        string Away() => string.Concat(new[] { other, mine, stone }.Select(x => game.State.Object(x).PhasedOut ? "P" : "-"));
        Assert.Equal("P--", Away());
        Turn(game, P1, Step.Untap);
        Assert.Equal("P--", Away());
        Turn(game, P0, Step.Untap);
        Assert.Equal("P--", Away());
        Turn(game, P1, Step.Untap);
        Assert.Equal("---", Away());
    }

    [Fact]
    public void Nicol_Bolas_the_Ravager_makes_them_discard_and_ascends()
    {
        var game = Start();
        var (card, mine) = (Held(game, "Swamp", P1), Held(game, "Swamp"));
        var it = Play(game, "Nicol Bolas, the Ravager // Nicol Bolas, the Arisen", "{1}{U}{B}{R}");
        Assert.Equal((Zone.Graveyard, Zone.Hand, "4/4 Flying"), (In(game, card), In(game, mine), Is(game, it)));
        OnlyAsASorcery(game, it, "{4}{U}{B}{R}");
        Pay(game, it, "{4}{U}{B}{R}");
        Assert.Equal((7, "Black Blue Red Planeswalker Bolas"), (Loyalty(game, it), string.Join(" ", Looks(game, it).Split(' ').OrderBy(x => x is "Planeswalker" ? 1 : x is "Bolas" ? 2 : 0).ThenBy(x => x))));
    }

    [Fact]
    public void Nicol_Bolas_the_Arisen_raises_the_dead_and_ends_a_library()
    {
        var game = Start(new Do("Foe|Ox|P1"));
        var foe = Foe(game, 9, 11);
        var it = Put(game, "Nicol Bolas, the Ravager // Nicol Bolas, the Arisen");
        Settle(game);
        Pay(game, it, "{4}{U}{B}{R}");
        Loyal(game, it, 2);
        Assert.Equal(2, Hand(game));
        Loyal(game, it, -3);
        Assert.Equal(10, Damage(game, foe));
        var ox = Grave(game, Creature("Ox"), P1);
        Grave(game, Thing("Tome", "{1}", "Artifact"), P1);
        Grave(game, Thing("Sage", "{1}", "Planeswalker") with { Loyalty = 3 });
        Loyal(game, it, -4);
        Assert.Equal((Zone.Battlefield, P0, "Ox,Sage"), (In(game, ox), game.State.Object(ox).Controller, Offer(game)));
        var last = game.State.Player(P1).Library[^1];
        var count = Library(game, P1);
        Loyal(game, it, -12, with: 13);
        Assert.Equal((1, count - 1), (Library(game, P1), game.State.Player(P1).Exile.Count));
        Assert.Equal(last, game.State.Player(P1).Library[0]);
    }

    [Fact]
    public void Mu_Yanling_Sky_Dancer_grounds_a_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3, keywords: "Flying Haste");
        var it = Play(game, "Mu Yanling, Sky Dancer", "{1}{U}{U}");
        Assert.Equal(2, Loyalty(game, it));
        Loyal(game, it, 2);
        Assert.Equal("1/3 Haste", Is(game, foe));
        Turn(game, P1);
        Assert.Equal("1/3 Haste", Is(game, foe));
        Turn(game, P0);
        Assert.Equal("3/3 Flying,Haste", Is(game, foe));
        Loyal(game, it, -3);
        Assert.Equal("4/4 Blue Creature Bird Elemental", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void Mu_Yanling_Sky_Dancer_lets_Islands_draw()
    {
        var game = Start();
        var it = Put(game, "Mu Yanling, Sky Dancer");
        var (island, plains, theirs) = (Put(game, "Island"), Put(game, "Plains"), Put(game, "Island", P1));
        Loyal(game, it, -8, with: 9);
        Dies(game, it);
        Assert.Equal((false, false), (Abilities(game, plains).Count > 0, Abilities(game, theirs, P1).Count > 0));
        Pay(game, island, "{T}", "draw");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Wrenn_and_Six_returns_a_land_and_burns()
    {
        var game = Start(new Do("Swamp|P1"));
        var it = Play(game, "Wrenn and Six", "{R}{G}");
        Assert.Equal(3, Loyalty(game, it));
        var (swamp, ox) = (Grave(game, "Swamp"), Grave(game, Creature("Ox")));
        Grave(game, "Island", P1);
        Loyal(game, it, 1);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, swamp), In(game, ox)));
        Loyal(game, it, -1);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Wrenn_and_Six_gives_spells_retrace()
    {
        var game = Start(new Do("P1|Swamp"));
        var it = Put(game, "Wrenn and Six");
        Loyal(game, it, -7, with: 8);
        Dies(game, it);
        var (bolt, ox) = (Grave(game, "Lightning Bolt"), Grave(game, Creature("Ox", cost: "{1}")));
        var theirs = Grave(game, "Lightning Bolt", P1);
        Held(game, Creature("Bull"));
        Assert.False(For(game, bolt, "{R}"));
        var swamp = Held(game, "Swamp");
        Assert.Equal((false, false, false), (For(game, ox, "{1}"), For(game, bolt, ""), For(game, theirs, "{R}")));
        As(game, bolt, "{R}", "with retrace");
        Assert.Equal((17, Zone.Graveyard, Zone.Graveyard, "Bull"), (Life(game, P1), In(game, bolt), In(game, swamp), HandOf(game)));
    }

    [Fact]
    public void Jace_Unraveler_of_Secrets_counters_the_first_spell_of_a_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Jace, Unraveler of Secrets", "{3}{U}{U}");
        Assert.Equal(5, Loyalty(game, it));
        Loyal(game, it, 1);
        Assert.Equal(("1", 1), (Scried(game), Hand(game)));
        Loyal(game, it, -2);
        Assert.Equal(Zone.Hand, In(game, foe));
        Loyal(game, it, -8, with: 8);
        Assert.Equal(Zone.Graveyard, In(game, it));
        ObjectId Ox(PlayerId by) => As(game, Creature("Ox", cost: "{1}") with { Keywords = ["Flash"] }, "{1}", by: by);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, Zone.Battlefield), (In(game, Ox(P0)), In(game, Ox(P1)), In(game, Ox(P1))));
        Turn(game, P1);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, Ox(P1)), In(game, Ox(P1))));
    }

    [Theory]
    [InlineData("{u}", "{U}")]
    [InlineData("{w}", "{W}")]
    [InlineData("{r}", "{R}")]
    public void Narset_of_the_Ancient_Way_gives_mana_for_noncreature_spells(string color, string mana)
    {
        var game = Start(new Do(says: color));
        var it = Play(game, "Narset of the Ancient Way", "{1}{U}{R}{W}");
        Loyal(game, it, 1);
        Assert.Equal((5, 22), (Loyalty(game, it), Life(game)));
        game.Emit(new PriorityGiven(P0));
        var (ox, rune, off) = (Held(game, Creature("Ox", cost: mana)), Held(game, Thing("Rune", mana, "Enchantment")), Held(game, Trick("{G}")));
        game.Emit(new PriorityGiven(P0));
        var can = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((false, true, false), (can.Contains(ox), can.Contains(rune), can.Contains(off)));
    }

    [Theory]
    [InlineData("Ox", 3)]
    [InlineData("Swamp", 0)]
    public void Narset_of_the_Ancient_Way_discards_to_burn(string discards, int damage)
    {
        var game = Start(new Do(discards + "|Foe"));
        var foe = Foe(game, 9, 9);
        var it = Put(game, "Narset of the Ancient Way");
        Held(game, Creature("Ox", cost: "{3}"));
        Held(game, "Swamp");
        Loyal(game, it, -2);
        Assert.Equal((damage, 2, 1), (Damage(game, foe), Hand(game), Buried(game)));
    }

    [Fact]
    public void Narset_of_the_Ancient_Way_leaves_an_emblem_that_burns()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Narset of the Ancient Way");
        Loyal(game, it, -6, with: 7);
        Spell(game, "{1}", "Artifact");
        Assert.Equal(18, Life(game, P1));
        As(game, Creature("Ox", cost: "{1}"), "{1}");
        Spell(game, "{1}", by: P1);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("Swamp|Island", 2)]
    [InlineData("Swamp", 1)]
    [InlineData("none", 0)]
    public void Daretti_Scrap_Savant_discards_up_to_two(string wants, int drawn)
    {
        var game = Start(new Do(wants, few: true));
        Held(game, "Swamp");
        Held(game, "Island");
        Held(game, "Plains");
        var it = Play(game, "Daretti, Scrap Savant", "{3}{R}");
        Loyal(game, it, 2);
        Assert.Equal((5, drawn, 3, 40 - drawn), (Loyalty(game, it), Buried(game), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Daretti_Scrap_Savant_trades_an_artifact(bool has)
    {
        var game = Start(new Do("Giant|Stone"));
        var it = Put(game, "Daretti, Scrap Savant");
        var giant = Grave(game, Thing("Giant", "{9}", "Artifact"));
        Grave(game, Thing("Theirs", "{9}", "Artifact"), P1);
        var stone = has ? Stone(game) : default;
        Loyal(game, it, -2);
        Assert.Equal(has ? Zone.Battlefield : Zone.Graveyard, In(game, giant));
        if (has) Assert.Equal(Zone.Graveyard, In(game, stone));
    }

    [Fact]
    public void Daretti_Scrap_Savant_leaves_an_emblem_that_mends()
    {
        var game = Start();
        var it = Put(game, "Daretti, Scrap Savant");
        Loyal(game, it, -10, with: 11);
        var (stone, theirs, milled, token) = (Stone(game), Stone(game, P1), Grave(game, Thing("Rock", "{1}", "Artifact")), Put(game, Thing("Scrap", "", "Artifact") with { IsToken = true }, P0));
        Dies(game, stone);
        Dies(game, theirs);
        Dies(game, token);
        Assert.Equal(Zone.Graveyard, In(game, stone));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, Zone.Graveyard), (In(game, stone), In(game, theirs), In(game, milled)));
    }

    [Fact]
    public void Tezzeret_Betrayer_of_Flesh_makes_the_first_artifact_ability_cheaper()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Tezzeret, Betrayer of Flesh", "{2}{U}{U}");
        Mine(game);
        var second = Put(game, "Dragon Blood");
        Assert.Equal((true, false), (Offered(game, second, "{1}"), Offered(game, second, "{0}")));
        Use(game, second);
        game.Emit(new Untapped(second));
        Assert.Equal((false, true), (Offered(game, second, "{1}"), Offered(game, second, "{3}")));
        Turn(game, P0);
        Assert.True(Offered(game, second, "{1}"));

    }

    [Theory]
    [InlineData("Swamp", 2, 2)]
    [InlineData("Stone", 1, 3)]
    public void Tezzeret_Betrayer_of_Flesh_draws_two_for_an_artifact_or_two_cards(string wants, int discarded, int hand)
    {
        var game = Start(new Do(wants + "|Swamp|Island", yes: wants == "Stone"));
        Held(game, "Swamp");
        Held(game, Thing("Stone", "{1}", "Artifact"));
        var it = Put(game, "Tezzeret, Betrayer of Flesh");
        Loyal(game, it, 1);
        Assert.Equal((5, discarded, hand), (Loyalty(game, it), Buried(game), Hand(game)));
    }

    [Theory]
    [InlineData("Stone", "4/4 Colorless Artifact Creature")]
    [InlineData("Smuggler's Copter", "3/3 Colorless Artifact Creature Vehicle")]
    public void Tezzeret_Betrayer_of_Flesh_wakes_an_artifact_for_good(string card, string looks)
    {
        var game = Start(new Do(card));
        var id = card == "Stone" ? Stone(game) : Put(game, card);
        var it = Put(game, "Tezzeret, Betrayer of Flesh");
        Loyal(game, it, -2);
        Assert.Equal(looks, Looks(game, id));
        Dies(game, it);
        Turn(game, P0);
        Assert.Equal(looks, Looks(game, id));
    }

    [Fact]
    public void Tezzeret_Betrayer_of_Flesh_leaves_an_emblem_that_draws()
    {
        var game = Start();
        var it = Put(game, "Tezzeret, Betrayer of Flesh");
        Loyal(game, it, -6, with: 7);
        var (stone, mine, theirs) = (Stone(game), Mine(game), Stone(game, P1));
        Tire(game, mine, theirs);
        Settle(game);
        Assert.Equal(0, Hand(game));
        Tire(game, stone);
        Settle(game);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Rune:2:Instant", "", "Rune")]
    [InlineData("Ox:2", "Ox", "")]
    [InlineData("Plains", "Plains", "")]
    public void Chandra_Chill_of_Compliance_keeps_the_spell_she_surveils(string card, string buried, string hand)
    {
        var game = Start();
        var it = Play(game, "Chandra, Chill of Compliance", "{1}{U}{U}");
        Say(game, "surveil", card.Split(':')[0]);
        Say(game, "graveyard", card.Split(':')[0]);
        Deck(game, card);
        Loyal(game, it, 1, "surveil");
        Assert.Equal((4, "1", buried, hand), (Loyalty(game, it), Surveiled(game), GraveOf(game), HandOf(game)));
    }

    [Fact]
    public void Chandra_Chill_of_Compliance_gives_mana_for_noncreature_spells()
    {
        var game = Start();
        var it = Put(game, "Chandra, Chill of Compliance");
        Loyal(game, it, 1, "add");
        var (ox, rune) = (Held(game, Creature("Ox", cost: "{U}")), Held(game, Trick("{U}")));
        game.Emit(new PriorityGiven(P0));
        var can = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((false, true), (can.Contains(ox), can.Contains(rune)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Chandra_Chill_of_Compliance_freezes_for_x(int x)
    {
        var game = Start(new Do("Stone", number: x));
        var (stone, charm) = (Stone(game, P1), Charm(game, P1));
        var it = Put(game, "Chandra, Chill of Compliance");
        game.Take(Abilities(game, it).Single(a => a.Text.Contains("stun")), P0);
        Settle(game);
        Assert.Equal((true, x, 3 - x), (Tapped(game, stone), Counters(game, stone, "stun"), Loyalty(game, it)));
        Assert.DoesNotContain("Charm", Offer(game) ?? "");
        Assert.False(Tapped(game, charm));
    }

    [Fact]
    public void Chandra_Chill_of_Compliance_leaves_an_emblem_that_draws()
    {
        var game = Start();
        var it = Put(game, "Chandra, Chill of Compliance");
        Loyal(game, it, -6, with: 7);
        Spell(game, "{1}", by: P1);
        Assert.Equal(0, Hand(game));
        As(game, Creature("Ox", cost: "{1}"), "{1}");
        Spell(game, "{1}");
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Dack_Fayden_turns_over_a_players_cards(string who)
    {
        var game = Start(new Do(who));
        var player = who == "P0" ? P0 : P1;
        var it = Play(game, "Dack Fayden", "{1}{U}{R}");
        Held(game, "Swamp", player);
        Loyal(game, it, 1);
        Assert.Equal((4, 1, 2, 38), (Loyalty(game, it), Hand(game, player), Buried(game, player), Library(game, player)));
    }

    [Fact]
    public void Dack_Fayden_steals_what_he_or_his_spells_aim_at()
    {
        var game = Start(new Do("Stone|Foe"));
        var (stone, foe, other) = (Stone(game, P1), Foe(game), Foe(game, name: "Other"));
        var it = Put(game, "Dack Fayden");
        Loyal(game, it, -2);
        string Whose() => string.Join(",", new[] { stone, foe, other }.Select(x => game.State.Object(x).Controller.Value));
        Assert.Equal("0,1,1", Whose());
        Dies(game, it);
        Turn(game, P0);
        Assert.Equal("0,1,1", Whose());
        it = Put(game, "Dack Fayden");
        Loyal(game, it, -6, with: 7);
        Dies(game, it);
        Cast(game, "Giant Growth");
        Assert.Equal("0,0,1", Whose());
        Turn(game, P1);
        Assert.Equal("0,0,1", Whose());
    }

    [Fact]
    public void Liliana_the_Last_Hope_withers_until_her_next_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        var it = Play(game, "Liliana, the Last Hope", "{1}{B}{B}");
        Assert.Equal(3, Loyalty(game, it));
        Loyal(game, it, 1);
        Assert.Equal("1/2", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, foe));
        Turn(game, P0);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData("Ox", "Ox")]
    [InlineData("Old", "Old")]
    [InlineData("none", "")]
    public void Liliana_the_Last_Hope_mills_two_and_takes_a_creature(string wants, string hand)
    {
        var game = Start(new Do(wants, yes: wants != "none", few: true));
        Grave(game, Creature("Old"));
        Grave(game, Creature("Theirs"), P1);
        Deck(game, "Ox:3 Rune:1:Sorcery Bull:2");
        var it = Put(game, "Liliana, the Last Hope");
        Loyal(game, it, -2);
        Assert.Equal((hand, "Bull", hand == "" ? 3 : 2), (HandOf(game), Tops(game, 1), Buried(game)));
    }

    [Fact]
    public void Liliana_the_Last_Hope_leaves_an_emblem_of_Zombies()
    {
        var game = Start();
        var it = Put(game, "Liliana, the Last Hope");
        Loyal(game, it, -7, with: 8);
        Foe(game, type: "Zombie");
        Go(game, Step.End);
        Assert.Equal("2/2 Black Creature Zombie, 2/2 Black Creature Zombie", Made(game));
        Begin(game, Step.End, P1);
        Assert.Equal(2, Tokens(game).Count);
        Begin(game, Step.End);
        Assert.Equal(6, Tokens(game).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Kaito_Shizuki_draws_and_discards_unless_you_attacked(bool attacked)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Kaito Shizuki", "{1}{U}{B}");
        if (attacked) Fight(game, [mine]);
        Begin(game, Step.Main2);
        Loyal(game, it, 1);
        Assert.Equal((4, attacked ? 1 : 0, attacked ? 0 : 1), (Loyalty(game, it), Hand(game), Buried(game)));
        Go(game, Step.End);
        Assert.True(game.State.Object(it).PhasedOut);
        Turn(game, P1, Step.Untap, Step.End);
        Assert.True(game.State.Object(it).PhasedOut);
        Turn(game, P0, Step.Untap, Step.End);
        Assert.Equal((false, 4), (game.State.Object(it).PhasedOut, Loyalty(game, it)));
    }

    [Fact]
    public void Kaito_Shizuki_sends_Ninjas_that_fetch_creatures()
    {
        var game = Start(new Do("Shade|Green"));
        var it = Put(game, "Kaito Shizuki");
        Loyal(game, it, -2);
        var ninja = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Blue Creature Ninja", Looks(game, ninja));
        var foe = Foe(game);
        Loyal(game, it, -7, with: 8);
        var (shade, green) = (Top(game, Creature("Shade", cost: "{B}")), Top(game, Creature("Green")));
        game.Emit(new SummoningSicknessCleared(P0));
        var shuffled = Happened<LibraryShuffled>(game);
        Fight(game, [ninja], (foe, ninja));
        Assert.Equal((19, Zone.Battlefield, Zone.Library), (Life(game, P1), In(game, shade), In(game, green)));
        Assert.Equal(1, Happened<LibraryShuffled>(game) - shuffled);
    }

    [Theory]
    [InlineData("Chandra, Chill of Compliance", "Add {U}", "Surveil 1")]
    [InlineData("Jaya Ballard", "Add {R}{R}{R}", "Discard up to three")]
    [InlineData("Sarkhan, Fireblood", "Add two mana", "You may discard a card")]
    public void Two_loyalty_abilities_of_one_cost_are_each_offered_in_their_own_words(string card, params string[] words)
    {
        var game = Start();
        var offered = Abilities(game, Put(game, card)).Where(x => x.Text.StartsWith("[+1]")).Select(x => x.Text).ToList();
        Assert.Equal(2, offered.Count);
        Assert.All(words, x => Assert.Single(offered, text => text.Contains(x, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Outrageous_Robbery_hides_the_cards_from_whom_it_robs()
    {
        var game = Start(new Do("P1", number: 2));
        var top = game.State.Player(P1).Library.Take(2).ToList();
        As(game, "Outrageous Robbery", "{2}{B}{B}");
        Assert.All(top, x => Assert.Equal((Zone.Exile, true, true, false), (In(game, x), game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0), game.State.Object(x).IsKnownTo(P1))));
        Land(game, top[0]);
        Assert.Equal((Zone.Battlefield, P0), (In(game, top[0]), game.State.Object(top[0]).Controller));
    }
}
