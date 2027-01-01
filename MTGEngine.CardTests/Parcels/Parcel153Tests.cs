using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 153: spells of one short line no other card has.</summary>
public sealed class Parcel153Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public Func<GameState, Decision, DecisionResponse> Says = null;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (Says?.Invoke(state, decision) is { } said) return said;
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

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

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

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

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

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

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>"2-1": the cards this player has drawn and discarded so far.</summary>
    static string Flow(Game game, PlayerId? of = null)
    {
        var who = of ?? P0;
        return $"{game.Log.OfType<Drew>().Count(x => x.Player == who && x.Card is not null)}-{game.Log.OfType<Discarded>().Count(x => x.Player == who)}";
    }

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>Taps or uses it for mana with an empty pool: the symbols it made.</summary>
    static string Makes(Game game, ObjectId source)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == source || x is ActivateAbility use && use.Source == source), P0);
        game.TapsForManaByHand = [];
        var pool = game.P0().Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    static ObjectId Walker(Game game, int loyalty = 5, PlayerId? owner = null, string name = "Walker", string subtype = "Ajani")
    {
        var id = Put(game, Thing(name, "{3}", "Planeswalker") with { Subtypes = [subtype] }, owner ?? P0);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Counters(game, id, "loyalty")));
        Settle(game);
        return id;
    }

    static TurnFaceUp Turning(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().SingleOrDefault(x => x.Permanent == card);
    }

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static ObjectId Exiled(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Exile);

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

    static string Names(Game game, PlayerId? of = null) => string.Join(",", Tokens(game, of).Select(x => x.Card.Name).Order());

    [Fact]
    public void Wing_Storm_deals_each_player_twice_their_own_fliers()
    {
        var game = Start();
        Mine(game, keywords: "Flying"); Mine(game, keywords: "Flying"); Mine(game); Foe(game, keywords: "Flying"); Foe(game);
        Play(game, "Wing Storm", "{2}{G}");
        Assert.Equal("16:18", Lives(game));
        Assert.Equal(2, game.Log.OfType<DamageDealt>().Count(x => x.Target.IsPlayer));
    }

    [Theory]
    [InlineData("Foe", "Graveyard,Battlefield")]
    [InlineData("", "Battlefield,Battlefield")]
    public void Windgraces_Judgment_destroys_a_nonland_permanent_of_an_opponent_or_none(string at, string zones)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        Stone(game, P1); Put(game, "Plains", P1);
        Say(game, "target", at);
        Play(game, "Windgrace's Judgment", "{3}{B}{G}");
        Assert.Equal(("Foe,Stone", zones), (Offer(game), Zones(game, foe, mine)));
    }

    [Fact]
    public void Abrupt_Decay_destroys_what_costs_three_or_less_and_cant_be_countered()
    {
        var game = Start(new Do("Small"), new Do("Abrupt Decay"));
        var small = Foe(game, name: "Small", cost: "{2}{G}");
        Foe(game, name: "Large", cost: "{3}{G}"); Token(game, P1); Charm(game, P1); Put(game, "Plains", P1);
        var decay = Play(game, "Abrupt Decay", "{B}{G}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1, settle: false);
        Assert.Equal("Abrupt Decay", Offer(game, who: P1));
        Settle(game);
        Assert.Equal("Charm,Small,Tok", Offer(game));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, small), In(game, decay)));
        Assert.Empty(game.Log.OfType<Countered>());
    }

    [Fact]
    public void Iridian_Maelstrom_spares_only_what_has_all_five_colors()
    {
        var game = Start();
        Mine(game, name: "All", cost: "{W}{U}{B}{R}{G}"); Foe(game, name: "Theirs", cost: "{W}{U}{B}{R}{G}");
        Mine(game, name: "Four", cost: "{W}{U}{B}{R}"); Foe(game, name: "None", cost: "{3}"); Charm(game, P1);
        Play(game, "Iridian Maelstrom", "{W}{U}{B}{R}{G}");
        Assert.Equal(("All", "Charm,Theirs"), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("Strong")]
    [InlineData("Tough")]
    public void Repel_Calamity_takes_four_power_or_four_toughness(string at)
    {
        var game = Start(new Do(at));
        Foe(game, 4, 1, "Strong"); Foe(game, 1, 4, "Tough"); Foe(game, 3, 3, "Neither");
        Play(game, "Repel Calamity", "{1}{W}");
        Assert.Equal(("Strong,Tough", at), (Offer(game), GraveOf(game, P1)));
    }

    [Fact]
    public void Cut_Down_adds_power_and_toughness()
    {
        var game = Start(new Do("Five"));
        Foe(game, 3, 2, "Five"); Foe(game, 3, 3, "Six"); Foe(game, 1, 5, "Long"); Foe(game, 0, 5, "Wall");
        var grown = Foe(game, 2, 2, "Grown"); Count(game, grown, "+1/+1", 1);
        Play(game, "Cut Down", "{B}");
        Assert.Equal(("Five,Wall", "Five"), (Offer(game), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData(3, "Two", "One")]
    [InlineData(0, "", "")]
    [InlineData(10, "Three,Two", "One,Three")]
    public void Expel_the_Interlopers_destroys_from_the_chosen_power_up(int number, string mine, string theirs)
    {
        var game = Start(new Do(number: number));
        Mine(game, 2, 5, "Two"); Mine(game, 3, 3, "Three"); Foe(game, 1, 1, "One"); Foe(game, 3, 1, "Three");
        Play(game, "Expel the Interlopers", "{3}{W}{W}");
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
        var asked = Assert.Single(Of(game).Asked.OfType<ChooseNumber>());
        Assert.Equal((0, 10), (asked.Min, asked.Max));
    }

    [Fact]
    public void Fell_the_Mighty_destroys_what_is_stronger_than_the_target_as_it_resolves()
    {
        var game = Start(new Do("Mark"));
        var mark = Mine(game, 3, 3, "Mark"); Mine(game, 4, 4, "Four"); Foe(game, 5, 5, "Veiled", keywords: "Hexproof"); Foe(game, 3, 3, "Equal"); Foe(game, 6, 6, "Six");
        Play(game, "Fell the Mighty", "{4}{W}", settle: false);
        Count(game, mark, "+1/+1", 1);
        Assert.Equal(("Four,Mark", "Equal"), (Board(game), Board(game, P1)));
    }

    [Fact]
    public void Trip_Wire_takes_a_rider()
    {
        var game = Start();
        Foe(game, name: "Rider", keywords: "Horsemanship"); Foe(game);
        Play(game, "Trip Wire", "{2}{G}");
        Assert.Equal(("Rider", "Foe"), (Offer(game), Board(game, P1)));
    }

    [Fact]
    public void Extinction_destroys_one_creature_type_everywhere()
    {
        var game = Start();
        Say(game, "type", "Goblin");
        Mine(game, name: "Mob", type: "Goblin Warrior"); Mine(game); Foe(game, name: "Gob", type: "Goblin"); Foe(game, name: "Shape", type: "Shapeshifter", keywords: "Changeling"); Foe(game, type: "Elf");
        Play(game, "Extinction", "{4}{B}");
        Assert.Equal(("Mine", "Foe"), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("Make Your Move", "{2}{W}", "Graveyard")]
    [InlineData("Exorcise", "{1}{W}", "Exile")]
    public void Make_Your_Move_and_Exorcise_take_artifacts_enchantments_and_the_strong(string card, string mana, string zone)
    {
        foreach (var at in new[] { "Four", "Stone", "Charm" })
        {
            var game = Start(new Do(at));
            Foe(game, 4, 1, "Four"); Foe(game, 3, 5, "Three"); Stone(game, P1); Charm(game, P1); Put(game, Golem(power: 1), P1); Put(game, "Plains", P1);
            Play(game, card, mana);
            Assert.Equal("Charm,Four,Golem,Stone", Offer(game));
            Assert.Equal(at, zone == "Exile" ? ExileOf(game, P1) : GraveOf(game, P1));
        }
    }

    [Fact]
    public void Strip_Bare_destroys_every_aura_and_equipment_on_the_target_alone()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var worn = new[] { Wear(game, "Bonesplitter", foe, P1), Wear(game, "Pacifism", foe), Wear(game, "Holy Strength", foe, P1), Wear(game, "Bonesplitter", other, P1) };
        Play(game, "Strip Bare", "{W}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield", "2/2"), (Zones(game, worn), PT(game, foe)));
    }

    [Fact]
    public void End_Hostilities_takes_creatures_and_what_is_on_them()
    {
        var game = Start();
        var (foe, mine, land) = (Foe(game), Mine(game), Put(game, "Plains", P1));
        var on = new[] { foe, mine, Wear(game, "Bonesplitter", mine), Wear(game, "Pacifism", foe), Put(game, "Bonesplitter"), Wear(game, "Wild Growth", land, P1), land };
        Play(game, "End Hostilities", "{3}{W}{W}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, on));
    }

    [Fact]
    public void Plague_Spores_takes_a_nonblack_creature_and_a_land_past_regeneration()
    {
        var game = Start(new Do("River Boa|Plains"));
        var (boa, land, spare) = (Put(game, "River Boa", P1), Put(game, "Plains", P1), Put(game, "Plains", P1));
        Foe(game, name: "Dark", cost: "{B}");
        Use(game, boa, "regenerate", P1);
        Play(game, "Plague Spores", "{4}{B}{R}");
        Assert.DoesNotContain(Offers(game), x => x.Contains("Dark"));
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, boa, land, spare));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 0)]
    public void Skull_Rend_burns_and_takes_two_cards_at_random(int held, int left)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Junk(game, P1);
        Junk(game);
        Play(game, "Skull Rend", "{3}{B}{R}");
        Assert.Equal(("20:18", left, 1), (Lives(game), Hand(game, P1), Hand(game)));
        Assert.Empty(Of(game, P1).Asked);
    }

    [Theory]
    [InlineData("P1", 2, 0)]
    [InlineData("P0", 0, 3)]
    public void Wits_End_empties_the_targets_hand(string at, int mine, int theirs)
    {
        var game = Start(new Do(at));
        Junk(game); Junk(game); Junk(game, P1); Junk(game, P1); Junk(game, P1);
        Play(game, "Wit's End", "{5}{B}{B}");
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Orcish_Catapult_scatters_x_counters_by_lot()
    {
        var game = Start();
        var hit = Enumerable.Range(0, 6).Select(i => i % 2 == 0 ? Mine(game, 2, 9) : Foe(game, 2, 9)).ToArray();
        var veiled = Foe(game, 2, 9, keywords: "Hexproof");
        As(game, "Orcish Catapult", "{5}{R}{R}");
        Assert.Equal((5, 0), (hit.Sum(x => Counters(game, x, "-0/-1")), Counters(game, veiled, "-0/-1")));
        Assert.All(hit, x => Assert.Equal($"2/{9 - Counters(game, x, "-0/-1")}", PT(game, x)));
        Assert.All(Of(game).Asked.OfType<ChooseTargets>(), x => Assert.Equal(x.Candidates.Count, x.Min));
    }

    [Theory]
    [InlineData("{U}{U}", 1)]
    [InlineData("{6}{U}{U}", 8)]
    public void Mathemagics_draws_two_to_the_power_of_x(string mana, int drawn)
    {
        var game = Start(new Do("P1"));
        As(game, "Mathemagics", mana);
        Assert.Equal((0, drawn), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Depopulate", "{W}{U}", 2, "{W}", 2)]
    [InlineData("Shatter the Sky", "{G}", 4, "{G}", 3)]
    public void Depopulate_and_Shatter_the_Sky_give_a_card_to_who_has_such_a_creature(string card, string cost, int power, string other, int less)
    {
        var game = Start();
        Mine(game, power, 2, "One", cost: cost); Mine(game, power, 2, "Two", cost: cost); Foe(game, less, 6, cost: other);
        Play(game, card, "{2}{W}{W}");
        Assert.Equal((1, 0, "", ""), (Hand(game), Hand(game, P1), Board(game), Board(game, P1)));
        var (drew, died) = (game.Log.ToList().FindIndex(x => x is Drew), game.Log.ToList().FindIndex(x => x is Destroyed));
        Assert.True(0 <= drew && drew < died);
    }

    [Theory]
    [InlineData("20", "20:7")]
    [InlineData("7", "7:20")]
    public void Reverse_the_Sands_swaps_the_life_totals_or_leaves_them(string mine, string lives)
    {
        var game = Start(new Do(says: mine));
        Gain(game, -13);
        Play(game, "Reverse the Sands", "{6}{W}{W}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Telim_Tors_Edict_exiles_what_you_own_or_control_and_draws_next_upkeep()
    {
        var game = Start(new Do("Lent"));
        var (lent, got) = (Mine(game, name: "Lent"), Foe(game, name: "Got"));
        game.Emit(new ControlChanged(lent, P1)); game.Emit(new ControlChanged(got, P0));
        Foe(game); Mine(game);
        Play(game, "Telim'Tor's Edict", "{R}");
        Assert.Equal(("Got,Lent,Mine", Zone.Exile, 0), (Offer(game), In(game, lent), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Blazing_Hope_needs_power_as_great_as_your_life()
    {
        var game = Start(new Do("Five"));
        Gain(game, -15); Foe(game, 5, 5, "Five"); Foe(game, 4, 4, "Four"); Foe(game, 6, 6, "Six");
        Play(game, "Blazing Hope", "{W}");
        Assert.Equal(("Five,Six", "Five"), (Offer(game), ExileOf(game, P1)));
    }

    [Theory]
    [InlineData("Flier")]
    [InlineData("Stone")]
    [InlineData("Charm")]
    public void Shoot_Down_exiles_an_artifact_an_enchantment_or_a_flier(string at)
    {
        var game = Start(new Do(at));
        Foe(game, name: "Flier", keywords: "Flying"); Foe(game); Stone(game, P1); Charm(game, P1);
        Play(game, "Shoot Down", "{3}{G}");
        Assert.Equal(("Charm,Flier,Stone", at), (Offer(game), ExileOf(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Time_to_Reflect_finds_who_met_a_Zombie_in_combat(bool zombieAttacks)
    {
        var game = Start(new Do("Met"));
        var (zombie, met) = zombieAttacks ? (Mine(game, 1, 1, "Dead", "Zombie"), Foe(game, 3, 3, "Met")) : (Foe(game, 1, 1, "Dead", "Zombie"), Mine(game, 3, 3, "Met"));
        var (bear, other) = (Mine(game, 1, 5, "Mine"), Foe(game, 1, 5, "Foe"));
        var it = Held(game, "Time to Reflect");
        Assert.False(For(game, it, "{W}"));
        Fight(game, [zombieAttacks ? zombie : met, bear], [(zombieAttacks ? met : zombie, zombieAttacks ? zombie : met), (other, bear)]);
        Assert.Equal(Zone.Graveyard, In(game, zombie));
        game.Emit(new StepBegan(Step.Main2, P0));
        As(game, it, "{W}");
        Assert.Equal(("Met", Zone.Exile), (Offer(game), In(game, met)));
    }

    [Theory]
    [InlineData("Ghost")]
    [InlineData("Baithook Angler // Hook-Haunt Drifter")]
    [InlineData("Charm")]
    public void Thraben_Exorcism_exiles_a_Spirit_a_creature_with_disturb_or_an_enchantment(string at)
    {
        var game = Start(new Do(at));
        Foe(game, name: "Ghost", type: "Spirit"); Put(game, "Baithook Angler // Hook-Haunt Drifter", P1); Charm(game, P1); Foe(game); Stone(game, P1);
        Play(game, "Thraben Exorcism", "{1}{W}");
        Assert.Equal(("Baithook Angler // Hook-Haunt Drifter,Charm,Ghost", at), (Offer(game), ExileOf(game, P1)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Time_Stretch_gives_the_target_two_turns(string at)
    {
        var game = Start(new Do(at));
        Play(game, "Time Stretch", "{8}{U}{U}");
        Assert.Equal(Enumerable.Repeat(at == "P0" ? P0 : P1, 2), game.ExtraTurns);
    }

    [Fact]
    public void Clone_Legion_copies_each_creature_of_the_target_player()
    {
        var game = Start(new Do("P1"));
        Mine(game); Stone(game, P1);
        Count(game, Foe(game), "+1/+1", 2); Put(game, "Elvish Visionary", P1); Token(game, P1);
        Play(game, "Clone Legion", "{7}{U}{U}");
        Assert.Equal(("Elvish Visionary,Foe,Tok", 1, 1), (Names(game), Hand(game), Hand(game, P1)));
        Assert.Equal("2/2", PT(game, Tokens(game).Single(x => x.Card.Name == "Foe").Id));
    }

    [Fact]
    public void Ashuzas_Breath_rolls_for_each_creature()
    {
        var game = Start();
        var all = Enumerable.Range(0, 30).Select(i => i % 2 == 0 ? Mine(game, 1, 9) : Foe(game, 1, 9)).ToArray();
        Play(game, "Ashuza's Breath", "{1}{R}");
        Assert.Equal([0, 1, 2], all.Select(x => Damage(game, x)).Distinct().Order());
        Assert.Equal("20:20", Lives(game));
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(3, 1)]
    [InlineData(2, 2)]
    public void Cut_the_Tethers_asks_each_Spirits_owner(int mana, int back)
    {
        var game = Start(new Do(yes: false));
        var spirits = new[] { Foe(game, name: "Ghost", type: "Spirit"), Foe(game, name: "Lent", type: "Spirit") };
        game.Emit(new ControlChanged(spirits[1], P0));
        Foe(game);
        Pool(game, $"{{{mana}}}", P1);
        Play(game, "Cut the Tethers", "{2}{U}{U}");
        Assert.Equal((back, mana % 3, 1), (Hand(game, P1), game.P1().Pool.Total, On(game, "Foe", P1)));
        Assert.Equal(2 - back, spirits.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData(true, false, 0, "18:20")]
    [InlineData(false, true, 0, "20:18")]
    [InlineData(false, false, 2, "20:20")]
    public void Cleansing_lets_any_player_keep_a_land_for_a_life(bool me, bool them, int gone, string lives)
    {
        var game = Start(new Do(yes: me), new Do(yes: them));
        var lands = new[] { Put(game, "Forest"), Put(game, "Plains", P1) };
        Play(game, "Cleansing", "{W}{W}{W}");
        Assert.Equal((gone, lives), (lands.Count(x => In(game, x) == Zone.Graveyard), Lives(game)));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "Foe")]
    [InlineData(2, "Foe,Other")]
    public void Fade_Away_takes_a_permanent_for_each_creature_not_paid_for(int mana, string left)
    {
        var game = Start(second: new Do("Other|Foe"));
        Foe(game); Foe(game, name: "Other"); Charm(game, P1);
        Pool(game, $"{{{mana}}}", P1);
        Play(game, "Fade Away", "{2}{U}");
        Assert.Equal(mana == 0 ? "Charm" : "Charm," + left, Board(game, P1));
    }

    [Theory]
    [InlineData(20, true, "", "Foe,Other", "20:14")]
    [InlineData(5, true, "", "Foe", "20:2")]
    [InlineData(20, false, "", "", "20:20")]
    public void Killing_Wave_has_each_controller_pay_x_life_for_each_creature(int life, bool pays, string mine, string theirs, string lives)
    {
        var game = Start(new Do(yes: false), new Do(yes: pays));
        Mine(game); Foe(game); Foe(game, name: "Other");
        Gain(game, life - 20, P1);
        As(game, "Killing Wave", "{3}{B}");
        Assert.Equal((mine, theirs, lives), (Board(game), Board(game, P1), Lives(game)));
    }

    [Fact]
    public void Blood_Money_pays_for_each_nontoken_creature_destroyed()
    {
        var game = Start();
        Mine(game); Foe(game); Token(game, P1); Foe(game, name: "Lasting", keywords: "Indestructible");
        Play(game, "Blood Money", "{5}{B}{B}");
        Assert.Equal(("Treasure,Treasure", "Lasting"), (Board(game), Board(game, P1)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("Plains")]
    [InlineData("Foe")]
    public void Blatant_Thievery_takes_any_permanent_of_the_opponent_for_good(string at)
    {
        var game = Start(new Do(at));
        Mine(game); Foe(game); Put(game, "Plains", P1);
        Play(game, "Blatant Thievery", "{4}{U}{U}{U}");
        Turn(game, P1); Turn(game, P0);
        Assert.Equal(("Foe,Plains", at, 1), (Offer(game), at == "Foe" ? Board(game).Split(',')[0] : Board(game).Split(',')[1], Board(game, P1).Split(',').Length));
    }

    [Theory]
    [InlineData("B", "BBB")]
    [InlineData("G", "GGG")]
    public void Culling_Ritual_destroys_the_cheap_and_gives_a_mana_for_each(string color, string made)
    {
        var game = Start();
        Say(game, "mana", $"{{{color}}}"); Say(game, "add", $"{{{color}}}");
        Mine(game, cost: "{1}{G}"); Stone(game, P1); Token(game, P1); Foe(game, cost: "{2}{G}"); Foe(game, name: "Lasting", cost: "{G}", keywords: "Indestructible"); Put(game, "Plains", P1);
        Play(game, "Culling Ritual", "{2}{B}{G}");
        Assert.Equal(("", "Foe,Lasting,Plains"), (Board(game), Board(game, P1)));
        Assert.Equal(made, Pooled(game));
    }

    [Fact]
    public void Martyrs_Cry_gives_each_exiled_creatures_controller_a_card()
    {
        var game = Start();
        Mine(game, cost: "{W}"); Foe(game, cost: "{W}"); Foe(game, name: "Gold", cost: "{W}{U}"); Foe(game, name: "Green"); Charm(game, P1);
        Play(game, "Martyr's Cry", "{W}{W}");
        Assert.Equal((1, 2, "Mine", "Foe,Gold", "Charm,Green"), (Hand(game), Hand(game, P1), ExileOf(game), ExileOf(game, P1), Board(game, P1)));
    }

    [Fact]
    public void Natures_Resurgence_draws_for_each_players_own_dead_creatures()
    {
        var game = Start();
        Grave(game, Bear); Grave(game, Bear); Grave(game, Trick()); Grave(game, Bear, P1); Grave(game, Thing("Stone", "{1}", "Artifact"), P1);
        Play(game, "Nature's Resurgence", "{2}{G}{G}");
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Golden_Ratio_counts_different_powers()
    {
        var game = Start();
        Mine(game, 1, 1); Mine(game, 1, 4); Mine(game, 2, 2); Mine(game, -1, 2); Foe(game, 5, 5);
        Play(game, "Golden Ratio", "{1}{G}{U}");
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Sudden_Insight_counts_different_mana_values_but_no_lands()
    {
        var game = Start();
        Grave(game, Trick("{1}{U}")); Grave(game, Trick("{2}")); Grave(game, Trick("{5}")); Grave(game, "Plains"); Grave(game, Trick("{4}"), P1);
        Play(game, "Sudden Insight", "{4}{U}{U}", settle: false);
        Settle(game);
        Assert.Equal(2, Hand(game));
        Grave(game, "Ornithopter");
        Play(game, "Sudden Insight", "{4}{U}{U}");
        Assert.Equal(6, Hand(game));
    }

    [Theory]
    [InlineData(true, 2, "Stone")]
    [InlineData(false, 0, "Mine,Stone")]
    public void Read_the_Runes_discards_a_card_for_each_drawn_unless_something_is_sacrificed(bool gives, int held, string left)
    {
        var game = Start(new Do("Mine|Forest|Gift", yes: gives));
        Mine(game); Stone(game);
        if (gives) Put(game, Thing("Gift", "{1}", "Artifact"), P0);
        As(game, "Read the Runes", gives ? "{2}{U}" : "{2}{U}");
        Assert.Equal((held, left), (Hand(game), Board(game)));
    }

    [Fact]
    public void Subjugate_the_Hobbits_takes_each_creature_of_mana_value_three_or_less()
    {
        var game = Start();
        Foe(game, name: "Three", cost: "{2}{G}"); Foe(game, name: "Four", cost: "{3}{G}"); Token(game, P1); Stone(game, P1);
        Play(game, "Subjugate the Hobbits", "{5}{U}{U}");
        Turn(game, P1);
        Assert.Equal(("Three,Tok", "Four,Stone"), (Board(game), Board(game, P1)));
    }

    [Fact]
    public void Predators_Rapport_gains_power_plus_toughness_as_it_resolves()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, 5); Foe(game, 9, 9);
        Play(game, "Predator's Rapport", "{2}{G}", settle: false);
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(("Mine", "29:20"), (Offer(game), Lives(game)));
    }

    [Fact]
    public void Kayas_Wrath_gains_life_for_your_own_destroyed()
    {
        var game = Start();
        Mine(game); Token(game); Mine(game, name: "Lasting", keywords: "Indestructible"); Foe(game); Foe(game); Foe(game);
        Play(game, "Kaya's Wrath", "{W}{W}{B}{B}");
        Assert.Equal(("22:20", "Lasting", ""), (Lives(game), Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("P1", "20:14")]
    [InlineData("P0", "40:7")]
    public void Beacon_of_Immortality_doubles_a_life_total_and_goes_back(string at, string lives)
    {
        var game = Start(new Do(at));
        Gain(game, -13, P1);
        var it = Play(game, "Beacon of Immortality", "{5}{W}");
        Assert.Equal((lives, Zone.Library, true), (Lives(game), In(game, it), Shuffled(game)));
    }

    [Fact]
    public void Blessed_Reversal_counts_the_attackers()
    {
        var game = Start();
        var foes = new[] { Foe(game), Foe(game) }; Foe(game);
        Turn(game, P1);
        Declare(game, foes);
        As(game, "Blessed Reversal", "{1}{W}");
        Assert.Equal("26:20", Lives(game));
    }

    [Fact]
    public void Reverse_Polarity_gains_twice_what_artifacts_dealt_you_this_turn()
    {
        var game = Start();
        var (golem, foe) = (Put(game, Golem(), P1), Foe(game));
        Hit(game, golem, P0, 9);
        Turn(game, P0);
        Hit(game, golem, P0, 2); Hit(game, golem, P0, 1); Hit(game, foe, P0, 4); Hit(game, golem, P1, 3);
        Play(game, "Reverse Polarity", "{W}{W}");
        Assert.Equal("10:17", Lives(game));
    }

    /// <summary>A card of player 0's outside the game.</summary>
    static ObjectId Outside(Game game, string name)
    {
        var id = new ObjectId(GameState.OutsideIds + game.Log.Count);
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), P0, P0, Zone.Outside)));
        return id;
    }

    [Fact]
    public void Vitalizing_Cascade_gains_x_plus_three()
    {
        var game = Start();
        As(game, "Vitalizing Cascade", "{2}{G}{W}");
        Assert.Equal("25:20", Lives(game));
    }

    [Fact]
    public void Taunt_has_their_creatures_attack_you_in_their_next_turn_alone()
    {
        var game = Start(new Do("P1"));
        Foe(game); Foe(game, 3, 3);
        Play(game, "Taunt", "{U}");
        Plays(game, P1, []);
        Assert.Equal("15:20", Lives(game));
        Plays(game, P0, []); Plays(game, P1, []);
        Assert.Equal("15:20", Lives(game));
    }

    [Fact]
    public void Gather_Specimens_takes_what_would_enter_under_their_control_this_turn()
    {
        var game = Start();
        Turn(game, P1);
        As(game, "Gather Specimens", "{3}{U}{U}{U}");
        As(game, "Elvish Visionary", "{1}{G}", by: P1);
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        As(game, Thing("Stone", "{1}", "Artifact"), "{1}", by: P1);
        Assert.Equal(("Elvish Visionary,Soldier,Soldier", "Stone", 1, 0), (Board(game), Board(game, P1), Hand(game), Hand(game, P1)));
        Turn(game, P0); Turn(game, P1);
        As(game, "Elvish Visionary", "{1}{G}", by: P1);
        Assert.Equal(("Elvish Visionary,Soldier,Soldier", "Elvish Visionary,Stone", 1), (Board(game), Board(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData("life")]
    [InlineData("poison")]
    public void Stunning_Reversal_saves_you_once_this_turn(string from)
    {
        var game = Start();
        var it = Play(game, "Stunning Reversal", "{3}{B}");
        Assert.Equal(Zone.Exile, In(game, it));
        if (from == "poison") game.Emit(new PoisonChanged(P0, 10));
        else game.Emit(new LifeChanged(P0, -26, "test"));
        game.CheckStateAndTriggers();
        Assert.Equal((7, 1, from == "poison"), (Hand(game), Life(game), game.P0().Lost));
        Gain(game, -1);
        Assert.Equal((7, true), (Hand(game), game.P0().Lost));
    }

    [Fact]
    public void Stunning_Reversal_is_over_with_the_turn()
    {
        var game = Start();
        Play(game, "Stunning Reversal", "{3}{B}");
        Turn(game, P1);
        Gain(game, -20);
        Assert.Equal((0, true), (Hand(game), game.P0().Lost));
    }

    [Fact]
    public void Dont_Move_destroys_the_tapped_and_what_is_tapped_until_your_next_turn()
    {
        var game = Start();
        var (mine, foe, still, later) = (Mine(game), Foe(game), Foe(game, name: "Still"), Foe(game, name: "Later"));
        Tire(game, mine, foe);
        Play(game, "Don't Move", "{3}{W}{W}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, mine, foe, still, later));
        var ghoul = Enter(game, "Diregraf Ghoul", P1);
        Turn(game, P1);
        Declare(game, still);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, still), In(game, ghoul), Tapped(game, ghoul)));
        Turn(game, P0);
        Tire(game, later);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, later));
    }

    [Theory]
    [InlineData(3, "{4}{G}{G}", "12/5")]
    [InlineData(-2, "{2}{G}{G}", "-4/5")]
    [InlineData(3, "{G}{G}", "3/5")]
    public void Exponential_Growth_doubles_power_x_times(int power, string mana, string size)
    {
        var game = Start();
        var mine = Mine(game, power, 5);
        As(game, "Exponential Growth", mana);
        Assert.Equal(size, PT(game, mine));
        Turn(game, P1);
        Assert.Equal($"{power}/5", PT(game, mine));
    }

    [Fact]
    public void Pale_Moon_makes_nonbasic_lands_produce_colorless()
    {
        var game = Start(new Do("Wastes"));
        var (chamber, forest, tundra, wastes) = (Put(game, "Simic Growth Chamber"), Put(game, "Forest"), Put(game, "Tundra", P1), Put(game, "Wastes"));
        Settle(game);
        Tire(game, chamber, forest, tundra);
        Play(game, "Pale Moon", "{1}{U}");
        Assert.Equal(("C", "G"), (TapsFor(game, tundra), TapsFor(game, forest)));
        Assert.Equal((Zone.Hand, true), (In(game, wastes), Tapped(game, chamber)));
        game.Emit(new Untapped(chamber));
        Assert.Equal("CC", Makes(game, chamber));
        Turn(game, P1);
        Assert.Equal("UW", TapsFor(game, tundra));
    }

    [Fact]
    public void Hallowed_Moonlight_exiles_creatures_that_enter_uncast()
    {
        var game = Start();
        var dead = Grave(game, Bear);
        Play(game, "Hallowed Moonlight", "{1}{W}");
        Assert.Equal(1, Hand(game));
        As(game, "Zombify", "{3}{B}");
        As(game, "Raise the Alarm", "{1}{W}");
        var cast = As(game, Creature("Cast"), "{1}{G}");
        Assert.Equal((Zone.Exile, Zone.Battlefield, 0), (In(game, dead), In(game, cast), Tokens(game).Count));
        Turn(game, P1);
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Sigil_Blessing_helps_the_target_most_and_your_others_a_little()
    {
        var game = Start(new Do("Mine"));
        var ids = new[] { Mine(game), Mine(game, name: "Second"), Mine(game, name: "Third"), Foe(game) };
        Play(game, "Sigil Blessing", "{G}{W}");
        Assert.Equal(("Mine,Second,Third", "5/5 3/3 3/3 2/2"), (Offer(game), string.Join(" ", ids.Select(x => PT(game, x)))));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, ids[0]));
    }

    [Fact]
    public void Muscle_Burst_counts_its_namesakes_in_all_graveyards()
    {
        var game = Start();
        Grave(game, "Muscle Burst"); Grave(game, "Muscle Burst", P1); Grave(game, "Giant Growth");
        var mine = Mine(game);
        Play(game, "Muscle Burst", "{1}{G}");
        Assert.Equal("7/7", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Colossal Dreadmaw", "{4}{G}{G}", 6, Zone.Graveyard)]
    [InlineData("Carnage Tyrant", "{4}{G}{G}", 6, Zone.Battlefield)]
    [InlineData("Blaze", "{3}{R}", 4, Zone.Graveyard)]
    public void Mystic_Genesis_counters_and_makes_an_Ooze_of_that_mana_value(string spell, string mana, int size, Zone zone)
    {
        var game = Start(new Do(spell));
        Turn(game, P1);
        var cast = As(game, spell, mana, by: P1, settle: false);
        As(game, "Mystic Genesis", "{2}{G}{U}{U}");
        Assert.Equal(($"{size}/{size} Green Creature Ooze", zone), (Made(game), In(game, cast)));
    }

    [Fact]
    public void Festive_Funeral_shrinks_by_your_graveyard()
    {
        var game = Start();
        Grave(game, Bear); Grave(game, "Plains"); Grave(game, Trick()); Grave(game, Bear, P1);
        var foe = Foe(game, 5, 5);
        Play(game, "Festive Funeral", "{4}{B}");
        Grave(game, Bear);
        Assert.Equal("2/2", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(false, "3/2 3/2 2/2")]
    [InlineData(true, "2/2 2/2 2/2")]
    public void Pack_Attack_counts_the_players_attacked(bool walker, string sizes)
    {
        var game = Start();
        var ids = new[] { Mine(game), Mine(game), Mine(game) };
        var at = TargetRef.Of(Walker(game, owner: P1));
        if (!walker) at = TargetRef.Of(P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [ids[0], ids[1]], new[] { ids[0], ids[1] }.ToImmutableDictionary(x => x, _ => at)));
        Play(game, "Pack Attack", "{2}{R}");
        Assert.Equal((sizes, 1), (string.Join(" ", ids.Select(x => PT(game, x))), Hand(game)));
    }

    [Fact]
    public void Final_Punishment_repeats_the_damage_of_this_turn()
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game);
        Hit(game, mine, P1, 4);
        Turn(game, P0);
        Fight(game, [mine]);
        Hit(game, mine, P1, 1); Hit(game, mine, P0, 5); Gain(game, -3, P1);
        game.Emit(new StepBegan(Step.Main2, P0));
        Play(game, "Final Punishment", "{3}{B}{B}");
        Assert.Equal("15:7", Lives(game));
    }

    [Theory]
    [InlineData("Bear", "Junk", "20:16")]
    [InlineData("Junk", "Bear", "16:20")]
    [InlineData("", "", "16:16")]
    public void Strongarm_Tactics_punishes_who_discards_no_creature_card(string mine, string theirs, string lives)
    {
        var game = Start();
        foreach (var (card, who) in new[] { (mine, P0), (theirs, P1) })
            if (card != "") Held(game, card == "Bear" ? Bear : Trick(), who);
        Play(game, "Strongarm Tactics", "{1}{B}");
        Assert.Equal((0, 0, lives), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Fact]
    public void Debt_to_the_Deathless_drains_twice_x()
    {
        var game = Start();
        As(game, "Debt to the Deathless", "{3}{W}{W}{B}{B}");
        Assert.Equal("26:14", Lives(game));
    }

    [Fact]
    public void Wish_plays_one_card_from_outside_the_game_this_turn()
    {
        var game = Start(new Do("P1"));
        var (bolt, land) = (Outside(game, "Lightning Bolt"), Outside(game, "Forest"));
        Assert.False(Playable(game, bolt, "{R}"));
        Play(game, "Wish", "{2}{R}");
        Assert.Equal((false, true, true), (Playable(game, bolt), Playable(game, bolt, "{R}"), Playable(game, land)));
        As(game, bolt, "{R}");
        Assert.Equal(("20:17", false), (Lives(game), Playable(game, land)));
    }

    [Fact]
    public void Wish_is_over_with_the_turn()
    {
        var game = Start();
        var land = Outside(game, "Forest");
        Play(game, "Wish", "{2}{R}");
        Turn(game, P1); Turn(game, P0);
        Assert.False(Playable(game, land));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Bioshift_moves_counters_between_creatures_of_one_controller(int number)
    {
        var game = Start(new Do("From|To", number: number));
        var (from, to) = (Foe(game, name: "From"), Foe(game, name: "To")); Mine(game);
        Count(game, from, "+1/+1", 3); Count(game, from, "flying", 1);
        As(game, "Bioshift", "{G}");
        Assert.Equal(["From,To", "To"], Offers(game));
        Assert.Equal(($"{3 - number},{number}", 0), (Counted(game, "+1/+1", from, to), Counters(game, to, "flying")));
    }

    [Theory]
    [InlineData(true, "Ox", "Plains")]
    [InlineData(false, "Ox", "")]
    public void Show_and_Tell_lets_each_player_put_a_permanent_in(bool yes, string mine, string theirs)
    {
        var game = Start(new Do("Ox"), new Do("Plains", yes: yes, few: true));
        Held(game, Creature("Ox")); Held(game, Thing("Walker", "{3}", "Planeswalker")); Junk(game); Held(game, Thing("Stone", "{1}", "Artifact")); Held(game, Thing("Charm", "{1}", "Enchantment"));
        Held(game, "Plains", P1); Junk(game, P1); Held(game, Bear, P1);
        Play(game, "Show and Tell", "{2}{U}");
        Assert.Equal((mine, theirs, "Charm,Ox,Stone"), (Board(game), Board(game, P1), Offer(game)));
    }

    [Theory]
    [InlineData(true, "20:18")]
    [InlineData(false, "18:20")]
    public void Sideswipe_may_change_the_target_of_an_Arcane_spell(bool yes, string lives)
    {
        var game = Start(new Do("Glacial Ray|P1", yes: yes), new Do("P0"));
        var it = Held(game, "Sideswipe");
        As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        Assert.False(For(game, it, "{1}{R}"));
        game.Emit(new Countered(game.State.Stack[^1].Id));
        As(game, "Glacial Ray", "{1}{R}", by: P1, settle: false);
        As(game, it, "{1}{R}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Time_and_Tide_phases_all_in_and_those_with_phasing_out_at_once()
    {
        var game = Start();
        var (mine, stone, keeper, gone) = (Mine(game), Stone(game), Put(game, "Breezekeeper"), Put(game, "Breezekeeper", P1));
        game.PhaseOut(mine); game.PhaseOut(stone); game.PhaseOut(gone);
        Play(game, "Time and Tide", "{U}{U}");
        Assert.Equal("False,True,True,False", string.Join(",", new[] { mine, stone, keeper, gone }.Select(x => game.State.Object(x).PhasedOut)));
    }

    [Theory]
    [InlineData(true, 20, 0)]
    [InlineData(false, 16, 1)]
    public void Illusion_of_Choice_votes_for_everyone(bool cast, int life, int left)
    {
        var game = Start(new Do(says: "death"), new Do(says: "torture"));
        Foe(game);
        if (cast)
        {
            Play(game, "Illusion of Choice", "{U}");
            Assert.Equal(1, Hand(game));
        }
        As(game, "Tyrant's Choice", "{1}{B}");
        Assert.Equal((life, left), (Life(game, P1), On(game, "Foe", P1)));
    }

    [Fact]
    public void Illusion_of_Choice_lasts_this_turn()
    {
        var game = Start(new Do(says: "death"), new Do(says: "torture"));
        Foe(game);
        Play(game, "Illusion of Choice", "{U}");
        Turn(game, P1); Turn(game, P0);
        As(game, "Tyrant's Choice", "{1}{B}");
        Assert.Equal((16, 1), (Life(game, P1), On(game, "Foe", P1)));
    }

    [Fact]
    public void Curfew_has_each_player_return_a_creature_of_theirs()
    {
        var game = Start(new Do("Second"), new Do("Other"));
        Mine(game); Foe(game);
        var (second, other) = (Mine(game, name: "Second"), Foe(game, name: "Other")); Stone(game, P1);
        Play(game, "Curfew", "{U}");
        Assert.Equal(("Hand,Hand", "Mine", "Foe,Stone"), (Zones(game, second, other), Board(game), Board(game, P1)));
        Assert.Equal("Foe,Other", Offer(game, who: P1));
    }

    [Fact]
    public void Curfew_returns_a_borrowed_creature_to_its_owner()
    {
        var game = Start();
        var lent = Foe(game);
        game.Emit(new ControlChanged(lent, P0));
        Play(game, "Curfew", "{U}");
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Empty_the_Catacombs_returns_all_creature_cards()
    {
        var game = Start();
        Grave(game, Creature("A")); Grave(game, Creature("B")); Grave(game, Trick()); Grave(game, Creature("C"), P1); Grave(game, "Plains", P1);
        Play(game, "Empty the Catacombs", "{3}{B}");
        Assert.Equal(("A,B", "C", "Empty the Catacombs,Trick", "Plains"), (HandOf(game), HandOf(game, P1), GraveOf(game), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Exhume_has_each_player_put_back_a_creature_card_of_theirs(bool theirs)
    {
        var game = Start(new Do("B"), new Do("D"));
        Grave(game, Creature("A")); Grave(game, Creature("B")); Grave(game, Trick());
        if (theirs) Grave(game, Creature("C"), P1);
        if (theirs) Grave(game, Creature("D"), P1);
        Play(game, "Exhume", "{1}{B}");
        Assert.Equal(("B", theirs ? "D" : "", "A,B"), (Board(game), Board(game, P1), Offer(game)));
    }

    [Fact]
    public void Awaken_the_Erstwhile_turns_each_hand_into_Zombies()
    {
        var game = Start();
        Junk(game); Junk(game, P1); Junk(game, P1);
        Play(game, "Awaken the Erstwhile", "{3}{B}{B}");
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Assert.Equal(("2/2 Black Creature Zombie", "2/2 Black Creature Zombie, 2/2 Black Creature Zombie"), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Flux_lets_each_player_change_any_number_of_cards()
    {
        var game = Start(new Do("Junk"));
        Say(game, "discard", "", P1);
        Junk(game); Junk(game); Held(game, Bear); Junk(game, P1);
        Play(game, "Flux", "{2}{U}");
        Assert.Equal(("3-2", "0-0", "Junk"), (Flow(game), Flow(game, P1), HandOf(game, P1)));
    }

    [Fact]
    public void Early_Harvest_untaps_the_targets_basic_lands()
    {
        var game = Start(new Do("P1"));
        var ids = new[] { Put(game, "Plains", P1), Put(game, "Swamp", P1), Put(game, "Tundra", P1), Foe(game), Put(game, "Forest") };
        Tire(game, ids);
        Play(game, "Early Harvest", "{1}{G}{G}");
        Assert.Equal("UUTTT", Turned(game, ids));
    }

    [Fact]
    public void Terrifying_Presence_stops_the_combat_damage_of_all_but_the_target()
    {
        var game = Start(new Do("Ogre"));
        var (ogre, bear, blocker) = (Mine(game, 3, 9, "Ogre"), Mine(game), Foe(game, 5, 5));
        Declare(game, ogre, bear);
        Blocks(game, (blocker, ogre));
        Play(game, "Terrifying Presence", "{1}{G}");
        Strike(game);
        Assert.Equal(("20:20", 0, 3), (Lives(game), Damage(game, ogre), Damage(game, blocker)));
        Hit(game, bear, P1, 2, combat: false);
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData("{B}", 0)]
    [InlineData("{R}", 0)]
    [InlineData("{R}{G}", 0)]
    [InlineData("{G}", 2)]
    public void Luminesce_prevents_what_black_and_red_sources_deal(string cost, int dealt)
    {
        var game = Start();
        var (foe, mine) = (Foe(game, cost: cost), Mine(game, 1, 9));
        Play(game, "Luminesce", "{W}");
        Hit(game, foe, P0, 2); Hit(game, foe, mine, 2); Hit(game, foe, P0, 2);
        Assert.Equal((20 - 2 * dealt, dealt), (Life(game), Damage(game, mine)));
        Turn(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal(18 - 2 * dealt, Life(game));
    }

    [Theory]
    [InlineData("", Zone.Graveyard)]
    [InlineData("Indestructible", Zone.Battlefield)]
    public void Public_Execution_cows_the_others_of_that_player(string keyword, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game, 4, 4, keywords: keyword), Foe(game, name: "Other"), Mine(game));
        Play(game, "Public Execution", "{5}{B}");
        Assert.Equal(("Foe,Other", zone, "0/2", "2/2"), (Offer(game), In(game, foe), PT(game, other), PT(game, mine)));
        if (zone == Zone.Battlefield) Assert.Equal("4/4", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, other));
    }

    [Theory]
    [InlineData("{W}{U}{G}", "8/8")]
    [InlineData("{4}", "2/2")]
    public void Might_of_the_Nephilim_counts_the_targets_colors(string cost, string size)
    {
        var game = Start();
        var mine = Mine(game, cost: cost);
        Play(game, "Might of the Nephilim", "{1}{G}");
        Assert.Equal(size, PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Flying", Zone.Graveyard)]
    [InlineData("Flying Indestructible", Zone.Battlefield)]
    public void Pistus_Strike_poisons_the_fliers_controller(string keywords, Zone zone)
    {
        var game = Start();
        var foe = Foe(game, keywords: keywords); Foe(game, name: "Walker");
        Play(game, "Pistus Strike", "{2}{G}");
        Assert.Equal(("Foe", zone, 1, 0), (Offer(game), In(game, foe), game.P1().Poison, game.P0().Poison));
    }

    [Theory]
    [InlineData("P1", 0, 3, "20:16")]
    [InlineData("P0", 4, 0, "17:20")]
    public void Leeches_take_the_poison_and_deal_as_much(string at, int theirs, int mine, string lives)
    {
        var game = Start(new Do(at));
        game.Emit(new PoisonChanged(P0, 3)); game.Emit(new PoisonChanged(P1, 4));
        Play(game, "Leeches", "{1}{W}{W}");
        Assert.Equal((theirs, mine, lives), (game.P1().Poison, game.P0().Poison, Lives(game)));
    }

    [Theory]
    [InlineData(true, 17, 0)]
    [InlineData(false, 20, 3)]
    public void Blood_of_the_Martyr_may_take_any_creatures_damage(bool yes, int life, int damage)
    {
        var game = Start(new Do(yes: yes));
        var foe = Foe(game, 1, 9);
        Play(game, "Blood of the Martyr", "{W}{W}{W}");
        Hit(game, foe, foe, 3);
        Assert.Equal((life, damage), (Life(game), Damage(game, foe)));
        Turn(game, P1);
        Hit(game, foe, foe, 2);
        Assert.Equal((life, 2), (Life(game), Damage(game, foe)));
    }

    [Fact]
    public void Incriminate_lets_the_controller_choose_between_two()
    {
        var game = Start(new Do("Foe|Other"), new Do("Mine|Other"));
        Mine(game);
        var it = Held(game, "Incriminate");
        Foe(game);
        Assert.False(For(game, it, "{1}{B}"));
        Foe(game, name: "Other"); Foe(game, name: "Third");
        As(game, it, "{1}{B}");
        Assert.Equal(("Foe,Third", "Mine", "Foe,Other"), (Board(game, P1), Board(game), Offer(game, who: P1)));
    }

    [Fact]
    public void All_Is_Dust_takes_every_colored_permanent()
    {
        var game = Start();
        Mine(game); Stone(game); Tire(game, Put(game, "Forest")); Charm(game, P1); Foe(game, name: "Lasting", keywords: "Indestructible"); Put(game, Golem(), P1); Put(game, "Dryad Arbor", P1);
        Play(game, "All Is Dust", "{7}");
        Assert.Equal(("Forest,Stone", "Golem"), (Board(game), Board(game, P1)));
        Assert.Equal(4, game.Log.OfType<Sacrificed>().Count());
    }

    [Theory]
    [InlineData(1, "Mine", "Foe,Third")]
    [InlineData(2, "", "Foe")]
    [InlineData(0, "Mine,Second", "Foe,Other,Third")]
    public void By_Invitation_Only_takes_that_many_from_each(int number, string mine, string theirs)
    {
        var game = Start(new Do("Second", number: number), new Do("Other|Third"));
        Mine(game); Mine(game, name: "Second"); Foe(game); Foe(game, name: "Other"); Foe(game, name: "Third");
        Play(game, "By Invitation Only", "{3}{W}{W}");
        Assert.Equal((mine, theirs), (Board(game), Board(game, P1)));
        var asked = Of(game).Asked.OfType<ChooseNumber>().First();
        Assert.Equal((0, 13), (asked.Min, asked.Max));
    }

    [Theory]
    [InlineData(true, "Foe,Golem,Stone")]
    [InlineData(false, "Golem,Stone")]
    public void Perilous_Predicament_takes_an_artifact_creature_and_another(bool both, string left)
    {
        var game = Start(second: new Do("Other|Second"));
        Put(game, Golem(), P1); Put(game, Golem("Second"), P1); Stone(game, P1); Mine(game);
        if (both) { Foe(game); Foe(game, name: "Other"); }
        Play(game, "Perilous Predicament", "{4}{B}");
        Assert.Equal((left, "Mine"), (Board(game, P1), Board(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Gamble_finds_any_card_and_discards_by_lot(int held)
    {
        var game = Start(new Do("Ox"));
        for (var i = 0; i < held; i++) Junk(game);
        var ox = Deck(game, "Forest Ox:3")[1];
        Play(game, "Gamble", "{R}");
        Assert.Contains(In(game, ox), held == 0 ? [Zone.Graveyard] : new[] { Zone.Hand, Zone.Graveyard });
        Assert.Equal((held, 1, true), (Hand(game), game.Log.OfType<Discarded>().Count(), Shuffled(game)));
        Assert.DoesNotContain(Of(game).Asked, x => x.Prompt.Contains("discard", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Azorius Guildgate")]
    [InlineData("Island")]
    public void Open_the_Gates_finds_a_basic_land_or_a_Gate(string wanted)
    {
        var game = Start(new Do(wanted));
        Top(game, "Azorius Guildgate"); Top(game, "Island"); Top(game, "Tundra"); Top(game, Bear);
        Play(game, "Open the Gates", "{G}");
        Assert.Equal((wanted, true), (HandOf(game), Shuffled(game)));
        Assert.Equal("Azorius Guildgate,Forest,Island", string.Join(",", Offer(game).Split(',').Distinct()));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(game.P0().Hand[0]));
    }

    [Theory]
    [InlineData(40, 2)]
    [InlineData(1, 1)]
    public void Long_Term_Plans_puts_the_card_third_from_the_top(int others, int place)
    {
        var game = Start(new Do("Ox"));
        foreach (var id in game.P0().Library.Skip(others).ToList()) game.MoveToZone(id, Zone.Exile);
        var ox = Top(game, Creature("Ox"));
        Play(game, "Long-Term Plans", "{2}{U}");
        Assert.Equal((place, true, 0), (game.P0().Library.IndexOf(ox), Shuffled(game), Hand(game)));
    }

    [Theory]
    [InlineData("Swamp|Forest", 2, "CC")]
    [InlineData("", 0, "")]
    public void Mana_Seism_turns_lands_into_colorless_mana(string wants, int gone, string made)
    {
        var game = Start();
        Say(game, "sacrifice", wants);
        foreach (var name in new[] { "Swamp", "Forest", "Island" }) Tire(game, Put(game, name));
        Play(game, "Mana Seism", "{1}{R}");
        Assert.Equal((3 - gone, made), (Board(game).Split(',').Length, Pooled(game)));
    }

    [Fact]
    public void Fulgent_Distraction_taps_two_creatures_and_takes_their_equipment_off()
    {
        var game = Start(new Do("Foe|Other"));
        var it = Held(game, "Fulgent Distraction");
        var foe = Foe(game);
        Assert.False(For(game, it, "{2}{W}"));
        var (other, third) = (Foe(game, name: "Other"), Foe(game, name: "Third"));
        var worn = new[] { Wear(game, "Bonesplitter", foe, P1), Wear(game, "Vulshok Morningstar", foe, P1), Wear(game, "Bonesplitter", other, P1), Wear(game, "Bonesplitter", third, P1), Wear(game, "Holy Strength", foe, P1) };
        As(game, it, "{2}{W}");
        Assert.Equal(("TTU", "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield"), (Turned(game, foe, other, third), Zones(game, worn)));
        Assert.Equal("False,False,False,True,True", string.Join(",", worn.Select(x => game.State.Object(x).AttachedTo is not null)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aura_Graft_takes_an_Aura_and_moves_it_where_it_can_go(bool other)
    {
        var game = Start(new Do("Pacifism|Foe"));
        var mine = Mine(game); Tire(game, Put(game, "Forest"));
        var foe = other ? Foe(game) : mine;
        var it = Wear(game, "Pacifism", mine, P1);
        Play(game, "Aura Graft", "{1}{U}");
        Assert.Equal((P0, foe), (Whose(game, it), game.State.Object(it).AttachedTo.Value));
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, it));
    }

    [Fact]
    public void Planar_Overlay_returns_a_land_of_each_basic_type_each_player_chose()
    {
        var game = Start(second: new Do("Tundra"));
        foreach (var name in new[] { "Forest", "Forest", "Swamp", "Wastes" }) Tire(game, Put(game, name));
        foreach (var name in new[] { "Plains", "Island", "Tundra", "Mountain" }) Put(game, name, P1);
        Play(game, "Planar Overlay", "{2}{U}");
        Assert.Equal(("Forest,Wastes", "Forest,Swamp", "Island,Plains", "Mountain,Tundra"), (Board(game), HandOf(game), Board(game, P1), HandOf(game, P1)));
    }

    [Fact]
    public void Cloudshift_returns_it_new_and_under_your_control()
    {
        var game = Start(new Do("Elvish Visionary"));
        var it = Put(game, "Elvish Visionary", P1);
        game.Emit(new ControlChanged(it, P0)); game.Emit(new Tapped(it));
        Settle(game);
        Count(game, it, "+1/+1", 1);
        var (mine, theirs) = (Hand(game), Hand(game, P1));
        Foe(game);
        Play(game, "Cloudshift", "{W}");
        Assert.Equal(("Elvish Visionary", "Elvish Visionary", "1/1", "U", 1), (Offer(game), Board(game), PT(game, it), Turned(game, it), Hand(game) - mine + Hand(game, P1) - theirs));
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, it));
    }

    [Fact]
    public void Cloudshift_loses_a_token()
    {
        var game = Start();
        Token(game);
        Play(game, "Cloudshift", "{W}");
        Assert.Equal("", Board(game));
    }

    [Theory]
    [InlineData(true, "20:17")]
    [InlineData(false, "17:20")]
    public void Narsets_Reversal_copies_a_spell_and_sends_it_home(bool yes, string lives)
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: yes), new Do("P0"));
        var bolt = As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        As(game, "Narset's Reversal", "{U}{U}");
        Assert.Equal((lives, Zone.Hand, 1), (Lives(game), In(game, bolt), Hand(game, P1)));
    }

    [Theory]
    [InlineData("top", 0)]
    [InlineData("bottom", 41)]
    public void Dream_Cache_puts_two_back_together(string where, int from)
    {
        var game = Start(new Do("A|Junk", says: where));
        Deck(game, "A:1 B:1 C:1"); Junk(game);
        Play(game, "Dream Cache", "{2}{U}");
        Assert.Equal(("B,C", "A,Junk"), (HandOf(game), string.Join(",", game.P0().Library.Skip(from == 0 ? 0 : Library(game) - 2).Take(2).Select(x => game.State.Object(x).Card.Name).Order())));
    }

    [Theory]
    [InlineData(4, "C,A,B", "D")]
    [InlineData(2, "A,B", "")]
    public void Stunted_Growth_sends_three_cards_of_their_choice_to_the_top(int held, string top, string left)
    {
        var game = Start(new Do("P1"), new Do(held == 2 ? "A|B" : "C|A|B"));
        foreach (var name in new[] { "A", "B", "C", "D" }.Take(held)) Held(game, Creature(name), P1);
        Play(game, "Stunted Growth", "{3}{G}{G}");
        Assert.Equal((top, left), (string.Join(",", game.P1().Library.Take(Math.Min(held, 3)).Select(x => game.State.Object(x).Card.Name)), HandOf(game, P1)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Monomania_leaves_one_card_of_their_choice(int others)
    {
        var game = Start(new Do("P1"), new Do("Keep"));
        for (var i = 0; i < others; i++) Junk(game, P1);
        Held(game, Creature("Keep"), P1);
        Play(game, "Monomania", "{3}{B}{B}");
        Assert.Equal(("Keep", others), (HandOf(game, P1), game.Log.OfType<Discarded>().Count(x => x.Player == P1)));
    }

    [Theory]
    [InlineData("{1}{U}", "A", "4-4")]
    [InlineData("{U}", "", "4-5")]
    [InlineData("{7}{U}", "A,B,C,D,Junk", "4-0")]
    public void Breakthrough_keeps_x_cards(string mana, string left, string flow)
    {
        var game = Start(new Do("A"));
        Deck(game, "A:1 B:1 C:1 D:1"); Junk(game);
        As(game, "Breakthrough", mana);
        Assert.Equal((left, flow), (HandOf(game), Flow(game)));
    }

    [Fact]
    public void Global_Ruin_keeps_a_land_of_each_basic_type()
    {
        var game = Start(second: new Do("Tundra"));
        foreach (var name in new[] { "Forest", "Forest", "Swamp", "Wastes" }) Tire(game, Put(game, name));
        foreach (var name in new[] { "Plains", "Tundra", "Mountain", "Mountain" }) Put(game, name, P1);
        Stone(game, P1);
        Play(game, "Global Ruin", "{4}{W}");
        Assert.Equal(("Forest,Swamp", "Mountain,Stone,Tundra", 4), (Board(game), Board(game, P1), game.Log.OfType<Sacrificed>().Count()));
    }

    [Fact]
    public void Last_One_Standing_spares_one_creature_by_lot()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) { Mine(game); Foe(game, keywords: i == 0 ? "Hexproof" : ""); }
        Stone(game);
        Play(game, "Last One Standing", "{1}{B}{R}");
        Assert.Equal((1, 1), (On(game, "Mine") + On(game, "Foe", P1), On(game, "Stone")));
        Assert.Equal(5, game.Log.OfType<Destroyed>().Count());
        Assert.Empty(Of(game).Asked);
    }

    [Theory]
    [InlineData("Mine", "Graveyard", "20:20")]
    [InlineData("P0", "Battlefield", "17:20")]
    public void Meddle_moves_a_spell_from_its_one_creature_to_another(string at, string foe, string lives)
    {
        var game = Start(new Do("Lightning Bolt|Foe"), new Do(at));
        var (mine, other) = (Mine(game), Foe(game));
        As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        As(game, "Meddle", "{1}{U}");
        Assert.Equal(($"Battlefield,{foe}", lives), (Zones(game, mine, other), Lives(game)));
    }

    [Fact]
    public void Blow_Your_House_Down_stops_three_blockers_and_breaks_the_Walls()
    {
        var game = Start(new Do("Foe|Brick|Other"));
        var (foe, wall, other, last) = (Foe(game), Foe(game, 0, 9, "Brick", "Wall"), Foe(game, name: "Other"), Foe(game, 0, 9, "Last", "Wall"));
        var ids = new[] { Mine(game), Mine(game), Mine(game) };
        Play(game, "Blow Your House Down", "{2}{R}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, foe, wall, other, last));
        Declare(game, ids);
        Assert.Equal("Last", Blocks(game, (foe, ids[0]), (other, ids[1]), (last, ids[2])));
    }

    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(true, 0, 1)]
    public void Cut_a_Deal_draws_for_the_opponent_who_drew(bool barred, int mine, int theirs)
    {
        var game = Start();
        if (barred)
        {
            Enter(game, "Narset, Parter of Veils");
            Draws(game, 1, P1);
        }
        Play(game, "Cut a Deal", "{2}{W}");
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Foe", Zone.Battlefield)]
    [InlineData("Other", Zone.Hand)]
    public void Retraced_Image_needs_a_permanent_of_that_name(string name, Zone zone)
    {
        var game = Start(new Do(name));
        Foe(game);
        var it = Held(game, Creature(name));
        Junk(game);
        Play(game, "Retraced Image", "{U}");
        Assert.Equal((zone, P0), (In(game, it), Whose(game, it)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Debt_of_Loyalty_takes_the_creature_as_it_regenerates(bool sameTurn)
    {
        var game = Start();
        var foe = Foe(game);
        Play(game, "Debt of Loyalty", "{1}{W}{W}");
        Assert.Equal(P1, Whose(game, foe));
        if (!sameTurn) Turn(game, P1);
        game.Destroy(foe);
        Settle(game);
        Assert.Equal(sameTurn ? (Zone.Battlefield, P0, true) : (Zone.Graveyard, P1, false), (In(game, foe), Whose(game, foe), Tapped(game, foe)));
        if (!sameTurn) return;
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, foe));
    }

    [Fact]
    public void Summary_Dismissal_exiles_all_other_spells_and_counters_abilities()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Turn(game, P1);
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        var tyrant = As(game, "Carnage Tyrant", "{4}{G}{G}", by: P1, settle: false);
        var bolt = As(game, "Lightning Bolt", "{R}", settle: false);
        game.Take(Abilities(game, pinger, P1).First(), P1);
        Assert.Equal(3, game.State.Stack.Count);
        var it = As(game, "Summary Dismissal", "{2}{U}{U}");
        Assert.Equal(("Exile,Exile,Graveyard", "20:20", true), (Zones(game, tyrant, bolt, it), Lives(game), Tapped(game, pinger)));
    }

    [Fact]
    public void Bestial_Menace_makes_three_beasts()
    {
        var game = Start();
        Play(game, "Bestial Menace", "{3}{G}{G}");
        Assert.Equal("1/1 Green Creature Snake, 2/2 Green Creature Wolf, 3/3 Green Creature Elephant", Made(game));
    }

    [Fact]
    public void Tropical_Storm_adds_one_for_blue()
    {
        var game = Start();
        var ids = new[] { Foe(game, 1, 9, keywords: "Flying"), Mine(game, 1, 9, cost: "{U}", keywords: "Flying"), Foe(game, 1, 9, cost: "{U}{R}"), Foe(game, 1, 9) };
        As(game, "Tropical Storm", "{2}{G}");
        Assert.Equal(("2,3,1,0", "20:20"), (string.Join(",", ids.Select(x => Damage(game, x))), Lives(game)));
    }

    [Fact]
    public void Winter_Blast_taps_x_creatures_and_hurts_the_fliers_among_them()
    {
        var game = Start(new Do("Foe|Flier|Tired"));
        var ids = new[] { Foe(game, 1, 9), Foe(game, 1, 9, "Flier", keywords: "Flying"), Foe(game, 1, 9, "Tired", keywords: "Flying"), Foe(game, 1, 9, "Spared", keywords: "Flying") };
        Tire(game, ids[2]);
        As(game, "Winter Blast", "{3}{G}");
        Assert.Equal(("TTTU", "0,2,2,0"), (Turned(game, ids), string.Join(",", ids.Select(x => Damage(game, x)))));
    }

    [Fact]
    public void Burning_Inquiry_has_each_draw_three_and_lose_three_by_lot()
    {
        var game = Start();
        Junk(game);
        Play(game, "Burning Inquiry", "{R}");
        Assert.Equal(("3-3", "3-3", 1, 0), (Flow(game), Flow(game, P1), Hand(game), Hand(game, P1)));
        Assert.Empty(Of(game).Asked.Concat(Of(game, P1).Asked));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 0)]
    public void Stupor_takes_one_card_by_lot_and_one_by_choice(int held, int left)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Junk(game, P1);
        Junk(game);
        Play(game, "Stupor", "{2}{B}");
        Assert.Equal((left, 1, held == 1 ? 0 : 1), (Hand(game, P1), Hand(game), Of(game, P1).Asked.Count));
    }

    [Theory]
    [InlineData(3, "Keep")]
    [InlineData(0, "")]
    public void Mindculling_draws_two_and_takes_two_of_their_choice(int held, string left)
    {
        var game = Start(second: new Do("A|B"));
        foreach (var name in new[] { "A", "B", "Keep" }.Take(held)) Held(game, Creature(name), P1);
        Play(game, "Mindculling", "{5}{U}");
        Assert.Equal((2, left), (Hand(game), HandOf(game, P1)));
    }

    [Theory]
    [InlineData(3, "2-2")]
    [InlineData(1, "1-1")]
    [InlineData(0, "0-0")]
    public void Forget_replaces_up_to_two_cards(int held, string flow)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < held; i++) Junk(game, P1);
        Junk(game);
        Play(game, "Forget", "{U}{U}");
        Assert.Equal((flow, "0-0", held), (Flow(game, P1), Flow(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("P1", "7-2")]
    [InlineData("", "0-0")]
    public void Wheel_and_Deal_refills_the_opponents_targeted(string at, string theirs)
    {
        var game = Start();
        Say(game, "target", at);
        Junk(game); Junk(game, P1); Junk(game, P1);
        Play(game, "Wheel and Deal", "{3}{U}");
        Assert.Equal((theirs, "1-0", "P1"), (Flow(game, P1), Flow(game), Offer(game)));
    }

    [Theory]
    [InlineData(3, 1, "2-3", "0-1")]
    [InlineData(0, 2, "0-0", "1-2")]
    public void Dark_Deal_gives_back_one_card_less(int mine, int theirs, string flow, string other)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Junk(game);
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        Play(game, "Dark Deal", "{2}{B}");
        Assert.Equal((flow, other), (Flow(game), Flow(game, P1)));
    }

    [Fact]
    public void Change_of_Fortune_counts_every_card_you_discarded_this_turn()
    {
        var game = Start();
        game.Discard(P0, Junk(game));
        Turn(game, P0);
        game.Discard(P0, Junk(game)); game.Discard(P1, Junk(game, P1));
        Settle(game);
        Junk(game); Junk(game);
        Play(game, "Change of Fortune", "{3}{R}");
        Assert.Equal(("3-4", 3), (Flow(game), Hand(game)));
    }

    [Fact]
    public void Oblation_shuffles_it_away_and_its_owner_draws_two()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game); Mine(game); Put(game, "Plains", P1);
        game.Emit(new ControlChanged(foe, P0));
        Play(game, "Oblation", "{2}{W}");
        Assert.Equal(("Foe,Mine", true, 2, 0), (Offer(game), Shuffled(game, P1), Hand(game, P1), Hand(game)));
        Assert.Contains(In(game, foe), new[] { Zone.Library, Zone.Hand });
    }

    [Theory]
    [InlineData("P1", 0, 3, "20:17")]
    [InlineData("P0", 3, 0, "17:20")]
    public void Caress_of_Phyrexia_gives_cards_loss_and_poison(string at, int mine, int theirs, string lives)
    {
        var game = Start(new Do(at));
        Play(game, "Caress of Phyrexia", "{3}{B}{B}");
        Assert.Equal((mine, theirs, mine, theirs, lives), (Hand(game), Hand(game, P1), game.P0().Poison, game.P1().Poison, Lives(game)));
    }

    [Theory]
    [InlineData("{3}{U}{B}", 3, 2)]
    [InlineData("{4}{U}{B}", 4, 2)]
    [InlineData("{U}{B}", 0, 0)]
    public void Contaminated_Drink_gives_half_x_rad_counters_rounded_up(string mana, int drawn, int rad)
    {
        var game = Start();
        As(game, "Contaminated Drink", mana);
        Assert.Equal((drawn, rad, 0), (Hand(game), game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
        Deck(game, "Ox:3 Forest");
        Turn(game, P0, Step.Main1);
        Assert.Equal((rad == 0 ? "20:20" : "19:20", Math.Max(0, rad - 1)), (Lives(game), game.P0().CountersOf("rad")));
    }

    [Fact]
    public void Exile_takes_a_nonwhite_attacker_for_its_toughness()
    {
        var game = Start(new Do("Foe"));
        var (foe, white) = (Foe(game, 2, 5), Foe(game, name: "White", cost: "{W}")); Foe(game, name: "Idle");
        Turn(game, P1);
        Declare(game, foe, white);
        As(game, "Exile", "{2}{W}");
        Assert.Equal(("Foe", Zone.Exile, "25:20"), (Offer(game), In(game, foe), Lives(game)));
    }

    [Fact]
    public void Savor_the_Moment_takes_a_turn_without_an_untap_step()
    {
        var game = Start();
        var mine = Stone(game);
        Tire(game, mine);
        Play(game, "Savor the Moment", "{1}{U}{U}");
        Assert.Equal(P0, Assert.Single(game.ExtraTurns));
        game.ExtraTurns.Clear();
        game.PlayTurn(P0, true);
        Assert.Equal((true, 1), (Tapped(game, mine), Hand(game)));
        game.PlayTurn(P1); game.PlayTurn(P0);
        Assert.False(Tapped(game, mine));
    }

    [Fact]
    public void Devour_Flesh_pays_the_player_its_toughness()
    {
        var game = Start(new Do("P1"), new Do("Other"));
        Mine(game); Foe(game); Count(game, Foe(game, 2, 4, "Other"), "+1/+1", 1);
        Play(game, "Devour Flesh", "{1}{B}");
        Assert.Equal(("Mine", "Foe", "20:25"), (Board(game), Board(game, P1), Lives(game)));
    }

    [Fact]
    public void Defiling_Tears_blackens_and_lends_regeneration()
    {
        var game = Start();
        var foe = Foe(game, 2, 3);
        Play(game, "Defiling Tears", "{2}{B}");
        Assert.Equal("3/2 Black Creature Bear", Looks(game, foe));
        Pay(game, foe, "{B}", "regenerate", P1);
        game.Destroy(foe);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, foe), Tapped(game, foe)));
        Turn(game, P1);
        Assert.Equal(("2/3 Green Creature Bear", 0), (Looks(game, foe), Abilities(game, foe, P1).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Visions_shows_five_cards_and_may_shuffle(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var top = Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1", P1);
        Play(game, "Visions", "{W}");
        Assert.Equal(top.Take(5), game.Log.OfType<Revealed>().Single(x => x.To == P0).Objects);
        Assert.Equal((yes, false, 46), (Shuffled(game, P1), Shuffled(game), Library(game, P1)));
        if (!yes) Assert.Equal(top, game.P1().Library.Take(6));
    }

    [Fact]
    public void Mana_Short_taps_the_lands_and_empties_the_pool()
    {
        var game = Start(new Do("P1"));
        var ids = new[] { Put(game, "Plains", P1), Put(game, "Tundra", P1), Stone(game, P1), Foe(game) };
        Pool(game, "{3}{R}", P1);
        Play(game, "Mana Short", "{2}{U}");
        Assert.Equal(("TTUU", 0), (Turned(game, ids), game.P1().Pool.Total));
    }

    [Fact]
    public void Gift_of_the_Viper_adds_three_counters_and_untaps()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Tire(game, mine);
        Play(game, "Gift of the Viper", "{G}");
        Assert.Equal(("3/3 Deathtouch,Reach", "U", "1", "1"), (Is(game, mine), Turned(game, mine), Counted(game, "reach", mine), Counted(game, "deathtouch", mine)));
    }

    [Fact]
    public void Unexpected_Fangs_adds_two_counters_that_stay()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Unexpected Fangs", "{1}{B}");
        Turn(game, P1);
        Assert.Equal(("3/3 Lifelink", "1"), (Is(game, mine), Counted(game, "lifelink", mine)));
    }

    [Theory]
    [InlineData(-13, 0)]
    [InlineData(0, -13)]
    public void Repay_in_Kind_sets_all_to_the_lowest(int mine, int theirs)
    {
        var game = Start();
        Gain(game, mine); Gain(game, theirs, P1);
        Play(game, "Repay in Kind", "{5}{B}{B}");
        Assert.Equal("7:7", Lives(game));
    }

    [Theory]
    [InlineData("A|Own|B|C|D", "D", "Own")]
    [InlineData("Own|A", "A,B,C,D", "")]
    [InlineData("", "A,B,C,D", "Own")]
    public void Serene_Remembrance_shuffles_back_three_cards_of_one_graveyard(string wants, string theirs, string mine)
    {
        var game = Start();
        Say(game, "target", wants);
        Grave(game, Creature("Own")); foreach (var name in new[] { "A", "B", "C", "D" }) Grave(game, Creature(name), P1);
        var it = Play(game, "Serene Remembrance", "{G}");
        Assert.Equal((theirs, mine, Zone.Library, true, wants.StartsWith('A')), (GraveOf(game, P1), GraveOf(game), In(game, it), Shuffled(game), Shuffled(game, P1)));
    }

    [Fact]
    public void Empty_City_Ruse_leaves_their_next_turn_without_combat()
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Empty City Ruse", "{W}");
        Assert.Equal(1, Plays(game, P0, [mine]));
        Assert.Equal(0, Plays(game, P1, [foe]));
        Assert.Equal("20:18", Lives(game));
        Assert.Equal(1, Plays(game, P1, [foe]));
        Assert.Equal("18:18", Lives(game));
    }

    [Theory]
    [InlineData(40)]
    [InlineData(5)]
    public void Invincible_Hymn_makes_your_life_your_librarys_size(int cards)
    {
        var game = Start();
        foreach (var id in game.P0().Library.Skip(cards).ToList()) game.MoveToZone(id, Zone.Exile);
        Play(game, "Invincible Hymn", "{6}{W}{W}");
        Draws(game, 1);
        Assert.Equal($"{cards}:20", Lives(game));
    }

    [Fact]
    public void Piracy_pays_for_spells_with_their_lands()
    {
        var game = Start(new Do("P1"));
        var (first, second, dragon) = (Put(game, "Mountain", P1), Put(game, "Mountain", P1), Put(game, "Shivan Dragon"));
        var bolt = Held(game, "Lightning Bolt");
        Assert.False(Playable(game, bolt));
        Play(game, "Piracy", "{U}{U}");
        Assert.Equal((true, false), (Playable(game, bolt), Offered(game, dragon)));
        As(game, bolt, "");
        Assert.Equal(("20:17", 1), (Lives(game), new[] { first, second }.Count(x => Tapped(game, x))));
        Turn(game, P1); Turn(game, P0);
        Assert.False(Playable(game, Held(game, "Lightning Bolt")));
    }

    [Fact]
    public void Cyber_Conversion_makes_a_face_down_Cyberman()
    {
        var game = Start(new Do("Exalted Angel"));
        var angel = Put(game, "Exalted Angel");
        Play(game, "Cyber Conversion", "{U}{U}");
        Assert.Equal(("2/2 Colorless Artifact Creature Cyberman", "2/2", true), (Looks(game, angel), Is(game, angel), game.State.Object(angel).FaceDown));
        game.Take(Turning(game, angel, "{2}{W}{W}"), P0);
        Settle(game);
        Assert.Equal(("4/5 White Creature Angel", "4/5 Flying"), (Looks(game, angel), Is(game, angel).Replace(",Lifelink", "")));
    }

    [Fact]
    public void Cyber_Conversion_cant_turn_a_double_faced_permanent()
    {
        var game = Start();
        var delver = Put(game, "Delver of Secrets // Insectile Aberration", P1);
        Play(game, "Cyber Conversion", "{U}{U}");
        Assert.Equal(("1/1 Blue Creature Human Wizard", false), (Looks(game, delver), game.State.Object(delver).FaceDown));
    }

    [Fact]
    public void Backslide_turns_a_creature_with_morph_face_down()
    {
        var game = Start();
        var angel = Put(game, "Exalted Angel", P1); Foe(game);
        Play(game, "Backslide", "{1}{U}");
        Assert.Equal(("Exalted Angel", "2/2 Colorless Creature", "2/2"), (Offer(game), Looks(game, angel), Is(game, angel)));
    }

    [Fact]
    public void Backslide_cycles()
    {
        var game = Start();
        var it = Held(game, "Backslide");
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("{1}", "20:17")]
    [InlineData("{2}", "17:20")]
    public void Divert_changes_the_target_unless_two_is_paid(string mana, string lives)
    {
        var game = Start(new Do("Lightning Bolt|P1"), new Do("P0"));
        As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        Pool(game, mana, P1);
        As(game, "Divert", "{U}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Divert_needs_a_spell_with_a_single_target()
    {
        var game = Start(new Do(), new Do("P0|Mine"));
        Mine(game);
        var it = Held(game, "Divert");
        Turn(game, P1);
        As(game, "Arc Trail", "{1}{R}", by: P1, settle: false);
        Assert.False(For(game, it, "{U}"));
    }

    [Theory]
    [InlineData("P1", 2, 0, 1)]
    [InlineData("P1", 1, 1, 3)]
    [InlineData("P0", 2, 0, 1)]
    public void Soul_Strings_returns_two_unless_any_player_pays_x(string who, int mana, int left, int held)
    {
        var game = Start(new Do("A|B", yes: who == "P0"), new Do());
        foreach (var name in new[] { "A", "B", "C" }) Grave(game, Creature(name));
        Junk(game);
        var it = Held(game, "Soul Strings");
        Assert.True(For(game, it, "{2}{B}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Pool(game, $"{{{mana}}}", who == "P0" ? P0 : P1);
        Settle(game);
        Assert.Equal((left, held), (game.State.Player(who == "P0" ? P0 : P1).Pool.Total, Hand(game)));
    }

    [Theory]
    [InlineData(0, "20:20")]
    [InlineData(4, "19:20")]
    [InlineData(8, "16:20")]
    public void Whirlwind_Denial_asks_four_for_each_spell_and_ability(int mana, string lives)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        game.Take(Abilities(game, pinger, P1).First(), P1);
        if (mana == 4) Say(game, "", "yes", P1);
        Pool(game, mana == 0 ? "" : $"{{{mana}}}", P1);
        As(game, "Whirlwind Denial", "{2}{U}", settle: false);
        ResolveTop(game);
        Assert.Equal((mana / 4, 0), (game.State.Stack.Count, game.P1().Pool.Total));
        Settle(game);
        if (mana != 4) Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(1, "20:20")]
    [InlineData(2, "17:20")]
    public void Oppressive_Will_asks_one_for_each_card_in_your_hand(int mana, string lives)
    {
        var game = Start(new Do("Lightning Bolt"), new Do("P0"));
        As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        Junk(game); Junk(game); Junk(game, P1);
        Pool(game, $"{{{mana}}}", P1);
        As(game, "Oppressive Will", "{2}{U}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(true, 0, "20:15")]
    [InlineData(false, 3, "20:20")]
    public void Blazing_Salvo_burns_the_creature_or_its_controller(bool takes, int damage, string lives)
    {
        var game = Start(second: new Do(yes: takes));
        var foe = Foe(game, 1, 9);
        Play(game, "Blazing Salvo", "{R}");
        Assert.Equal((damage, lives), (Damage(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("{1}", 2)]
    public void Flay_takes_a_second_card_unless_one_is_paid(string mana, int left)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < 3; i++) Junk(game, P1);
        Pool(game, mana, P1);
        Play(game, "Flay", "{3}{B}");
        Assert.Equal((left, 0), (Hand(game, P1), game.P1().Pool.Total));
        Assert.Empty(Of(game, P1).Asked.OfType<ChooseTargets>());
    }

    [Theory]
    [InlineData(true, true, "Junk,Junk")]
    [InlineData(true, false, "Junk")]
    [InlineData(false, true, "")]
    public void Wrench_Mind_takes_two_cards_or_an_artifact_card(bool artifact, bool yes, string left)
    {
        var game = Start(new Do("P1"), new Do("Stone", yes: yes));
        Junk(game, P1); Junk(game, P1);
        if (artifact) Held(game, Thing("Stone", "{1}", "Artifact"), P1);
        Play(game, "Wrench Mind", "{B}{B}");
        Assert.Equal(left, HandOf(game, P1));
    }

    [Theory]
    [InlineData("{2}", "25:15")]
    [InlineData("{3}", "20:20")]
    public void Rhystic_Syphon_drains_five_unless_three_is_paid(string mana, string lives)
    {
        var game = Start(new Do("P1"));
        Pool(game, mana, P1);
        Play(game, "Rhystic Syphon", "{3}{B}{B}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Culling_Ritual_asks_for_the_color_of_each_mana()
    {
        var game = Start();
        foreach (var name in new[] { "A", "B", "C" }) Foe(game, name: name);
        var colors = new Queue<string>(["g", "b", "g"]);
        Of(game).Says = (_, asked) => asked is ChooseOne one && colors.TryDequeue(out var color) ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(color, StringComparison.OrdinalIgnoreCase))) : null;
        Play(game, "Culling Ritual", "{2}{B}{G}");
        Assert.Equal("BGG", Pooled(game));
    }

    [Fact]
    public void Gather_Specimens_makes_you_choose_as_it_enters()
    {
        var game = Start(new Do(says: "red"), new Do(says: "green"));
        Turn(game, P1);
        As(game, "Gather Specimens", "{3}{U}{U}{U}");
        var voice = As(game, "Voice of All", "{2}{W}{W}", by: P1);
        Assert.Equal((P0, "ProtectionFromRed"), (Whose(game, voice), game.State.Object(voice).Choices.Values.First() is var chosen ? "ProtectionFrom" + chosen : ""));
    }

    [Theory]
    [InlineData("Show and Tell", "{2}{U}", Zone.Hand)]
    [InlineData("Exhume", "{1}{B}", Zone.Graveyard)]
    public void Show_and_Tell_and_Exhume_put_the_cards_in_at_once(string card, string mana, Zone from)
    {
        var game = Start();
        Put(game, Bear, P0, from); Put(game, "Soul Warden", P1, from);
        Play(game, card, mana);
        Assert.Equal("20:21", Lives(game));
    }

    [Fact]
    public void Clone_Legion_makes_the_tokens_at_once()
    {
        var game = Start(new Do("P1"));
        Foe(game); Put(game, "Soul Warden", P1);
        Play(game, "Clone Legion", "{7}{U}{U}");
        Assert.Equal("21:22", Lives(game));
    }

    [Theory]
    [InlineData("By Invitation Only", "{3}{W}{W}", 3)]
    [InlineData("All Is Dust", "{7}", 3)]
    [InlineData("Killing Wave", "{19}{B}", 3)]
    [InlineData("Fade Away", "{2}{U}", 3)]
    public void All_these_sacrifice_at_once(string card, string mana, int seen)
    {
        var game = Start(new Do("P1", yes: false), new Do(yes: false));
        Put(game, "Blood Artist"); Foe(game); Foe(game);
        As(game, card, mana);
        Assert.Equal($"{20 + seen}:{20 - seen}", Lives(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Debt_of_Loyalty_beside_another_shield_is_its_controllers_choice(bool debt)
    {
        var game = Start(second: new Do(yes: debt));
        var boa = Put(game, "River Boa", P1);
        Use(game, boa, "regenerate", P1);
        Play(game, "Debt of Loyalty", "{1}{W}{W}");
        game.Destroy(boa);
        Settle(game);
        Assert.Equal(debt ? P0 : P1, Whose(game, boa));
        if (debt) return;
        game.Destroy(boa);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, boa), Whose(game, boa)));
    }

    [Fact]
    public void You_Cannot_Pass_finds_who_met_a_legendary_creature_that_has_died_since()
    {
        var game = Start();
        var (king, met) = (Put(game, Legend("King", "{W}", 1, 1), P0), Foe(game, 3, 3, "Met")); Foe(game);
        Fight(game, [king], [(met, king)]);
        Assert.Equal(Zone.Graveyard, In(game, king));
        game.Emit(new StepBegan(Step.Main2, P0));
        Play(game, "You Cannot Pass!", "{W}");
        Assert.Equal(("Met", Zone.Graveyard), (Offer(game), In(game, met)));
    }

    [Theory]
    [InlineData("{U}", true)]
    [InlineData("{G}", false)]
    public void Sea_Troll_may_regenerate_after_a_blue_creature_has_died_in_its_way(string cost, bool may)
    {
        var game = Start();
        var (troll, foe) = (Put(game, "Sea Troll"), Foe(game, 0, 1, cost: cost));
        Fight(game, [troll], [(foe, troll)]);
        Assert.Equal((Zone.Graveyard, may), (In(game, foe), Offered(game, troll, "{U}")));
    }

    [Fact]
    public void Show_and_Tell_lets_a_Clone_copy_nothing_that_enters_with_it()
    {
        var game = Start();
        Held(game, Bear); var clone = Held(game, "Clone", P1);
        Play(game, "Show and Tell", "{2}{U}");
        Assert.Equal(("Test Bear", Zone.Graveyard), (Board(game), In(game, clone)));
    }

    [Fact]
    public void Exhume_lets_a_Clone_copy_nothing_that_enters_with_it()
    {
        var game = Start();
        Grave(game, Bear); var clone = Grave(game, "Clone", P1);
        Play(game, "Exhume", "{1}{B}");
        Assert.Equal(("Test Bear", Zone.Graveyard), (Board(game), In(game, clone)));
    }

    [Theory]
    [InlineData("Kaya's Wrath", "{W}{W}{B}{B}", "21:20", "Rest in Peace")]
    [InlineData("Blood Money", "{5}{B}{B}", "20:20", "Rest in Peace,Treasure,Treasure")]
    public void Kayas_Wrath_and_Blood_Money_count_what_was_destroyed_into_exile(string card, string mana, string lives, string mine)
    {
        var game = Start();
        Enter(game, "Rest in Peace"); Mine(game); Foe(game);
        Play(game, card, mana);
        Assert.Equal((lives, mine, "Foe"), (Lives(game), Board(game), ExileOf(game, P1)));
    }

    [Theory]
    [InlineData("Martyr's Cry", "{W}{W}", 1, 0, 0)]
    [InlineData("Pistus Strike", "{2}{G}", 0, 0, 1)]
    public void Martyrs_Cry_and_Pistus_Strike_mean_the_controller_and_not_the_owner(string card, string mana, int mine, int theirs, int poison)
    {
        var game = Start();
        var lent = Foe(game, cost: "{W}", keywords: "Flying");
        game.Emit(new ControlChanged(lent, P0));
        Play(game, card, mana);
        Assert.Equal((mine, theirs, poison, 0), (Hand(game), Hand(game, P1), game.P0().Poison, game.P1().Poison));
    }

    [Fact]
    public void Skull_Rend_discards_though_its_damage_is_prevented()
    {
        var game = Start();
        Junk(game, P1); Junk(game, P1);
        As(game, "Luminesce", "{W}", by: P1);
        Play(game, "Skull Rend", "{3}{B}{R}");
        Assert.Equal(("20:20", 0), (Lives(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Fell the Mighty", "{4}{W}")]
    [InlineData("Sigil Blessing", "{G}{W}")]
    [InlineData("Terrifying Presence", "{1}{G}")]
    [InlineData("Predator's Rapport", "{2}{G}")]
    [InlineData("Public Execution", "{5}{B}")]
    public void These_do_nothing_once_their_target_is_gone(string card, string mana)
    {
        var at = card == "Public Execution" ? "Foe" : "Mine";
        var game = Start(new Do(at));
        var (mine, foe, second, other) = (Mine(game), Foe(game), Mine(game, 3, 3, "Second"), Foe(game, 3, 3, "Other"));
        Play(game, card, mana, settle: false);
        Dies(game, at == "Foe" ? foe : mine);
        Assert.Equal(("3/3 3/3", "20:20"), ($"{PT(game, second)} {PT(game, other)}", Lives(game)));
        game.DealDamage(second, TargetRef.Of(P1), 3, true);
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Bioshift_moves_nothing_once_the_controllers_differ()
    {
        var game = Start(new Do("From|To"));
        var (from, to) = (Mine(game, name: "From"), Mine(game, name: "To"));
        Count(game, from, "+1/+1", 2);
        As(game, "Bioshift", "{U}", settle: false);
        game.Emit(new ControlChanged(to, P1));
        Settle(game);
        Assert.Equal("2,0", Counted(game, "+1/+1", from, to));
    }

    [Fact]
    public void Time_and_Tide_brings_what_is_attached_along()
    {
        var game = Start();
        var (mine, keeper) = (Mine(game), Put(game, "Breezekeeper"));
        var (on, over) = (Wear(game, "Holy Strength", mine), Wear(game, "Holy Strength", keeper));
        game.PhaseOut(mine);
        Assert.True(game.State.Object(on).PhasedOut);
        Play(game, "Time and Tide", "{U}{U}");
        Assert.Equal((false, true, "3/4"), (game.State.Object(on).PhasedOut, game.State.Object(over).PhasedOut, PT(game, mine)));
    }

    [Fact]
    public void Read_the_Runes_may_be_paid_in_part()
    {
        var game = Start(new Do("Mine|Forest"));
        Mine(game); Stone(game);
        var asked = 0;
        Of(game).Says = (_, x) => x is YesNo ? new DecisionResponse(Yes: asked++ == 0) : null;
        As(game, "Read the Runes", "{3}{U}");
        Assert.Equal((1, "Stone", "3-2"), (Hand(game), Board(game), Flow(game)));
    }

    [Fact]
    public void Beacon_of_Immortality_countered_stays_in_the_graveyard()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Beacon of Immortality", "{5}{W}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((Zone.Graveyard, "20:20"), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Serene_Remembrance_stays_where_all_its_targets_are_gone()
    {
        var game = Start(new Do("A"));
        var a = Grave(game, Creature("A"), P1);
        var it = Play(game, "Serene Remembrance", "{G}", settle: false);
        game.MoveToZone(a, Zone.Exile);
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Graveyard, false), (In(game, a), In(game, it), Shuffled(game)));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void Stunning_Reversal_loses_all_the_same_with_too_few_cards(int cards, bool lost)
    {
        var game = Start();
        foreach (var id in game.P0().Library.Skip(cards).ToList()) game.MoveToZone(id, Zone.Exile);
        Play(game, "Stunning Reversal", "{3}{B}");
        Gain(game, -20);
        Assert.Equal((lost, cards), (game.P0().Lost, Hand(game)));
    }

    [Fact]
    public void Hallowed_Moonlight_lets_other_tokens_be_and_keeps_a_blinked_creature_in_exile()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Hallowed Moonlight", "{1}{W}");
        Play(game, "Cloudshift", "{W}");
        Assert.Equal(Zone.Exile, In(game, mine));
        As(game, "Strike It Rich", "{R}");
        Assert.Equal("Treasure", Board(game));
    }

    [Fact]
    public void Planar_Overlay_returns_a_borrowed_land_to_its_owner()
    {
        var game = Start();
        var land = Put(game, "Plains", P1);
        game.Emit(new ControlChanged(land, P0)); game.Emit(new Tapped(land));
        Play(game, "Planar Overlay", "{2}{U}");
        Assert.Equal((Zone.Hand, 0, 1), (In(game, land), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gather_Specimens_of_both_players_cancel_out(bool both)
    {
        var game = Start();
        Turn(game, P1);
        As(game, "Gather Specimens", "{3}{U}{U}{U}");
        if (both) As(game, "Gather Specimens", "{3}{U}{U}{U}", by: P1);
        var bear = As(game, Bear, "{1}{G}", by: P1);
        Assert.Equal(both ? P1 : P0, Whose(game, bear));
    }

    [Fact]
    public void Living_Death_lets_a_Clone_copy_nothing_that_comes_back_with_it()
    {
        var game = Start();
        Grave(game, Bear); var clone = Grave(game, "Clone"); Grave(game, Bear, P1); Foe(game);
        Play(game, "Living Death", "{3}{B}{B}");
        Assert.Equal(("Test Bear", "Test Bear", Zone.Graveyard), (Board(game), Board(game, P1), In(game, clone)));
    }

    [Fact]
    public void Show_and_Tell_lets_a_Clone_copy_what_was_there_before()
    {
        var game = Start(second: new Do("Clone"));
        Held(game, Bear); var clone = Held(game, "Clone", P1); Foe(game, 4, 4, "Old");
        Play(game, "Show and Tell", "{2}{U}");
        Assert.Equal((Zone.Battlefield, "4/4"), (In(game, clone), PT(game, clone)));
    }

    [Theory]
    [InlineData(false, Zone.Hand)]
    [InlineData(true, Zone.Battlefield)]
    public void Show_and_Tell_puts_an_Aura_on_what_was_there_before(bool before, Zone zone)
    {
        var game = Start();
        Held(game, Bear); var aura = Held(game, "Pacifism", P1);
        var old = before ? Foe(game) : default;
        Play(game, "Show and Tell", "{2}{U}");
        Assert.Equal((zone, before ? old : null), (In(game, aura), game.State.Object(aura).AttachedTo));
    }

    [Fact]
    public void Blessed_Reversal_leaves_out_who_attacks_a_planeswalker()
    {
        var game = Start();
        var (one, two) = (Foe(game), Foe(game, name: "Other"));
        var walker = Walker(game);
        Turn(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [one, two], new[] { one, two }.ToImmutableDictionary(x => x, x => x == one ? TargetRef.Of(P0) : TargetRef.Of(walker))));
        As(game, "Blessed Reversal", "{1}{W}");
        Assert.Equal("23:20", Lives(game));
    }

    [Fact]
    public void Taunt_sends_them_at_you_and_not_at_your_planeswalker()
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game); var walker = Walker(game, 3);
        Play(game, "Taunt", "{U}");
        Plays(game, P1, [foe]);
        Assert.Equal((18, 3), (Life(game), Counters(game, walker, "loyalty")));
        var offered = Of(game, P1).Asked.OfType<ChooseAttackers>().Last();
        Assert.DoesNotContain(offered.LegalAttacks ?? [], x => x.Attacker == foe && x.Defender != TargetRef.Of(P0));
    }

    [Fact]
    public void Reverse_Polarity_remembers_an_artifact_that_is_gone()
    {
        var game = Start();
        var golem = Put(game, Golem(), P1);
        Hit(game, golem, P0, 4);
        Dies(game, golem);
        Play(game, "Reverse Polarity", "{W}{W}");
        Assert.Equal("24:20", Lives(game));
    }

    [Theory]
    [InlineData("Eureka", "{2}{G}{G}", true)]
    [InlineData("Eureka", "{2}{G}{G}", false)]
    [InlineData("Tempting Wurm", "{1}{G}", true)]
    public void Eureka_and_Tempting_Wurm_put_an_Aura_on_something_it_can_enchant(string card, string mana, bool host)
    {
        var game = Start();
        var aura = Held(game, "Pacifism", P1);
        var foe = host ? Foe(game) : default;
        Play(game, card, mana);
        Assert.Equal(host ? Zone.Battlefield : Zone.Hand, In(game, aura));
        if (host) Assert.Contains(game.State.Object(aura).AttachedTo, game.State.Battlefield.Where(x => x.Id != aura).Select(x => (ObjectId?)x.Id));
    }
}
