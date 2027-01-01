using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 088: creatures strengthened for a turn, counters and keywords given together, stun counters, and cards revealed from a library to be sorted.</summary>
public sealed class Parcel088Tests : CardPlay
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

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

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

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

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

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Unmask(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Decimator_of_the_Provinces_strengthens_those_there_as_it_is_cast_not_itself(bool emerge)
    {
        var game = Start(new Do("Fodder"));
        var (mine, foe, fodder) = (Mine(game), Foe(game), Mine(game, name: "Fodder"));
        var it = emerge ? Way(game, "Decimator of the Provinces", "{4}{G}{G}{G}", "with emerge", settle: false) : Play(game, "Decimator of the Provinces", "{10}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, emerge ? Zone.Graveyard : Zone.Battlefield), (In(game, it), In(game, fodder)));
        Assert.Equal("4/4 Trample; 2/2", Is(game, mine, foe));
        var late = Mine(game, name: "Late");
        Settle(game);
        Assert.Equal("7/7 Haste,Trample; 2/2", Is(game, it, late));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Angel_of_the_Dawn_strengthens_your_creatures_and_itself_for_the_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Angel of the Dawn", "{4}{W}");
        var late = Mine(game);
        Assert.Equal("4/4 Flying,Vigilance; 3/3 Vigilance; 2/2; 2/2", Is(game, it, mine, foe, late));
        Turn(game, P1);
        Assert.Equal("3/3 Flying; 2/2", Is(game, it, mine));
    }

    [Fact]
    public void Appa_the_Vigilant_lifts_everyone_for_itself_and_each_other_ally()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Appa, the Vigilant", "{5}{W}{W}");
        Assert.Equal("7/7 Flying,Vigilance; 3/3 Flying,Vigilance; 2/2", Is(game, it, mine, foe));
        Come(game, Bear);
        Come(game, Body("Theirs", type: "Ally"), P1);
        Assert.Equal("3/3 Flying,Vigilance", Is(game, mine));
        var ally = Come(game, Body("Friend", type: "Human Ally"));
        Assert.Equal("8/8 Flying,Vigilance; 4/4 Flying,Vigilance; 3/3 Flying,Vigilance; 2/2", Is(game, it, mine, ally, foe));
        Turn(game, P1);
        Assert.Equal("6/6 Flying,Vigilance; 2/2", Is(game, it, mine));
    }

    [Fact]
    public void Kamahl_Heart_of_Krosa_strengthens_your_creatures_in_each_of_your_combats()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Kamahl, Heart of Krosa", "{6}{G}{G}");
        Assert.Equal("5/5; 2/2", Is(game, it, mine));
        Go(game, Step.BeginCombat);
        Assert.Equal("8/8 Trample; 5/5 Trample; 2/2", Is(game, it, mine, foe));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("5/5; 2/2", Is(game, it, mine));
    }

    [Fact]
    public void Kamahl_Heart_of_Krosa_makes_a_land_of_yours_an_Elemental_for_the_turn()
    {
        var game = Start();
        var it = Put(game, "Kamahl, Heart of Krosa");
        var (land, theirs, mine) = (Put(game, "Forest"), Put(game, "Plains", P1), Mine(game));
        Tire(game, land);
        Pay(game, it, "{1}{G}");
        Assert.Equal("Forest", Offer(game));
        Assert.Equal(("1/1 Colorless Creature Land Elemental Forest", "1/1 Haste,Indestructible,Vigilance", "G"), (Looks(game, land), Is(game, land), TapsFor(game, land)));
        Turn(game, P1);
        Assert.Equal(("Colorless Land Forest", ""), (Looks(game, land), Kw(game, land)));
    }

    [Theory]
    [InlineData(4, "Soldier", "4/3 Flying; 3/3 Flying; 3/3 Flying")]
    [InlineData(4, "Bear", "3/2 Flying; 2/2; 2/2")]
    [InlineData(3, "Soldier", "3/2 Flying; 2/2; 2/2")]
    public void Harbin_Vanguard_Aviator_lifts_all_your_creatures_when_five_Soldiers_attack(int others, string last, string all)
    {
        var game = Start();
        var it = Play(game, "Harbin, Vanguard Aviator", "{W}{U}");
        var (home, foe) = (Mine(game, name: "Home", type: "Soldier"), Foe(game));
        ObjectId[] team = [it, .. Enumerable.Range(1, others).Select(x => Mine(game, name: $"S{x}", type: x == others ? last : "Soldier"))];
        Declare(game, team);
        Assert.Equal((others + 1, all + "; 2/2"), (game.State.Battlefield.Count(x => x.Attacking), Is(game, it, home, team[1], foe)));
        Turn(game, P1);
        Assert.Equal("3/2 Flying; 2/2", Is(game, it, home));
    }

    [Theory]
    [InlineData("Instant", false, "2/3 Flying,Trample; 3/2 Trample; 2/2")]
    [InlineData("Sorcery", false, "2/3 Flying,Trample; 3/2 Trample; 2/2")]
    [InlineData("Artifact", false, "1/3 Flying; 2/2; 2/2")]
    [InlineData("Instant", true, "1/3 Flying; 2/2; 2/2")]
    public void Balmor_Battlemage_Captain_strengthens_your_creatures_before_the_spell_resolves(string type, bool theirs, string all)
    {
        var game = Start();
        var it = Play(game, "Balmor, Battlemage Captain", "{U}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        var spell = Spell(game, "{1}", type, theirs ? P1 : P0, settle: false);
        game.CheckStateAndTriggers();
        if (!all.StartsWith('1')) ResolveTop(game);
        Assert.Equal((Zone.Stack, all), (In(game, spell), Is(game, it, mine, foe)));
        Turn(game, P1);
        Assert.Equal("1/3 Flying; 2/2", Is(game, it, mine));
    }

    [Fact]
    public void Greenbelt_Radical_turned_face_up_gives_each_of_your_creatures_a_counter_and_trample()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Way(game, "Greenbelt Radical", "{3}", "face down");
        Assert.Equal("2/2 Ward; 2/2", Is(game, it, mine));
        Unmask(game, it, "{5}{G}{G}");
        Assert.Equal(("5/5 Trample; 3/3 Trample; 2/2", "1,1,0"), (Is(game, it, mine, foe), Counted(game, "+1/+1", it, mine, foe)));
        Turn(game, P1);
        Assert.Equal("5/5; 3/3", Is(game, it, mine));
        Turn(game, P0);
        Assert.Equal("4/4", Is(game, Play(game, "Greenbelt Radical", "{3}{G}")));
    }

    [Fact]
    public void Essence_of_Antiquity_turned_face_up_untaps_your_creatures_with_hexproof()
    {
        var game = Start();
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game));
        var it = Way(game, "Essence of Antiquity", "{3}", "face down");
        Tire(game, it, mine, foe, stone);
        Unmask(game, it, "{2}{W}");
        Assert.Equal(("UUTT", "1/10 Hexproof; 2/2 Hexproof; 2/2"), (Turned(game, it, mine, foe, stone), Is(game, it, mine, foe)));
        Turn(game, P1);
        Assert.Equal("1/10; 2/2", Is(game, it, mine));
        Tire(game, mine);
        Turn(game, P0);
        var open = Play(game, "Essence of Antiquity", "{3}{W}{W}");
        Assert.Equal("1/10; 2/2", Is(game, open, mine));
        Assert.True(Tapped(game, mine));
    }

    [Fact]
    public void Roughshod_Duo_strengthens_a_creature_with_the_fourth_mana_spent_in_the_turn()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Roughshod Duo", "{2}{R}");
        Assert.Equal("3/2 Trample; 2/2", Is(game, it, mine));
        Spell(game, "{1}");
        Assert.Equal(("3/3 Trample; 2/2", "Mine,Roughshod Duo"), (Is(game, mine, foe), Offer(game)));
        Spell(game, "{5}");
        Assert.Equal("3/3 Trample", Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
        Spell(game, "{3}");
        Assert.Equal("2/2", Is(game, mine));
        Spell(game, "{3}");
        Assert.Equal("3/3 Trample", Is(game, mine));
    }

    [Fact]
    public void Burner_Rocket_strengthens_a_creature_of_yours_at_instant_speed_and_is_crewed()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        var it = Play(game, "Burner Rocket", "{1}{R}");
        Assert.Equal(("4/2 Trample; 2/2", "Mine", "Red Artifact Vehicle"), (Is(game, mine, foe), Offer(game), Looks(game, it)));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, mine));
        Pay(game, it, "", "crew");
        Assert.Equal(("3/1 Red Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, mine)));
    }

    [Fact]
    public void Thoughtweft_Lieutenant_strengthens_a_creature_for_itself_and_each_other_Kithkin()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Thoughtweft Lieutenant", "{G}{W}");
        Assert.Equal(("2/2; 3/3 Trample", "Mine,Thoughtweft Lieutenant"), (Is(game, it, mine), Offer(game)));
        Come(game, Bear);
        Come(game, Body("Theirs", type: "Kithkin"), P1);
        Assert.Equal("3/3 Trample", Is(game, mine));
        Come(game, Body("Friend", type: "Kithkin"));
        Assert.Equal("4/4 Trample", Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("Combat Professor", "{3}{W}", "2/3 Flying", "3/2 Vigilance", "Combat Professor,Mine,Small Robot,Strong", "Mine")]
    [InlineData("Slimy Dualleech", "{3}{B}", "2/4", "3/2 Deathtouch", "Mine,Slimy Dualleech,Small Robot", "Mine")]
    [InlineData("Aethershield Artificer", "{3}{W}", "3/3", "3/3 Indestructible", "Small Robot", "Small Robot")]
    public void Combat_Professor_Slimy_Dualleech_and_Aethershield_Artificer_strengthen_a_creature_in_your_combat(string name, string cost, string itself, string after, string offered, string chosen)
    {
        var game = Start(new Do(chosen));
        Mine(game);
        Mine(game, 3, 1, "Strong");
        Foe(game);
        Put(game, Body("Small Robot", 1, 1, "Robot", "{1}") with { Types = ["Artifact", "Creature"] }, P0);
        Stone(game);
        var it = Play(game, name, cost);
        var target = game.Find(chosen).Id;
        var before = Is(game, target);
        Go(game, Step.BeginCombat);
        Assert.Equal((after, offered, itself), (Is(game, target), Offer(game), Is(game, it)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(before, Is(game, target));
    }

    [Fact]
    public void Battlesong_Berserker_makes_a_creature_hard_to_block_whenever_you_attack()
    {
        var game = Start(new Do("Raider"));
        var it = Play(game, "Battlesong Berserker", "{3}{R}");
        var (raider, one, two) = (Mine(game, name: "Raider"), Foe(game, name: "One"), Foe(game, name: "Two"));
        Assert.Equal("Raider", Declare(game, raider));
        Assert.Equal(("3/2 Menace; 3/4", "Battlesong Berserker,Raider"), (Is(game, raider, it), Offer(game)));
        Assert.Equal("", Blocks(game, (one, raider)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, raider));
        Declare(game, two);
        Assert.Equal("2/2", Is(game, raider));
    }

    [Theory]
    [InlineData("{1}{B}", "Creature", "{1}", true, 18, "3/3 Menace")]
    [InlineData("{1}{B}", "Creature", "{1}{B}", false, 20, "3/3 Menace")]
    [InlineData("{1}{B}{B}", "Enchantment", "{1}{B}", true, 18, "3/3 Menace")]
    [InlineData("{2}{G}", "Creature", "{2}{G}", true, 20, "2/2")]
    [InlineData("{1}{B}", "Instant", "{1}{B}", true, 20, "2/2")]
    public void Defiler_of_Flesh_lets_life_pay_for_a_black_mana_of_a_permanent_and_strengthens(string cost, string type, string paid, bool life, int left, string after)
    {
        var game = Start(new Do("Mine", yes: life));
        Assert.Equal("4/4 Menace", Is(game, Play(game, "Defiler of Flesh", "{2}{B}{B}")));
        var mine = Mine(game);
        As(game, Trick(cost, type), paid);
        Assert.Equal((left, after), (Life(game), Is(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Defiler_of_Flesh_takes_off_only_one_black_mana_and_only_for_you()
    {
        var game = Start(new Do("Mine"));
        Put(game, "Defiler of Flesh");
        var mine = Mine(game);
        Assert.False(For(game, Held(game, Trick("{1}{B}{B}", "Creature")), "{1}"));
        Assert.False(For(game, Held(game, Trick("{1}{B}", "Creature")), ""));
        Assert.False(For(game, Held(game, Trick("{1}{G}", "Creature")), "{1}"));
        Assert.False(For(game, Held(game, Trick("{B}{B}", "Instant")), "{B}"));
        Turn(game, P1);
        Assert.False(For(game, Held(game, Trick("{1}{B}", "Creature"), P1), "{1}", by: P1));
        As(game, Trick("{1}{B}", "Creature"), "{1}{B}", by: P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Tori_DAvenant_strengthens_the_other_attackers_by_their_colors()
    {
        var game = Start();
        var it = Play(game, "Tori D'Avenant, Fury Rider", "{1}{R}{R}{W}");
        ObjectId[] team = [Mine(game, name: "Red", cost: "{R}"), Mine(game, name: "White", cost: "{W}"), Mine(game, name: "Both", cost: "{R}{W}"), Mine(game, name: "Green")];
        var (home, tired) = (Mine(game, name: "Home", cost: "{R}{W}"), Mine(game, name: "Tired", cost: "{W}"));
        Tire(game, tired);
        Declare(game, [it, .. team]);
        Assert.Equal(("3/3 Trample,Vigilance; 3/3 Trample; 3/3; 3/3 Trample; 3/3; 2/2", "UTUUTUT"), (Is(game, [it, .. team, home]), Turned(game, [it, .. team, home, tired])));
        Strike(game);
        Assert.Equal(5, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("3/3 Trample,Vigilance; 2/2; 2/2", Is(game, it, team[0], team[1]));
    }

    [Fact]
    public void Casal_finds_a_Forest_and_becomes_an_Owlbear_until_your_upkeep()
    {
        var game = Start();
        var it = Play(game, "Casal, Lurkwood Pathfinder // Casal, Pathbreaker Owlbear", "{3}{G}");
        Assert.Equal(("3/3 Vigilance", 1, 39), (Is(game, it), On(game, "Forest"), Library(game)));
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped);
        var (legend, mine) = (Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P0), Mine(game));
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Island")];
        Declare(game, it);
        Assert.Equal(("6/6 Trample,Vigilance; 4/4 Trample; 2/2", "TT"), (Is(game, it, legend, mine), Turned(game, lands)));
        Strike(game);
        Assert.Equal((14, "6/6 Legendary Green Creature Bear Bird"), (Life(game, P1), Looks(game, it).Replace("Green", "Legendary Green")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("6/6 Trample,Vigilance; 2/2", Is(game, it, legend));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("3/3 Vigilance", Is(game, it));
    }

    [Theory]
    [InlineData("Forest", false)]
    [InlineData("Island", true)]
    public void Casal_stays_as_she_is_when_the_mana_is_not_paid(string land, bool pays)
    {
        var game = Start(new Do(no: pays ? null : "pay"));
        var it = Put(game, "Casal, Lurkwood Pathfinder // Casal, Pathbreaker Owlbear");
        ObjectId[] lands = [Put(game, land), Put(game, "Island")];
        Declare(game, it);
        Assert.Equal(("3/3 Vigilance", "UU"), (Is(game, it), Turned(game, lands)));
    }

    [Fact]
    public void Gallant_Fowlknight_strengthens_your_creatures_and_gives_Kithkin_first_strike()
    {
        var game = Start();
        var (mine, kin, foe) = (Mine(game), Mine(game, type: "Kithkin"), Foe(game, type: "Kithkin"));
        var it = Play(game, "Gallant Fowlknight", "{3}{W}");
        Assert.Equal("4/4 FirstStrike; 3/2; 3/2 FirstStrike; 2/2", Is(game, it, mine, kin, foe));
        Turn(game, P1);
        Assert.Equal("3/4; 2/2; 2/2", Is(game, it, mine, kin));
    }

    [Fact]
    public void Dire_Fleet_Poisoner_helps_an_attacking_Pirate()
    {
        var game = Start();
        ObjectId[] team = [Mine(game, name: "Pirate", type: "Pirate"), Mine(game, name: "Bear")];
        Mine(game, name: "Idle", type: "Pirate");
        var wall = Foe(game, 1, 9);
        Declare(game, team);
        var it = Play(game, "Dire Fleet Poisoner", "{1}{B}");
        Assert.Equal(("2/2 Deathtouch,Flash; 3/3 Deathtouch; 2/2", "Pirate"), (Is(game, it, team[0], team[1]), Offer(game)));
        Blocks(game, (wall, team[0]));
        Strike(game);
        Assert.Equal(Zone.Graveyard, In(game, wall));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, team[0]));
        Assert.True(CanCast(game, Held(game, "Dire Fleet Poisoner")));
    }

    [Fact]
    public void Goreclaw_makes_strong_creatures_cheaper()
    {
        var game = Start();
        Put(game, "Goreclaw, Terror of Qal Sisma");
        Assert.True(For(game, Held(game, Body("Four", 4, 1, cost: "{3}{G}")), "{1}{G}"));
        Assert.False(For(game, Held(game, Body("Four", 4, 1, cost: "{3}{G}")), "{2}"));
        Assert.False(For(game, Held(game, Body("Four", 4, 1, cost: "{3}{G}")), "{G}"));
        Assert.False(For(game, Held(game, Body("Three", 3, 9, cost: "{3}{G}")), "{2}{G}"));
        Assert.False(For(game, Held(game, Trick("{3}{G}", "Artifact")), "{2}{G}"));
        Turn(game, P1);
        Assert.False(For(game, Held(game, Body("Theirs", 4, 1, cost: "{3}{G}"), P1), "{2}{G}", by: P1));
    }

    [Fact]
    public void Goreclaw_attacking_strengthens_the_strong_creatures_you_control()
    {
        var game = Start();
        var it = Play(game, "Goreclaw, Terror of Qal Sisma", "{3}{G}");
        var (strong, weak, foe) = (Mine(game, 4, 1), Mine(game, 3, 5), Foe(game, 5, 5));
        Declare(game, it);
        Assert.Equal("5/4 Trample; 5/2 Trample; 3/5; 5/5", Is(game, it, strong, weak, foe));
        Turn(game, P1);
        Assert.Equal("4/3; 4/1", Is(game, it, strong));
    }

    [Fact]
    public void Sight_of_the_Scalelords_strengthens_tough_creatures_in_your_combat()
    {
        var game = Start();
        Play(game, "Sight of the Scalelords", "{4}{G}");
        var (tough, soft, foe) = (Mine(game, 1, 4), Mine(game, 5, 3), Foe(game, 1, 4));
        Go(game, Step.BeginCombat);
        Assert.Equal("3/6 Vigilance; 5/3; 1/4", Is(game, tough, soft, foe));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("1/4", Is(game, tough));
    }

    [Fact]
    public void Flensing_Raptor_lifts_another_creature_with_toxic()
    {
        var game = Start();
        var first = Play(game, "Flensing Raptor", "{2}{W}");
        Assert.Equal(("2/2 Flying,Toxic", 0), (Is(game, first), Times(game, "target")));
        var (toxic, plain, foe) = (Put(game, "Bilious Skulldweller"), Mine(game), Put(game, "Bilious Skulldweller", P1));
        var size = PT(game, toxic);
        var it = Play(game, "Flensing Raptor", "{2}{W}");
        Assert.Equal("Bilious Skulldweller,Flensing Raptor", Offer(game));
        Assert.Equal(1, new[] { first, toxic }.Count(x => Counters(game, x) == 0 && Has(game, x, "Flying") && PT(game, x) == (x == first ? "3/3" : "2/2")));
        Assert.Equal(("2/2 Flying,Toxic", "1/1"), (Is(game, it), size));
        Fight(game, [it]);
        Assert.Equal((18, 1), (Life(game, P1), game.P1().Poison));
    }

    [Fact]
    public void Due_Diligence_strengthens_two_creatures_one_for_good()
    {
        var game = Start(new Do("Worn|Mine"));
        var (worn, mine, foe) = (Mine(game, name: "Worn"), Mine(game), Foe(game));
        Play(game, "Due Diligence", "{2}{W}");
        Assert.Equal(("4/4 Vigilance; 4/4 Vigilance; 2/2", "Mine"), (Is(game, worn, mine, foe), Offer(game)));
        Turn(game, P1);
        Assert.Equal("4/4 Vigilance; 2/2", Is(game, worn, mine));
    }

    [Fact]
    public void Triceraton_Commander_brings_x_Dinosaurs_and_lifts_the_others()
    {
        var game = Start(new Do(number: 2));
        var it = As(game, "Triceraton Commander", "{4}{W}{W}");
        Assert.Equal(("2/2 Flying", "2/2 White Creature Dinosaur Soldier, 2/2 White Creature Dinosaur Soldier"), (Is(game, it), Made(game)));
        var tokens = Tokens(game).Select(x => x.Id).ToArray();
        var (mine, foe) = (Mine(game), Foe(game, type: "Dinosaur"));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it, tokens[0]);
        Assert.Equal("2/2 Flying; 3/3 Flying; 3/3 Flying; 2/2; 2/2", Is(game, it, tokens[0], tokens[1], mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, tokens[1]));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Arborea Pegasus")]
    public void Arborea_Pegasus_lifts_any_creature_itself_too(string wants)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Arborea Pegasus", "{3}{W}");
        Assert.Equal(("Arborea Pegasus,Foe,Mine", "2/2", wants == "Foe" ? "2/3 Flying; 3/3 Flying" : "3/4 Flying; 2/2"), (Offer(game), Is(game, mine), Is(game, it, foe)));
        Turn(game, P1);
        Assert.Equal("2/3 Flying; 2/2", Is(game, it, foe));
    }

    [Fact]
    public void The_Immortal_Weapons_return_a_spell_and_strengthen_any_creature_for_noncreature_spells()
    {
        var game = Start(new Do("Trick|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var (trick, corpse) = (Grave(game, Trick()), Grave(game, Bear));
        Grave(game, Trick(name: "Theirs"), P1);
        Assert.Equal("4/4", Is(game, Play(game, "The Immortal Weapons", "{4}{R}")));
        Assert.Equal(("Hand,Graveyard", "Trick", "2/2"), (Zones(game, trick, corpse), Offer(game), Is(game, foe)));
        As(game, Bear, "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/2", Is(game, foe));
        Spell(game, "{1}", "Artifact");
        Assert.Equal("4/2 Menace; 2/2", Is(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, foe));
    }

    [Fact]
    public void Gempalm_Avenger_cycled_strengthens_every_Soldier()
    {
        var game = Start();
        var (mine, soldier, foe) = (Mine(game), Mine(game, type: "Soldier"), Foe(game, type: "Soldier"));
        var it = Held(game, "Gempalm Avenger");
        Pay(game, it, "{2}{W}", "cycling");
        Assert.Equal((Zone.Graveyard, 39, 1), (In(game, it), Library(game), Hand(game)));
        Assert.Equal("2/2; 3/3 FirstStrike; 3/3 FirstStrike", Is(game, mine, soldier, foe));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2", Is(game, soldier, foe));
        Turn(game, P0);
        var cast = Play(game, "Gempalm Avenger", "{5}{W}");
        Assert.Equal("3/5; 2/2", Is(game, cast, soldier));
    }

    [Theory]
    [InlineData("Bear", "4/4 Trample; 4/4 Trample; 2/2; 1/1")]
    [InlineData("Elf", "2/2; 2/2; 4/4 Trample; 3/3 Trample")]
    public void Tribal_Forcemage_turned_face_up_strengthens_a_type_on_both_sides(string type, string all)
    {
        var game = Start(new Do(says: type));
        var (mine, foe, elf) = (Mine(game), Foe(game), Mine(game, type: "Elf"));
        var it = Way(game, "Tribal Forcemage", "{3}", "face down");
        Assert.Equal("2/2", Is(game, it));
        Unmask(game, it, "{1}{G}");
        Assert.Equal(all, Is(game, mine, foe, elf, it));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2; 2/2; 1/1", Is(game, mine, foe, elf, it));
        Turn(game, P0);
        Assert.Equal("1/1", Is(game, Play(game, "Tribal Forcemage", "{1}{G}")));
    }

    [Fact]
    public void Bestial_Fury_draws_later_and_strengthens_the_enchanted_creature_when_blocked()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, wall, second) = (Mine(game), Mine(game, name: "Other"), Foe(game, 1, 3), Foe(game, 1, 3));
        Play(game, "Bestial Fury", "{2}{R}");
        Declare(game, mine, other);
        Assert.Equal(("2/2", 0), (Is(game, mine), Hand(game)));
        Blocks(game, (wall, mine), (second, mine));
        Assert.Equal("6/2 Trample; 2/2", Is(game, mine, other));
        Strike(game);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void In_the_Web_of_War_sends_each_new_creature_of_yours_at_once()
    {
        var game = Start();
        var old = Mine(game);
        Play(game, "In the Web of War", "{3}{R}{R}");
        var foe = Come(game, Bear, P1);
        var fresh = As(game, Bear, "{1}{G}");
        Assert.Equal("2/2; 2/2; 4/2 Haste", Is(game, old, foe, fresh));
        Assert.Equal("Test Bear", Declare(game, fresh));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, fresh));
    }

    [Theory]
    [InlineData("Mine", "4/4 Indestructible,Trample; 0", 2)]
    [InlineData("Cart", "; 2", 0)]
    [InlineData("", "2/2; 0", 0)]
    public void Agonasaur_Rex_cycled_grows_a_creature_or_a_Vehicle(string wants, string after, int counters)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, cart) = (Mine(game), Put(game, Thing("Cart", "{2}", "Artifact") with { Subtypes = ["Vehicle"] }, P0));
        Foe(game);
        Stone(game);
        var it = Held(game, "Agonasaur Rex");
        Pay(game, it, "{2}{G}", "cycling");
        Assert.Equal((Zone.Graveyard, 39, "Cart,Foe,Mine", counters), (In(game, it), Library(game), Offer(game), Counters(game, mine)));
        Assert.Equal(after, $"{(wants == "Cart" ? "" : Is(game, mine))}; {Counters(game, cart)}");
        Assert.Equal(wants == "Cart" ? "Indestructible,Trample" : "", Kw(game, cart));
        Turn(game, P1);
        Assert.Equal((counters == 2 ? "4/4" : "2/2", ""), (Is(game, mine), Kw(game, cart)));
    }

    [Fact]
    public void Agonasaur_Rex_cast_is_an_eight_eight_and_triggers_nothing()
    {
        var game = Start();
        var mine = Mine(game);
        Assert.Equal("8/8 Trample; 2/2", Is(game, Play(game, "Agonasaur Rex", "{3}{G}{G}"), mine));
    }

    [Fact]
    public void Captain_America_Steve_Rogers_shields_another_creature_as_he_attacks()
    {
        var game = Start();
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Captain America, Steve Rogers", "{3}{W}{W}");
        Declare(game, it);
        Assert.Equal(("4/4 Lifelink; 3/3 Indestructible", "Mine"), (Is(game, it, mine), Offer(game)));
        game.Destroy(mine);
        Strike(game);
        Assert.Equal(("24:16", Zone.Battlefield), (Lives(game), In(game, mine)));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Fact]
    public void Foggy_Nelson_shields_another_creature_of_yours_at_instant_speed()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        var it = Play(game, "Foggy Nelson, On Retainer", "{2}{W}");
        Assert.Equal(("1/3 Flash; 3/3 Hexproof; 2/2", "Mine"), (Is(game, it, mine, foe), Offer(game)));
        Turn(game, P0);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Fact]
    public void Spider_Man_Peter_Parker_shields_a_creature_whenever_you_gain_life()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Spider-Man, Peter Parker", "{3}{W}{W}");
        Gain(game, -3);
        Gain(game, 3, P1);
        Assert.Equal("4/4 Flying; 2/2", Is(game, it, mine));
        Gain(game, 3);
        Assert.Equal(("4/4 Flying; 3/3 Indestructible", "Mine,Spider-Man, Peter Parker"), (Is(game, it, mine), Offer(game)));
        Gain(game, 1);
        Turn(game, P1);
        Assert.Equal("4/4", Is(game, mine));
    }

    [Theory]
    [InlineData("{1}{W}", false, "3/3 Vigilance; 3/3 Vigilance; 2/2; 2/2", "3/3")]
    [InlineData("{1}{B}", false, "3/3 Menace; 3/3 Menace; 2/2; 2/2", "3/3")]
    [InlineData("{W}{B}", false, "4/4 Menace,Vigilance; 4/4 Menace,Vigilance; 2/2; 2/2", "4/4")]
    [InlineData("{1}{G}", false, "2/2; 2/2; 2/2; 2/2", "2/2")]
    [InlineData("{1}{W}", true, "2/2; 2/2; 2/2; 2/2", "2/2")]
    public void Ardbert_Warrior_of_Darkness_strengthens_your_legends_for_white_and_black_spells(string cost, bool theirs, string all, string left)
    {
        var game = Start();
        var it = Play(game, "Ardbert, Warrior of Darkness", "{1}{W}{B}");
        var (legend, mine, foe) = (Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P0), Mine(game), Put(game, Body("Their Legend") with { Supertypes = ["Legendary"] }, P1));
        Spell(game, cost, by: theirs ? P1 : P0);
        Assert.Equal(all, Is(game, it, legend, mine, foe));
        Turn(game, P1);
        Assert.Equal($"{left}; {left}", Is(game, it, legend));
    }

    [Fact]
    public void Bard_the_Bowman_strengthens_a_creature_with_the_second_card_of_a_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bard the Bowman", "{1}{W}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Draws(game, 1);
        Draws(game, 2, P1);
        Assert.Equal("1/3 Reach; 2/2; 2/2", Is(game, it, mine, foe));
        Draws(game, 1);
        Assert.Equal(("1/3 Reach; 2/2; 3/3 Lifelink", "Bard the Bowman,Foe,Mine"), (Is(game, it, mine, foe), Offer(game)));
        Draws(game, 3);
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, foe));
        Draws(game, 2);
        Assert.Equal("4/4 Lifelink", Is(game, foe));
    }

    [Fact]
    public void First_Day_of_Class_welcomes_the_creatures_of_this_turn()
    {
        var game = Start(new Do("Idle"));
        var (old, idle) = (Mine(game), Held(game, Trick(name: "Idle")));
        Play(game, "First Day of Class", "{1}{R}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, idle), Hand(game)));
        var fresh = As(game, Bear, "{1}{G}");
        var second = Come(game, Bear);
        var theirs = Come(game, Bear, P1);
        Assert.Equal(("2/2; 3/3 Haste; 3/3 Haste; 2/2", "Test Bear"), (Is(game, old, fresh, second, theirs), Declare(game, fresh)));
        Turn(game, P1);
        Assert.Equal("3/3; 2/2", Is(game, fresh, Come(game, Bear)));
    }

    [Fact]
    public void First_Day_of_Class_may_fetch_a_Lesson()
    {
        var game = Start(new Do("Environmental Sciences"));
        ObjectId[] all = [Outside(game, "Environmental Sciences"), Held(game, Trick())];
        Play(game, "First Day of Class", "{1}{R}");
        Assert.Equal("Hand,Hand", Zones(game, all));
    }

    [Fact]
    public void Wartime_Protestors_welcome_another_Ally()
    {
        var game = Start();
        var it = Play(game, "Wartime Protestors", "{3}{R}");
        var ally = As(game, Body("Friend", type: "Human Ally"), "{1}{G}");
        ObjectId[] others = [Come(game, Bear), Come(game, Body("Theirs", type: "Ally"), P1)];
        Assert.Equal("4/4 Haste; 3/3 Haste; 2/2; 2/2", Is(game, [it, ally, .. others]));
        Assert.Equal("Friend", Declare(game, ally));
        Turn(game, P1);
        Assert.Equal("4/4 Haste; 3/3", Is(game, it, ally));
    }

    [Fact]
    public void Surrak_and_Goreclaw_welcome_another_nontoken_creature()
    {
        var game = Start();
        var (old, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Surrak and Goreclaw", "{4}{G}{G}");
        Assert.Equal("6/5 Trample; 2/2 Trample; 2/2", Is(game, it, old, foe));
        var fresh = As(game, Bear, "{1}{G}");
        var token = Come(game, Bear with { IsToken = true });
        var theirs = Come(game, Bear, P1);
        Assert.Equal("3/3 Haste,Trample; 2/2 Trample; 2/2; 6/5 Trample", Is(game, fresh, token, theirs, it));
        Turn(game, P1);
        Assert.Equal("3/3 Trample", Is(game, fresh));
    }

    [Fact]
    public void Captain_America_Team_Leader_grows_with_each_other_Hero()
    {
        var game = Start();
        var it = Play(game, "Captain America, Team Leader", "{R}{W}{U}");
        Assert.Equal("3/3", Is(game, it));
        var hero = As(game, Body("Friend", type: "Human Hero"), "{1}{G}");
        ObjectId[] others = [Come(game, Bear), Come(game, Body("Theirs", type: "Hero"), P1)];
        Assert.Equal(("4/4; 3/3 Haste,Vigilance; 2/2; 2/2", "1,1"), (Is(game, [it, hero, .. others]), Counted(game, "+1/+1", it, hero)));
        Turn(game, P1);
        Assert.Equal("4/4; 3/3", Is(game, it, hero));
    }

    [Fact]
    public void Jaded_Analyst_may_attack_after_a_second_card()
    {
        var game = Start();
        var it = Play(game, "Jaded Analyst", "{1}{U}");
        Draws(game, 1);
        Assert.Equal(("3/2 Defender", ""), (Is(game, it), Declare(game, it)));
        Draws(game, 1);
        Assert.Equal(("3/2 Vigilance", "Jaded Analyst", false), (Is(game, it), Declare(game, it), Tapped(game, it)));
        Turn(game, P1);
        Assert.Equal("3/2 Defender", Is(game, it));
    }

    [Theory]
    [InlineData(true, "1,1,0")]
    [InlineData(false, "1,0,1")]
    public void Unstable_Hulk_turned_face_up_grows_and_costs_a_turn(bool turned, string turns)
    {
        var game = Start();
        var it = turned ? Way(game, "Unstable Hulk", "{3}", "face down") : Play(game, "Unstable Hulk", "{1}{R}{R}");
        Assert.Equal("2/2", Is(game, it));
        if (turned)
        {
            Unmask(game, it, "{3}{R}{R}");
            Assert.Equal("8/8 Trample", Is(game, it));
        }
        Assert.Equal(turns, Order(game, 3));
        Assert.Equal("2/2", Is(game, it));
    }

    /// <summary>Plays the next turns and names whose they were.</summary>
    static string Order(Game game, int turns)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        var before = game.Log.OfType<TurnBegan>().Count();
        game.Run(game.State.Turn + turns);
        return string.Join(",", game.Log.OfType<TurnBegan>().Skip(before).Select(x => x.Player.Value));
    }

    [Theory]
    [InlineData("", "3/2 FirstStrike,Flying", "Battlefield,Graveyard")]
    [InlineData("Flying", "2/2 Flying", "Graveyard,Battlefield")]
    public void Crimson_Roc_strikes_first_at_what_cannot_fly(string keywords, string after, string zones)
    {
        var game = Start();
        var it = Play(game, "Crimson Roc", "{4}{R}");
        var foe = Foe(game, 3, 3, keywords: keywords);
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.Equal(after, Is(game, it));
        Strike(game);
        Assert.Equal(zones, Zones(game, it, foe));
        Turn(game, P0);
        if (keywords == "") Assert.Equal("2/2 Flying", Is(game, it));
    }

    [Theory]
    [InlineData(0, "4/4")]
    [InlineData(1, "6/4 Trample")]
    [InlineData(2, "8/4 Trample")]
    public void Giant_Shark_scents_each_wounded_blocker(int wounded, string after)
    {
        var game = Start();
        Tire(game, Put(game, "Island"));
        var it = Play(game, "Giant Shark", "{5}{U}");
        ObjectId[] walls = [Foe(game, 1, 5), Foe(game, 1, 5), Foe(game, 1, 5)];
        foreach (var wall in walls.Take(wounded)) Hit(game, it, wall, 1);
        Assert.Equal("", Declare(game, it));
        Put(game, "Island", P1);
        Declare(game, it);
        Blocks(game, [.. walls.Select(x => (x, it))]);
        Assert.Equal(after, Is(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", Is(game, it));
    }

    [Theory]
    [InlineData(true, "6/4 Trample")]
    [InlineData(false, "4/4")]
    public void Giant_Shark_scents_a_wounded_attacker_it_blocks_and_needs_an_Island(bool wounded, string after)
    {
        var game = Start();
        var island = Put(game, "Island");
        var it = Put(game, "Giant Shark");
        var foe = Foe(game, 3, 9);
        Turn(game, P1);
        if (wounded) Hit(game, it, foe, 1);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.Equal(after, Is(game, it));
        Dies(game, island);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, "5/5 Trample")]
    [InlineData(false, "4/4")]
    public void Lunk_Errant_grows_when_it_attacks_alone(bool alone, string after)
    {
        var game = Start();
        var it = Play(game, "Lunk Errant", "{5}{R}");
        var mine = Mine(game);
        Declare(game, alone ? [it] : [it, mine]);
        Assert.Equal((after, "2/2"), (Is(game, it), Is(game, mine)));
        Turn(game, P1);
        Assert.Equal("4/4", Is(game, it));
    }

    [Theory]
    [InlineData(4, 1, "3/2 Menace", "")]
    [InlineData(3, 9, "2/2", "Foe")]
    public void Courageous_Goblin_is_bold_beside_a_strong_creature(int power, int toughness, string after, string blocked)
    {
        var game = Start();
        var it = Play(game, "Courageous Goblin", "{1}{R}");
        Mine(game, power, toughness);
        var foe = Foe(game, 5, 5);
        Declare(game, it);
        Assert.Equal((after, blocked), (Is(game, it), Blocks(game, (foe, it))));
        Turn(game, P1);
        if (blocked == "") Assert.Equal("2/2", Is(game, it));
    }

    [Fact]
    public void Brightfield_Glider_flies_when_it_attacks_saddled()
    {
        var game = Start(new Do("Rider"));
        var it = Play(game, "Brightfield Glider", "{W}");
        Declare(game, it);
        Assert.Equal("1/1 Vigilance", Is(game, it));
        Turn(game, P0);
        var small = Mine(game, 2, 2, "Small");
        Assert.False(Offered(game, it, "", "saddle"));
        var rider = Mine(game, 3, 3, "Rider");
        OnlyAsASorcery(game, it, "", "saddle");
        Pay(game, it, "", "saddle");
        Assert.Equal(("1/1 Vigilance", "TU"), (Is(game, it), Turned(game, rider, small)));
        Declare(game, it);
        Assert.Equal("2/3 Flying,Vigilance", Is(game, it));
        Turn(game, P0);
        Assert.Equal("1/1 Vigilance", Is(game, it));
        Declare(game, it);
        Assert.Equal("1/1 Vigilance", Is(game, it));
    }

    [Theory]
    [InlineData(true, "4/1 Trample")]
    [InlineData(false, "1/1")]
    public void Dwarven_Berserker_rages_when_blocked(bool blocked, string after)
    {
        var game = Start();
        var it = Play(game, "Dwarven Berserker", "{1}{R}");
        var foe = Foe(game, 1, 1);
        Declare(game, it);
        Assert.Equal("1/1", Is(game, it));
        Blocks(game, blocked ? [(foe, it)] : []);
        Assert.Equal(after, Is(game, it));
        Strike(game);
        Assert.Equal(blocked ? 17 : 19, Life(game, P1));
    }

    [Fact]
    public void Root_Spider_strikes_first_when_it_blocks()
    {
        var game = Start();
        var it = Play(game, "Root Spider", "{3}{G}");
        var foe = Foe(game, 3, 3);
        Declare(game, it);
        Blocks(game, (foe, it));
        Assert.Equal("2/2", Is(game, it));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.Equal("3/2 FirstStrike", Is(game, it));
        Strike(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, foe));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, it));
    }

    [Fact]
    public void Altac_Bloodseeker_rages_for_each_creature_an_opponent_loses()
    {
        var game = Start();
        var (mine, foe, second, stone) = (Mine(game), Foe(game), Foe(game), Stone(game, P1));
        var it = As(game, "Altac Bloodseeker", "{1}{R}");
        Dies(game, mine);
        Dies(game, stone);
        Assert.Equal(("2/1", ""), (Is(game, it), Declare(game, it)));
        Dies(game, foe);
        Assert.Equal(("4/1 FirstStrike,Haste", "Altac Bloodseeker"), (Is(game, it), Declare(game, it)));
        Dies(game, second);
        Assert.Equal("6/1 FirstStrike,Haste", Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/1", Is(game, it));
    }

    [Theory]
    [InlineData("Kruin Striker", "{1}{R}", "2/1", "3/1 Trample", "Creature", "Artifact")]
    [InlineData("Salivating Gremlins", "{2}{R}", "2/3", "4/3 Trample", "Artifact", "Creature")]
    public void Kruin_Striker_and_Salivating_Gremlins_grow_when_a_permanent_enters(string name, string cost, string before, string after, string type, string other)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Come(game, Thing("Theirs", "{2}", type), P1);
        Come(game, Thing("Other", "{2}", other));
        Assert.Equal(before, Is(game, it));
        Spell(game, "{2}", type);
        Assert.Equal(after, Is(game, it));
        Turn(game, P1);
        Assert.Equal(before, Is(game, it));
    }

    [Fact]
    public void Territorial_Boar_grows_when_a_strong_creature_of_yours_enters()
    {
        var game = Start();
        var it = Play(game, "Territorial Boar", "{1}{G}");
        Come(game, Body("Three", 3, 9));
        Come(game, Body("Theirs", 4, 4), P1);
        Assert.Equal("2/2", Is(game, it));
        As(game, Body("Four", 4, 1), "{1}{G}");
        Assert.Equal("3/3 Vigilance", Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, it));
    }

    [Theory]
    [InlineData(null, 2, 0, "3/4")]
    [InlineData("P0", 2, 0, "4/4 Lifelink,Menace")]
    [InlineData("P1", 2, 2, "3/4")]
    [InlineData("P0", 0, 2, "3/4")]
    public void Rot_Farm_Mortipede_grows_once_when_creature_cards_leave_your_graveyard(string exiled, int mine, int theirs, string after)
    {
        var game = Start(new Do(exiled ?? ""));
        var it = Play(game, "Rot Farm Mortipede", "{3}{B}");
        for (var i = 0; i < mine; i++) Grave(game, Bear);
        for (var i = 0; i < theirs; i++) Grave(game, Bear, P1);
        Grave(game, Trick());
        if (exiled is not null) PlayLand(game, "Bojuka Bog");
        Assert.Equal((after, exiled == "P0" ? 0 : mine + 1), (Is(game, it), Buried(game)));
        Turn(game, P1);
        Assert.Equal("3/4", Is(game, it));
    }

    [Fact]
    public void Abyssal_Nocturnus_grows_for_each_card_an_opponent_discards()
    {
        var game = Start();
        var it = Play(game, "Abyssal Nocturnus", "{1}{B}{B}");
        game.Discard(P0, Held(game, Bear));
        Settle(game);
        Assert.Equal("2/2", Is(game, it));
        game.Discard(P1, Held(game, Bear, P1));
        Settle(game);
        Assert.Equal("4/4 Fear", Is(game, it));
        var (green, black) = (Foe(game), Foe(game, cost: "{B}", name: "Black"));
        Declare(game, it);
        Assert.Equal("Black", Blocks(game, (green, it), (black, it)));
        game.Discard(P1, Held(game, Bear, P1));
        Settle(game);
        Assert.Equal("6/6 Fear", Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, it));
    }

    [Fact]
    public void Bloodhaze_Wolverine_strikes_first_with_the_second_card_of_a_turn()
    {
        var game = Start();
        var it = Play(game, "Bloodhaze Wolverine", "{1}{R}");
        Draws(game, 1);
        Draws(game, 2, P1);
        Assert.Equal("2/1", Is(game, it));
        Draws(game, 3);
        Assert.Equal("3/2 FirstStrike", Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/1", Is(game, it));
        Draws(game, 2);
        Assert.Equal("3/2 FirstStrike", Is(game, it));
    }

    [Theory]
    [InlineData("{2}{G}")]
    [InlineData("{2}{U}")]
    public void Ant_Man_Reformed_Rogue_grows_for_green_and_slips_past_for_blue(string cost)
    {
        var game = Start();
        var (it, foe) = (Play(game, "Ant-Man, Reformed Rogue", cost), Foe(game));
        Spell(game, "{R}");
        Spell(game, "{G}", by: P1);
        Assert.Equal("2/3", Is(game, it));
        Spell(game, "{G}");
        Assert.Equal("3/3 Trample", Is(game, it));
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Assert.Equal("2/3", Is(game, it));
        Spell(game, "{U}");
        Assert.Equal("1/3", Is(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal((19, 1), (Life(game, P1), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/3", Is(game, it));
    }

    [Theory]
    [InlineData("{3}{R}", "{3}{R}", false, "4/4 Vigilance")]
    [InlineData("{2}{R}", "{2}{R}", false, "2/4")]
    [InlineData("{X}{R}", "{3}{R}", false, "4/4 Vigilance")]
    [InlineData("{X}{R}", "{2}{R}", false, "2/4")]
    [InlineData("{3}{R}", "{3}{R}", true, "2/4")]
    public void Kulrath_Mystic_grows_for_a_spell_of_mana_value_four(string cost, string paid, bool theirs, string after)
    {
        var game = Start();
        var it = Play(game, "Kulrath Mystic", "{2}{U}");
        As(game, Trick(cost, "Instant"), paid, by: theirs ? P1 : P0);
        Assert.Equal(after, Is(game, it));
        Turn(game, P1);
        Assert.Equal("2/4", Is(game, it));
    }

    [Fact]
    public void Bloodsky_Berserker_grows_with_your_second_spell_of_a_turn()
    {
        var game = Start();
        var it = Play(game, "Bloodsky Berserker", "{1}{B}");
        Spell(game, "{1}", by: P1);
        Assert.Equal("1/1", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal(("3/3 Menace", 2), (Is(game, it), Counters(game, it)));
        Spell(game, "{1}");
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal("3/3", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal("5/5 Menace", Is(game, it));
    }

    [Fact]
    public void Unswerving_Sloth_untaps_your_creatures_when_it_attacks_saddled()
    {
        var game = Start(new Do("Rider"));
        var it = Play(game, "Unswerving Sloth", "{3}{W}{W}");
        var (rider, tired, foe, stone) = (Mine(game, 4, 4, "Rider"), Mine(game), Foe(game), Stone(game));
        Tire(game, tired, foe, stone);
        Declare(game, it);
        Assert.Equal(("5/5", "TUTTT"), (Is(game, it), Turned(game, it, rider, tired, foe, stone)));
        Turn(game, P0);
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.Emit(new Untapped(it));
        Pay(game, it, "", "saddle");
        Assert.Equal("TT", Turned(game, rider, tired));
        Declare(game, it);
        Assert.Equal(("5/5 Indestructible", "UUUTT"), (Is(game, it), Turned(game, it, rider, tired, foe, stone)));
        Turn(game, P1);
        Assert.Equal("5/5", Is(game, it));
    }

    [Fact]
    public void Pristine_Skywise_untaps_protected_from_a_color_for_a_noncreature_spell()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Pristine Skywise", "{4}{W}{U}");
        ObjectId[] foes = [Foe(game, name: "Red", cost: "{R}", keywords: "Reach"), Foe(game, name: "Green", keywords: "Reach"), Foe(game, name: "Ground")];
        Tire(game, it);
        As(game, Bear, "{1}{G}");
        Assert.Equal("T", Turned(game, it));
        Spell(game, "{1}", "Artifact");
        Assert.Equal(("U", "6/4"), (Turned(game, it), PT(game, it)));
        Declare(game, it);
        Assert.Equal("Green", Blocks(game, [.. foes.Select(x => (x, it))]));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("Red", Blocks(game, (foes[0], it)));
    }

    [Fact]
    public void Gurmag_Rakshasa_weakens_one_and_strengthens_another()
    {
        var game = Start(new Do("Mine|Foe"));
        var first = Play(game, "Gurmag Rakshasa", "{4}{B}{B}");
        Assert.Equal("5/5 Menace", Is(game, first));
        var (mine, foe) = (Mine(game), Foe(game, 3, 3));
        var it = Play(game, "Gurmag Rakshasa", "{4}{B}{B}");
        Assert.Equal("5/5 Menace; 5/5 Menace; 4/4; 1/1", Is(game, first, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2; 3/3", Is(game, mine, foe));
    }

    [Theory]
    [InlineData(3, "Battlefield", "1/1")]
    [InlineData(2, "Graveyard", null)]
    public void Blitz_Leech_weakens_a_creature_and_takes_its_counters(int size, string zone, string after)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, size, size));
        Count(game, mine, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Count(game, foe, "flying", 1);
        Turn(game, P1);
        Assert.Equal("5/2 Flash", Is(game, Play(game, "Blitz Leech", "{5}{B}")));
        Assert.Equal((zone, "3/3", "Foe"), (Zones(game, foe), Is(game, mine), Offer(game)));
        if (after is null) return;
        Assert.Equal((after, "0,0"), (Is(game, foe), $"{Counters(game, foe)},{Counters(game, foe, "flying")}"));
        Turn(game, P0);
        Assert.Equal("3/3", Is(game, foe));
    }

    [Theory]
    [InlineData("P0", "6/7 Flash,Reach; 4/4; 2/2", "UTT")]
    [InlineData("P1", "4/5 Flash,Reach; 2/2; 4/4 Shroud", "TUT")]
    public void Great_Oak_Guardian_strengthens_and_untaps_a_players_creatures(string who, string all, string taps)
    {
        var game = Start(new Do(who));
        var (mine, foe, stone) = (Mine(game), Foe(game, keywords: who == "P1" ? "Shroud" : ""), Stone(game));
        Turn(game, P1);
        Tire(game, mine, foe, stone);
        var it = Play(game, "Great Oak Guardian", "{5}{G}");
        Assert.Equal((all, taps, "P0,P1"), (Is(game, it, mine, foe), Turned(game, mine, foe, stone), Offer(game)));
        Turn(game, P0);
        Assert.Equal("4/5 Flash,Reach; 2/2", Is(game, it, mine));
    }

    [Fact]
    public void Bolg_strengthens_Goblins_and_Orcs_in_every_combat()
    {
        var game = Start();
        var it = Play(game, "Bolg, Erebor's Reckoning", "{4}{B}{R}");
        ObjectId[] all = [it, Mine(game, type: "Goblin"), Mine(game, type: "Orc"), Mine(game), Foe(game, type: "Goblin")];
        Go(game, Step.BeginCombat);
        Assert.Equal("6/6 Trample; 4/4; 4/4; 2/2; 1/1", Is(game, all));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("6/6 Trample; 4/4; 4/4; 2/2; 1/1", Is(game, all));
        Turn(game, P0);
        Assert.Equal("6/6 Trample; 2/2; 2/2; 2/2; 2/2", Is(game, all));
    }

    [Fact]
    public void Guac_and_Marshmallow_Pizza_untaps_a_creature_and_is_eaten()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        Tire(game, mine, foe);
        var it = Play(game, "Guac & Marshmallow Pizza", "{G}");
        Assert.Equal(("2/2; 4/4", "TU", "Foe,Mine"), (Is(game, mine, foe), Turned(game, mine, foe), Offer(game)));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, foe));
        Pay(game, it, "{2}{T}", "gain 3 life");
        Assert.Equal(("23:20", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Bazaar_Krovod_untaps_another_attacker()
    {
        var game = Start();
        var it = Play(game, "Bazaar Krovod", "{4}{W}");
        var mine = Mine(game);
        Mine(game, name: "Home");
        Declare(game, it, mine);
        Assert.Equal(("2/5; 2/4", "TU", "Mine"), (Is(game, it, mine), Turned(game, it, mine), Offer(game)));
        Strike(game);
        Assert.Equal(16, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Agrus_Kos_strengthens_red_and_white_attackers()
    {
        var game = Start();
        var it = Play(game, "Agrus Kos, Wojek Veteran", "{3}{R}{W}");
        ObjectId[] team = [it, Mine(game, cost: "{R}"), Mine(game, cost: "{W}"), Mine(game)];
        var home = Mine(game, cost: "{R}{W}");
        Declare(game, team);
        Assert.Equal("5/5; 4/2; 2/4; 2/2; 2/2", Is(game, [.. team, home]));
        Turn(game, P1);
        Assert.Equal("3/3; 2/2; 2/2", Is(game, it, team[1], team[2]));
    }

    [Theory]
    [InlineData(true, false, "3/3", "TU")]
    [InlineData(true, true, "3/3", "UU")]
    [InlineData(false, false, "2/2", "UU")]
    public void Strategic_Intervention_helps_a_lone_attacker(bool alone, bool none, string after, string taps)
    {
        var game = Start(new Do(none ? "" : "Foe", few: true));
        Play(game, "Strategic Intervention", "{1}{W}");
        var (mine, second, foe) = (Mine(game), Mine(game, name: "Second"), Foe(game));
        if (none) Say(game, "target", "");
        Declare(game, alone ? [mine] : [mine, second]);
        Assert.Equal((after, "2/2", taps), (Is(game, mine), Is(game, second), Turned(game, foe) + (alone ? Turned(game, second) : "U")));
        if (alone) Assert.Equal("Foe", Offer(game));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("{U}")]
    [InlineData("{R}")]
    public void Blistercoil_Weird_untaps_and_grows_for_an_instant_or_sorcery(string cost)
    {
        var game = Start();
        var it = Play(game, "Blistercoil Weird", cost);
        Tire(game, it);
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal(("1/1", "T"), (Is(game, it), Turned(game, it)));
        Spell(game, "{1}");
        Assert.Equal(("2/2", "U"), (Is(game, it), Turned(game, it)));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("3/3", Is(game, it));
        Turn(game, P1);
        Assert.Equal("1/1", Is(game, it));
    }

    [Fact]
    public void Maelstrom_Djinn_turned_face_up_vanishes_after_two_upkeeps()
    {
        var game = Start();
        var it = Way(game, "Maelstrom Djinn", "{3}", "face down");
        Unmask(game, it, "{2}{U}");
        Assert.Equal((2, "5/6 Flying,Vanishing"), (Counters(game, it, "time"), Is(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, Zone.Battlefield), (Counters(game, it, "time"), In(game, it)));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Maelstrom_Djinn_cast_openly_stays()
    {
        var game = Start();
        var it = Play(game, "Maelstrom Djinn", "{7}{U}");
        for (var i = 0; i < 3; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, "5/6 Flying"), (Counters(game, it, "time"), Is(game, it)));
    }

    [Fact]
    public void Filigree_Vector_marks_creatures_and_artifacts_and_proliferates()
    {
        var game = Start(new Do("Mine|Foe|Filigree Vector|Stone"));
        var (mine, other, foe, stone, second) = (Mine(game), Mine(game, name: "Other"), Foe(game), Stone(game), Stone(game, name: "Second"));
        var it = Play(game, "Filigree Vector", "{3}{W}");
        Assert.Equal(("1,0,1,0,0,1", "0,0,0,1,0,1"), (Counted(game, "+1/+1", mine, other, foe, stone, second, it), Counted(game, "charge", mine, other, foe, stone, second, it)));
        Assert.Equal("2/2", Is(game, it));
        Say(game, "proliferate", "Mine|Filigree Vector");
        Dies(game, second);
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Graveyard, "2,0,1,2", 2), (In(game, stone), Counted(game, "+1/+1", mine, other, foe, it), Counters(game, it, "charge")));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}"));
    }

    [Theory]
    [InlineData(true, "3,3", "5/5")]
    [InlineData(false, "0,0", "2/2")]
    public void Evolutionary_Escalation_grows_a_creature_on_each_side(bool foe, string counters, string after)
    {
        var game = Start();
        Play(game, "Evolutionary Escalation", "{1}{G}");
        var (mine, other) = (Mine(game), foe ? Foe(game) : Put(game, Trick(), P1, Zone.Hand));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, mine));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((counters, after), (Counted(game, "+1/+1", mine, other), Is(game, mine)));
    }

    [Fact]
    public void Ich_Tekik_brings_a_Golem_and_grows_when_an_artifact_is_lost()
    {
        var game = Start();
        var it = Play(game, "Ich-Tekik, Salvage Splicer", "{4}{G}");
        Assert.Equal("3/3 Colorless Artifact Creature Golem Phyrexian", Made(game));
        var golem = Tokens(game).Single().Id;
        var (mine, foe) = (Mine(game), Foe(game, type: "Golem"));
        Dies(game, Mine(game));
        game.MoveToZone(Stone(game), Zone.Exile);
        Settle(game);
        game.Discard(P0, Held(game, Thing("Stone", "{2}", "Artifact")));
        Settle(game);
        Assert.Equal("1/1; 3/3", Is(game, it, golem));
        Dies(game, Stone(game, P1));
        Assert.Equal(("2/2; 4/4; 2/2; 2/2", "1,1,0,0"), (Is(game, it, golem, mine, foe), Counted(game, "+1/+1", it, golem, mine, foe)));
        Dies(game, golem);
        Assert.Equal("3/3", Is(game, it));
    }

    [Fact]
    public void Brokers_Ascendancy_grows_creatures_and_planeswalkers_in_your_end_step()
    {
        var game = Start();
        Play(game, "Brokers Ascendancy", "{G}{W}{U}");
        var (mine, foe, walker, theirs) = (Mine(game), Foe(game), Put(game, "Garruk Wildspeaker"), Put(game, "Garruk Wildspeaker", P1));
        var before = Counters(game, walker, "loyalty");
        Go(game, Step.End);
        Assert.Equal(("1,0", "0,0"), (Counted(game, "+1/+1", mine, foe), Counted(game, "+1/+1", walker, theirs)));
        Assert.Equal((before + 1, before, 0), (Counters(game, walker, "loyalty"), Counters(game, theirs, "loyalty"), Counters(game, mine, "loyalty")));
        Turn(game, P1, Step.End);
        Assert.Equal((1, before + 1), (Counters(game, mine), Counters(game, walker, "loyalty")));
    }

    [Fact]
    public void Sparring_Regimen_learns_and_grows_an_attacker()
    {
        var game = Start(new Do("Idle|Second"));
        var idle = Held(game, Trick(name: "Idle"));
        Play(game, "Sparring Regimen", "{2}{W}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, idle), Hand(game)));
        var (mine, second, home) = (Mine(game), Mine(game, name: "Second"), Mine(game, name: "Home"));
        Declare(game, mine, second);
        Assert.Equal(("0,1,0", "TUU", "Mine,Second"), (Counted(game, "+1/+1", mine, second, home), Turned(game, mine, second, home), Offer(game)));
        Strike(game);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Juniper_Order_Ranger_grows_with_each_other_creature_of_yours()
    {
        var game = Start();
        var it = Play(game, "Juniper Order Ranger", "{3}{G}{W}");
        var (fresh, theirs) = (As(game, Bear, "{1}{G}"), Come(game, Bear, P1));
        Assert.Equal("1,1,0", Counted(game, "+1/+1", it, fresh, theirs));
        var second = As(game, Bear, "{1}{G}", settle: false);
        ResolveTop(game);
        Dies(game, it);
        Assert.Equal(1, Counters(game, second));
    }

    [Fact]
    public void Sumala_Sentry_grows_with_a_permanent_turned_face_up()
    {
        var game = Start();
        var it = Play(game, "Sumala Sentry", "{G}{W}");
        var (hidden, other) = (As(game, "Battering Craghorn", "{3}", "face down"), Mine(game));
        Assert.Equal("1/3 Reach; 2/2", Is(game, it, hidden));
        Unmask(game, hidden, "{1}{R}{R}");
        Assert.Equal("1,1,0", Counted(game, "+1/+1", it, hidden, other));
    }

    [Theory]
    [InlineData("Worn|Foe", "TU")]
    [InlineData("Worn", "UU")]
    public void Greatsword_of_Tyr_grows_its_bearer_and_taps_a_defender(string wants, string taps)
    {
        var game = Start(new Do(wants, few: true));
        var it = Play(game, "Greatsword of Tyr", "{1}{W}");
        var (worn, other, foe) = (Mine(game, name: "Worn"), Mine(game), Foe(game));
        if (!wants.Contains("Foe")) Say(game, "tap", "");
        Pay(game, it, "{W}", "equip");
        Assert.Equal(worn, game.State.Object(it).AttachedTo);
        Declare(game, other);
        Assert.Equal(("0,0", "U"), (Counted(game, "+1/+1", worn, other), Turned(game, foe)));
        Turn(game, P0);
        game.Emit(new Untapped(worn));
        Declare(game, worn);
        Assert.Equal(("1,0", taps), (Counted(game, "+1/+1", worn, other), Turned(game, foe) + "U"));
    }

    [Theory]
    [InlineData(2, 2, "Battlefield", "")]
    [InlineData(1, 1, "Graveyard", "1/1 Blue Creature Orb")]
    public void Phantasmal_Sphere_grows_dearer_each_upkeep(int lands, int counters, string zone, string orb)
    {
        var game = Start();
        var it = Play(game, "Phantasmal Sphere", "{1}{U}");
        Assert.Equal("0/1 Flying", Is(game, it));
        if (counters == 1) { Turn(game, P0, Step.Upkeep); Assert.Equal((Zone.Graveyard, orb), (In(game, it), Made(game, P1))); return; }
        ObjectId[] ground = [.. Enumerable.Range(0, lands).Select(_ => Put(game, "Forest"))];
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 1), (Counters(game, it), ground.Count(x => Tapped(game, x))));
        foreach (var land in ground) game.Emit(new Untapped(land));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, counters, 2), (Zones(game, it), Counters(game, it), ground.Count(x => Tapped(game, x))));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(("2/2 Blue Creature Orb", ""), (Made(game, P1), Made(game)));
        Assert.Equal("2/2 Flying", Is(game, Tokens(game, P1).Single().Id));
    }

    [Fact]
    public void Gwenna_pays_for_creatures_and_untaps_for_a_strong_one()
    {
        var game = Start();
        var it = Play(game, "Gwenna, Eyes of Gaea", "{2}{G}");
        Assert.True(For(game, Held(game, Body("Any", cost: "{W}{U}")), ""));
        Assert.False(For(game, Held(game, Body("Three", cost: "{W}{U}{B}")), ""));
        Assert.False(For(game, Held(game, Trick("{G}{G}", "Artifact")), ""));
        As(game, Body("Four", 4, 9, cost: "{G}{G}"), "");
        Assert.Equal(("2/3", "T"), (Is(game, it), Turned(game, it)));
        game.Emit(new Untapped(it));
        As(game, Body("Five", 5, 1, cost: "{G}{U}"), "");
        Assert.Equal(("3/4", "U"), (Is(game, it), Turned(game, it)));
        As(game, Thing("Five", "{1}", "Artifact") with { Power = 5 }, "{1}");
        Assert.Equal("3/4", Is(game, it));
    }

    [Theory]
    [InlineData("Mine|Foe", "0,1")]
    [InlineData("Clean|Foe", "1,1")]
    [InlineData("Mine", "0,0")]
    public void Decimator_Beetle_moves_its_counter_to_a_defender(string wants, string after)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game, 3, 3), Foe(game, 3, 3));
        if (!wants.Contains("Foe")) Say(game, "-1/-1 counter on", "");
        Say(game, "target", "Mine");
        var it = Play(game, "Decimator Beetle", "{3}{B}{G}");
        Assert.Equal(("1,0", "4/5", "Decimator Beetle,Mine"), (Counted(game, "-1/-1", mine, foe), Is(game, it), Offer(game)));
        Of(game).Picks.Clear();
        var clean = Mine(game, name: "Clean");
        if (!wants.Contains("Foe")) Dies(game, foe);
        Declare(game, it);
        Assert.Equal((after, 0), ($"{Counters(game, mine, "-1/-1")},{(wants.Contains("Foe") ? Counters(game, foe, "-1/-1") : 0)}", Counters(game, clean, "-1/-1")));
    }

    [Fact]
    public void Mindbender_Spores_put_a_blocked_creature_to_sleep_for_four_turns()
    {
        var game = Start();
        var it = Play(game, "Mindbender Spores", "{2}{G}");
        Assert.Equal(("0/1 Defender,Flying", ""), (Is(game, it), Declare(game, it)));
        var (foe, other) = (Foe(game, 2, 2, keywords: "Flying"), Foe(game));
        Turn(game, P1);
        Declare(game, foe, other);
        Blocks(game, (it, foe));
        Assert.Equal("4,0", Counted(game, "fungus", foe, other));
        Strike(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        for (var left = 3; left >= 0; left--)
        {
            Turn(game, P0, Step.Untap, Step.Upkeep);
            Turn(game, P1, Step.Untap, Step.Upkeep);
            Assert.Equal(("TU", left), (Turned(game, foe, other), Counters(game, foe, "fungus")));
        }
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal("U", Turned(game, foe));
    }

    [Fact]
    public void The_Watcher_in_the_Water_sleeps_and_makes_Tentacles_in_the_opponents_turn()
    {
        var game = Start();
        var it = Play(game, "The Watcher in the Water", "{3}{U}{U}");
        Assert.Equal(("9/9", "T", 9), (Is(game, it), Turned(game, it), Counters(game, it, "stun")));
        Draws(game, 1);
        Assert.Equal("", Made(game));
        Turn(game, P1);
        Draws(game, 1, P1);
        Assert.Equal("", Made(game));
        Draws(game, 2);
        Assert.Equal("1/1 Blue Creature Tentacle, 1/1 Blue Creature Tentacle", Made(game));
        Turn(game, P0, Step.Untap);
        Assert.Equal(("T", 8), (Turned(game, it), Counters(game, it, "stun")));
    }

    [Fact]
    public void The_Watcher_in_the_Water_wakes_a_Kraken_and_stuns_when_a_Tentacle_dies()
    {
        var game = Start(new Do("Foe"));
        var it = Enter(game, "The Watcher in the Water");
        Assert.Equal(9, Counters(game, it, "stun"));
        var (foe, other) = (Foe(game), Mine(game, name: "Other"));
        Put(game, "Forest", P1);
        Dies(game, other);
        Dies(game, Foe(game, type: "Tentacle"));
        Assert.Equal("9,0", Counted(game, "stun", it, foe));
        Say(game, "stun", "Foe");
        Dies(game, Mine(game, type: "Tentacle"));
        Assert.Equal(("T", "8,1"), (Turned(game, it), Counted(game, "stun", it, foe)));
        Assert.Equal("Foe,The Watcher in the Water", Offer(game));
    }

    [Fact]
    public void Donatello_taps_and_stuns_three_creatures()
    {
        var game = Start();
        var mine = Mine(game);
        ObjectId[] foes = [.. Enumerable.Range(0, 4).Select(x => Foe(game, name: $"F{x}"))];
        var it = Play(game, "Donatello, Rad Scientist", "{5}{U}");
        Assert.Equal(("5/6 Vigilance", "F0,F1,F2,F3", 3), (Is(game, it), Offer(game), foes.Count(x => Tapped(game, x) && Counters(game, x, "stun") == 1)));
        Assert.Equal((1, 0), (foes.Count(x => !Tapped(game, x) && Counters(game, x, "stun") == 0), Counters(game, mine, "stun")));
        Turn(game, P1, Step.Untap);
        Assert.Equal((3, 0), (foes.Count(x => Tapped(game, x)), foes.Sum(x => Counters(game, x, "stun"))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Twisted_Riddlekeeper_stuns_two_permanents_as_it_is_cast(bool emerge)
    {
        var game = Start(new Do("Fodder|Foe|Stone"));
        var (fodder, foe, stone, other) = (Mine(game, name: "Fodder"), Foe(game), Stone(game, P1), Foe(game, name: "Other"));
        if (emerge)
        {
            Assert.False(For(game, Held(game, "Twisted Riddlekeeper"), "{G}{G}{G}{G}{U}", "with emerge"));
            Assert.False(For(game, Held(game, "Twisted Riddlekeeper"), "{3}{U}", "with emerge"));
        }
        else Dies(game, fodder);
        var it = emerge ? As(game, "Twisted Riddlekeeper", "{4}{U}", "with emerge", settle: false) : Play(game, "Twisted Riddlekeeper", "{8}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, Zone.Graveyard, "TTU", "1,1,0"), (In(game, it), In(game, fodder), Turned(game, foe, stone, other), Counted(game, "stun", foe, stone, other)));
        Settle(game);
        Assert.Equal("5/5 Flying", Is(game, it));
    }

    [Theory]
    [InlineData("{5}", false, "T", 1)]
    [InlineData("{4}", false, "U", 0)]
    [InlineData("{5}", true, "U", 0)]
    public void Galvanic_Giant_stuns_a_creature_for_a_costly_spell(string cost, bool theirs, string taps, int stun)
    {
        var game = Start();
        var foe = Foe(game);
        Mine(game);
        Assert.Equal("3/3", Is(game, Play(game, "Galvanic Giant // Storm Reading", "{3}{U}")));
        Spell(game, cost, by: theirs ? P1 : P0);
        Assert.Equal((taps, stun), (Turned(game, foe), Counters(game, foe, "stun")));
        if (stun == 1) Assert.Equal("Foe", Offer(game));
    }

    [Fact]
    public void Storm_Reading_draws_four_discards_two_and_waits_in_exile()
    {
        var game = Start();
        var foe = Foe(game);
        Put(game, "Galvanic Giant // Storm Reading");
        var it = Held(game, "Galvanic Giant // Storm Reading");
        Pool(game, "{5}{U}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative != -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal((Zone.Exile, 2, 2, 36, 1), (In(game, it), Hand(game), Buried(game), Library(game), Counters(game, foe, "stun")));
        As(game, it, "{3}{U}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Battlefield)]
    public void Champions_of_the_Shoal_exile_a_Merfolk_and_stun_whenever_tapped(Zone from)
    {
        var game = Start(new Do("Fish|Foe"));
        var foe = Foe(game);
        var it = Held(game, "Champions of the Shoal");
        Assert.False(For(game, it, "{3}{U}"));
        var fish = Put(game, Body("Fish", type: "Merfolk"), P0, from);
        As(game, it, "{3}{U}");
        Assert.Equal(("4/6", Zone.Exile, "T", 1), (Is(game, it), In(game, fish), Turned(game, foe), Counters(game, foe, "stun")));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(2, Counters(game, foe, "stun"));
        Dies(game, it);
        Assert.Equal(Zone.Hand, In(game, fish));
    }

    [Theory]
    [InlineData("Foe", "T", 1)]
    [InlineData("", "U", 0)]
    public void Petrifying_Meddler_stuns_a_creature_as_it_is_cast(string wants, string taps, int stun)
    {
        var game = Start(new Do(wants, few: true));
        var (foe, stone) = (Foe(game), Stone(game, P1));
        var it = Play(game, "Petrifying Meddler", "{4}{U}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, taps, stun, "Foe"), (In(game, it), Turned(game, foe), Counters(game, foe, "stun"), Offer(game)));
        Settle(game);
        Assert.Equal(("4/5 Colorless Creature Eldrazi", true, "U"), (Looks(game, it), Has(game, it, "Reach"), Turned(game, stone)));
    }

    [Theory]
    [InlineData("Mine|Other", 2)]
    [InlineData("Mine|Foe", 1)]
    [InlineData("Foe", 0)]
    public void Arcee_Acrobatic_Coupe_grows_with_your_creatures_a_spell_aims_at_and_converts(string wants, int counters)
    {
        var game = Start(new Do(wants, few: true));
        var it = Way(game, "Arcee, Sharpshooter // Arcee, Acrobatic Coupe", "{R}{W}", "converted");
        Assert.Equal("2/2 Artifact Creature Vehicle", Looks(game, it).Replace("Red ", "").Replace("White ", ""));
        Mine(game);
        Mine(game, name: "Other");
        Foe(game);
        Play(game, "Coordinated Assault", "{R}");
        Assert.Equal((counters, counters > 0 ? "Robot" : "Vehicle"), (Counters(game, it), string.Join(" ", Now(game, it).Subtypes)));
        Turn(game, P1);
        Assert.Equal(counters > 0, Now(game, it).Types.Contains("Creature"));
    }

    [Theory]
    [InlineData(2, 1, 2)]
    [InlineData(1, 2, 1)]
    public void Arcee_Sharpshooter_shoots_her_counters_at_a_creature_and_converts(int removed, int left, int damage)
    {
        var game = Start(new Do("Foe", number: removed));
        var it = Play(game, "Arcee, Sharpshooter // Arcee, Acrobatic Coupe", "{1}{R}{W}");
        var foe = Foe(game, 5, 5);
        Assert.Equal("2/2 FirstStrike", Is(game, it));
        Assert.False(Offered(game, it, "{1}"));
        Count(game, it, "+1/+1", 3);
        Pay(game, it, "{1}");
        Assert.Equal((left, damage, "Vehicle"), (Counters(game, it), Damage(game, foe), string.Join(" ", Now(game, it).Subtypes)));
    }

    [Theory]
    [InlineData("Lifebane Zombie", "{1}{B}{B}", "3/1 Intimidate", "Green,White", "White")]
    [InlineData("Nimble Larcenist", "{W}{U}{B}", "2/1 Flying", "Artifact,Instant,Sorcery", "Sorcery")]
    public void Lifebane_Zombie_and_Nimble_Larcenist_exile_a_card_from_an_opponents_hand(string name, string cost, string itself, string offered, string taken)
    {
        var game = Start(new Do(taken));
        Creature(game, "Mine");
        foreach (var (card, color) in new[] { ("Green", "{G}"), ("White", "{W}"), ("Black", "{B}") }) Creature(game, card, color, P1);
        foreach (var type in new[] { "Artifact", "Instant", "Sorcery", "Enchantment", "Land" }) Held(game, Thing(type, "{G}", type), P1);
        var it = Play(game, name, cost);
        Assert.Equal((itself, offered, taken, 7), (Is(game, it), Offer(game), ExileOf(game, P1), Hand(game, P1)));
        Assert.Equal(8, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Distinct().Count());
    }

    static ObjectId Creature(Game game, string name, string cost = "{1}{G}", PlayerId? owner = null) => Held(game, Creature(name, cost: cost), owner);

    [Fact]
    public void Lifebane_Zombie_and_Nimble_Larcenist_leave_a_hand_with_nothing_for_them()
    {
        var game = Start();
        Creature(game, "Black", "{B}", P1);
        Play(game, "Lifebane Zombie", "{1}{B}{B}");
        Play(game, "Nimble Larcenist", "{W}{U}{B}");
        Assert.Equal(("Black", ""), (HandOf(game, P1), ExileOf(game, P1)));
    }

    [Theory]
    [InlineData("A|C", "A, ", "A,C", "B,D,E")]
    [InlineData("A|C", "B, ", "B,D,E", "A,C")]
    [InlineData("", "A, ", "A,B,C,D,E", "")]
    [InlineData("", "(no cards)", "", "A,B,C,D,E")]
    public void Sphinx_of_Uthuun_lets_the_opponent_make_two_piles_of_five(string pile, string wanted, string hand, string grave)
    {
        var game = Start(new Do(wanted, says: wanted), new Do(pile, few: true));
        Deck(game, "A:1 B:2 C:3 D:4 E:5 F:6");
        var it = Play(game, "Sphinx of Uthuun", "{5}{U}{U}");
        Assert.Equal(("5/6 Flying", hand, grave, "F"), (Is(game, it), HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData("A:1 Forest B:2 Island C:3", "Island", "A,B,C,Forest", "Island")]
    [InlineData("A:1 D:1 B:2 E:2 C:3", "Island", "A,B,C,D,E", "")]
    public void Cavalier_of_Thorns_keeps_a_land_of_five(string deck, string wants, string grave, string land)
    {
        var game = Start(new Do(wants));
        Deck(game, deck + " F:6");
        var it = Play(game, "Cavalier of Thorns", "{2}{G}{G}{G}");
        Assert.Equal(("5/6 Reach", grave, "F"), (Is(game, it), GraveOf(game), Tops(game, 1)));
        Assert.Equal(land, string.Join(",", game.State.Battlefield.Where(x => x.Id != it).Select(x => x.Card.Name + (x.Tapped ? " tapped" : ""))));
        Assert.Equal(5, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Distinct().Count());
    }

    [Theory]
    [InlineData(true, Zone.Exile, Zone.Library)]
    [InlineData(false, Zone.Graveyard, Zone.Graveyard)]
    public void Cavalier_of_Thorns_dying_brings_another_card_back_to_the_library(bool yes, Zone it, Zone other)
    {
        var game = Start(new Do(yes: yes));
        var cavalier = Put(game, "Cavalier of Thorns");
        Settle(game);
        var card = Grave(game, Trick(name: "Other"));
        foreach (var x in game.P0().Graveyard.Where(x => x != card).ToList()) game.MoveToZone(x, Zone.Exile);
        Dies(game, cavalier);
        Assert.Equal((it, other, "Other"), (In(game, cavalier), In(game, card), Offer(game)));
        if (yes) Assert.Equal("Other", Tops(game, 1));
    }

    [Theory]
    [InlineData("A:1 Ezio D:4 Ship P:3 C:3", "Assassin", "Ship|Ezio", "Ship")]
    [InlineData("A:1 Ezio D:4 Ship P:3 C:3", "Pirate", "Ezio", "Ezio")]
    [InlineData("A:1 Ezio D:4 Ship P:3 C:3", "Elf", "Ezio", "Ship")]
    public void Adewale_takes_an_Assassin_a_Pirate_or_a_Vehicle_of_six(string deck, string type, string wants, string hand)
    {
        var game = Start(new Do(wants));
        Top(game, Body("G"));
        foreach (var card in deck.Split(' ').Reverse())
            Top(game, card == "Ezio" ? Body("Ezio", type: type) : card == "Ship" ? Thing("Ship", "{2}", "Artifact") with { Subtypes = ["Vehicle"] } : Creature(card.Split(':')[0]));
        var it = Play(game, "Adéwalé, Breaker of Chains", "{1}{U}{B}");
        Assert.Equal(("4/1", hand, "G", 46), (Is(game, it), HandOf(game), Tops(game, 1), Library(game)));
        Assert.Equal(hand == "Ship" ? "A,C,D,Ezio,P" : "A,C,D,P,Ship", Bottoms(game, 5));
    }

    [Theory]
    [InlineData("Vehicle", true, true, Zone.Hand)]
    [InlineData("Vehicle", true, false, Zone.Graveyard)]
    [InlineData("Vehicle", false, true, Zone.Graveyard)]
    [InlineData("Robot", true, true, Zone.Graveyard)]
    public void Adewale_returns_when_a_Vehicle_of_yours_hits_a_player(string type, bool mine, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Grave(game, "Adéwalé, Breaker of Chains");
        var ship = Put(game, Body("Ship", type: type) with { Types = ["Artifact", "Creature"] }, mine ? P0 : P1);
        if (!mine) Turn(game, P1);
        Fight(game, [ship]);
        Assert.Equal((zone, 18), (In(game, it), Life(game, mine ? P1 : P0)));
    }

    [Fact]
    public void Enlistment_Officer_recruits_every_Soldier_of_four()
    {
        var game = Start();
        foreach (var (name, type) in new[] { ("E", "Soldier"), ("D", "Bear"), ("C", "Soldier"), ("B", "Human Soldier"), ("A", "Bear") }) Top(game, Body(name, type: type));
        var it = Play(game, "Enlistment Officer", "{3}{W}");
        Assert.Equal(("2/3 FirstStrike", "B,C", "E", "A,D"), (Is(game, it), HandOf(game), Tops(game, 1), Bottoms(game, 2)));
    }

    [Theory]
    [InlineData("Spirit", "Creature", false, true)]
    [InlineData("Arcane", "Instant", false, true)]
    [InlineData("Bear", "Creature", false, false)]
    [InlineData("Arcane", "Instant", true, false)]
    public void Elder_Pine_of_Jukai_finds_lands_for_Spirits_and_Arcane(string type, string card, bool theirs, bool finds)
    {
        var game = Start();
        Deck(game, "Forest A:1 Island Swamp");
        Assert.Equal("2/1", Is(game, Play(game, "Elder Pine of Jukai", "{2}{G}")));
        As(game, Trick("{1}", card) with { Subtypes = [type] }, "{1}", by: theirs ? P1 : P0);
        Assert.Equal((finds ? "Forest,Island" : "", finds ? "Swamp" : "Forest"), (HandOf(game), Tops(game, 1)));
        if (finds) Assert.Equal("A", Bottoms(game, 1));
    }

    [Fact]
    public void Elder_Pine_of_Jukai_shifts_a_small_Spirit_back()
    {
        var game = Start();
        var it = Put(game, "Elder Pine of Jukai");
        var (small, _, _) = (Grave(game, Body("Small", type: "Spirit")), Grave(game, Body("Large", type: "Spirit", cost: "{2}{G}")), Grave(game, Body("Bear")));
        Dies(game, it);
        Assert.Equal((Zone.Hand, "Small"), (In(game, small), Offer(game)));
    }

    [Fact]
    public void Borborygmos_Enraged_gathers_lands_and_throws_them()
    {
        var game = Start(new Do("P1"));
        Deck(game, "Forest A:1 Island Swamp");
        var it = Play(game, "Borborygmos Enraged", "{4}{R}{R}{G}{G}");
        Held(game, Bear);
        Assert.Equal(("7/6 Trample", false), (Is(game, it), Offered(game, it)));
        Hit(game, it, P1, 7, combat: false);
        Assert.Equal("Test Bear", HandOf(game));
        Fight(game, [it]);
        Assert.Equal(("Forest,Island,Test Bear", "A", "Swamp", 6), (HandOf(game), GraveOf(game), Tops(game, 1), Life(game, P1)));
        Pay(game, it, "");
        Pay(game, it, "");
        Assert.Equal((0, "A,Forest,Island", false), (Life(game, P1), GraveOf(game), Offered(game, it)));
    }

    [Fact]
    public void Chromescale_Drake_costs_less_with_artifacts_and_gathers_them()
    {
        var game = Start();
        Deck(game, "Rock:1:Artifact A:1 Golem:2:Artifact+Creature Late:1:Artifact");
        Stone(game);
        Stone(game);
        Stone(game, P1);
        var it = Play(game, "Chromescale Drake", "{4}{U}{U}{U}");
        Assert.Equal(("3/4 Flying", "Golem,Rock", "A", "Late"), (Is(game, it), HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Fact]
    public void Muxus_musters_every_small_Goblin_of_six_and_grows_with_them()
    {
        var game = Start();
        foreach (var card in new[] { Body("Seventh", type: "Goblin"), Trick() with { Subtypes = ["Goblin"] }, Body("Six", type: "Goblin", cost: "{6}"), Body("Five", type: "Goblin", cost: "{5}"), Body("One", type: "Goblin", cost: "{R}"), Body("Bear"), Named("Mountain") }) Top(game, card);
        var it = Play(game, "Muxus, Goblin Grandee", "{4}{R}{R}");
        Assert.Equal(("4/4", "Five,Muxus, Goblin Grandee,One", "Seventh", "Bear,Mountain,Six,Trick"), (Is(game, it), string.Join(",", game.State.Battlefield.Select(x => x.Card.Name).Order()), Tops(game, 1), Bottoms(game, 4)));
        Foe(game, type: "Goblin");
        Declare(game, it);
        Assert.Equal("6/6", Is(game, it));
        Dies(game, game.Find("One").Id);
        Assert.Equal("6/6", Is(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", Is(game, it));
    }

    [Fact]
    public void Brass_Herald_gathers_and_strengthens_a_chosen_type()
    {
        var game = Start(new Do(says: "Elf"));
        foreach (var card in new[] { Body("Fifth", type: "Elf"), Body("Scout", type: "Elf Scout"), Trick() with { Subtypes = ["Elf"] }, Body("Bear"), Body("Elf", type: "Elf") }) Top(game, card);
        var (mine, bear, foe) = (Mine(game, type: "Elf"), Mine(game), Foe(game, type: "Elf"));
        var it = Play(game, "Brass Herald", "{6}");
        Assert.Equal(("2/2; 3/3; 2/2; 3/3", "Elf,Scout", "Fifth", "Bear,Trick"), (Is(game, it, mine, bear, foe), HandOf(game), Tops(game, 1), Bottoms(game, 2)));
        Dies(game, it);
        Assert.Equal("2/2; 2/2", Is(game, mine, foe));
    }

    [Theory]
    [InlineData("A|Forest", "A,Forest", "B,Island,Rune,Rune,Rune")]
    [InlineData("A|B|Forest|Island", "A,B,Forest,Island", "Rune,Rune,Rune")]
    public void Torsten_gathers_creatures_and_lands_of_seven(string wants, string hand, string rest)
    {
        var game = Start(new Do(wants));
        Deck(game, "A:1 Rune:1:Instant Forest Rune:1:Artifact B:2 Island Rune:3:Enchantment H:1");
        var it = Play(game, "Torsten, Founder of Benalia", "{5}{G}{W}");
        Assert.Equal(("7/7", hand, "H", rest), (Is(game, it), HandOf(game), Tops(game, 1), Bottoms(game, rest.Split(',').Length)));
        Assert.Equal("A,B,Forest,Island", string.Join(",", Of(game).Asked.OfType<ChooseTargets>().SelectMany(x => x.Candidates).Select(x => Name(game.State, x)).Distinct().Order()));
        Dies(game, it);
        Assert.Equal(7, Made(game).Split(", ").Count(x => x == "1/1 White Creature Soldier"));
    }

    [Theory]
    [InlineData("Young|Old|P1", 16, "Young,Old")]
    [InlineData("Young|P1", 17, "Young")]
    [InlineData("P1", 18, "")]
    public void Invasion_of_Tarkir_burns_for_the_Dragons_shown(string wants, int life, string shown)
    {
        var game = Start(new Do(wants, few: true));
        foreach (var name in new[] { "Young", "Old" }) Held(game, Body(name, type: "Dragon"));
        Held(game, Body("Bear"));
        var it = Play(game, "Invasion of Tarkir // Defiant Thundermaw", "{1}{R}");
        Assert.Equal((life, 3, shown), (Life(game, P1), Hand(game), string.Join(",", game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Select(x => game.State.Object(x).Card.Name))));
        Assert.DoesNotContain("Invasion of Tarkir", Offer(game, "target"));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Defiant_Thundermaw_makes_each_attacking_Dragon_of_yours_burn()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Invasion of Tarkir // Defiant Thundermaw");
        Settle(game);
        if (Counters(game, it, "defense") == 0) Count(game, it, "defense", 1);
        Count(game, it, "defense", -Counters(game, it, "defense"));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("4/4 Flying,Trample", Is(game, it));
        var (dragon, bear, before) = (Mine(game, type: "Dragon", name: "Young"), Mine(game), Life(game, P1));
        Declare(game, it, dragon, bear);
        Assert.Equal(before - 4, Life(game, P1));
        Assert.Equal([it, dragon], game.Log.OfType<DamageDealt>().TakeLast(2).Select(x => x.Source.Value).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData(3, "Small|Great", "Gishath, Sun's Avatar,Small", "Bear,Raptor Song")]
    [InlineData(4, "Small|Great", "Gishath, Sun's Avatar,Great,Small", "Bear,Raptor Song")]
    [InlineData(4, "", "Gishath, Sun's Avatar", "Bear,Great,Raptor Song,Small")]
    public void Gishath_calls_Dinosaurs_from_as_many_cards_as_the_damage(int damage, string wants, string all, string bottom)
    {
        var game = Start(new Do(wants, few: true));
        foreach (var card in new[] { Body("Fifth", type: "Dinosaur"), Body("Great", type: "Dinosaur", cost: "{9}"), Thing("Raptor Song", "{1}", "Sorcery") with { Subtypes = ["Dinosaur"] }, Body("Bear"), Body("Small", type: "Dinosaur") }) Top(game, card);
        if (wants == "") Say(game, "", "");
        var it = Play(game, "Gishath, Sun's Avatar", "{5}{R}{G}{W}");
        Assert.Equal("7/6 Haste,Trample,Vigilance", Is(game, it));
        Hit(game, it, P1, damage);
        Assert.Equal((all, damage == 3 ? "Great" : "Fifth", bottom), (string.Join(",", game.State.Battlefield.Select(x => x.Card.Name).Order()), Tops(game, 1), Bottoms(game, bottom.Split(',').Length)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(null, 0)]
    public void Smeagol_has_the_Ring_tempt_you_after_a_death_and_steals_a_land(bool? mine, int tempted)
    {
        var game = Start();
        Deck(game, "A:1 B:2 Island C:3", P1);
        if (mine is not null) Dies(game, mine.Value ? Mine(game) : Foe(game));
        var it = Play(game, "Sméagol, Helpful Guide", "{1}{B}{G}");
        Assert.Equal("4/2", Is(game, it));
        Go(game, Step.End);
        Assert.Equal((tempted, tempted == 1 ? "C" : "A", 0), (game.P0().RingTempted, Tops(game, 1, P1), On(game, "Island", P1)));
        if (tempted == 0) return;
        var land = game.State.Battlefield.Single(x => x.Card.Name == "Island");
        Assert.Equal((P0, true, "A,B"), (land.Controller, land.Tapped, string.Join(",", game.P1().Graveyard.Select(x => game.State.Object(x).Card.Name).Where(x => x != "Foe").Order())));
        Turn(game, P1, Step.End);
        Assert.Equal(1, game.P0().RingTempted);
    }

    [Theory]
    [InlineData(2, "2/2", "A,B", "Forest,Rune")]
    [InlineData(0, null, "", "")]
    public void Old_Stickfingers_buries_x_creature_cards_and_counts_them(int x, string size, string grave, string bottom)
    {
        var game = Start(new Do(number: x));
        Deck(game, "Forest A:1 Rune:1:Instant B:2 C:3");
        var it = As(game, "Old Stickfingers", $"{{{x}}}{{B}}{{G}}", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, grave, x == 0 ? "Forest" : "C"), (In(game, it), GraveOf(game), Tops(game, 1)));
        if (x > 0) Assert.Equal(bottom, Bottoms(game, 2));
        Settle(game);
        if (x == 0) { Assert.Equal(Zone.Graveyard, In(game, it)); return; }
        Assert.Equal(size, Is(game, it));
        Grave(game, Bear);
        Grave(game, Bear, P1);
        Assert.Equal("3/3", Is(game, it));
    }

    [Fact]
    public void Artificer_Class_gains_its_levels()
    {
        var game = Start(new Do("Stone"));
        Deck(game, "A:1 B:2 Rock:1:Artifact C:3");
        var it = Play(game, "Artificer Class", "{1}{U}");
        Assert.False(For(game, Held(game, Trick("{2}", "Instant", "Spell")), "{1}"));
        As(game, Thing("First", "{2}", "Artifact"), "{1}");
        Assert.False(For(game, Held(game, Thing("Second", "{2}", "Artifact")), "{1}"));
        Dies(game, game.Find("First").Id);
        foreach (var card in game.P0().Hand) game.MoveToZone(card, Zone.Exile);
        OnlyAsASorcery(game, it, "{1}{U}", "level 2");
        Assert.False(Offered(game, it, "{5}{U}", "level 3"));
        Pay(game, it, "{1}{U}", "level 2");
        Assert.Equal(("Rock", "C", "A,B"), (HandOf(game), Tops(game, 1), Bottoms(game, 2)));
        Stone(game);
        Stone(game, P1, "Theirs");
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        Pay(game, it, "{5}{U}", "level 3");
        Go(game, Step.End);
        Assert.Equal(("Stone", "Stone"), (Tokens(game).Single().Card.Name, Offer(game)));
        Turn(game, P1, Step.End);
        Assert.Single(Tokens(game));
        Turn(game, P0);
        Assert.True(For(game, Held(game, Thing("Third", "{2}", "Artifact")), "{1}"));
    }

    [Fact]
    public void Atla_Palani_lays_an_Egg_that_hatches_a_creature()
    {
        var game = Start();
        Deck(game, "Forest Rune:1:Instant Beast:5 C:3");
        var it = Play(game, "Atla Palani, Nest Tender", "{1}{R}{G}{W}");
        Assert.Equal("2/3", Is(game, it));
        Pay(game, it, "{2}{T}");
        var egg = Tokens(game).Single().Id;
        Assert.Equal(("0/1 Green Creature Egg", "0/1 Defender"), (Looks(game, egg), Is(game, egg)));
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Egg"));
        Assert.Equal("Forest", Tops(game, 1));
        Dies(game, egg);
        Assert.Equal((1, "C", "Forest,Rune"), (On(game, "Beast"), Tops(game, 1), Bottoms(game, 2)));
    }

    [Theory]
    [InlineData(true, "Sword")]
    [InlineData(false, "A")]
    public void Rohirrim_Chargers_exerted_arm_themselves(bool exerts, string bottomless)
    {
        var game = Start(new Do(yes: exerts));
        foreach (var card in new[] { Body("C"), Thing("Sword", "{1}", "Artifact") with { Subtypes = ["Equipment"] }, Named("Forest"), Body("A") }) Top(game, card);
        var it = Play(game, "Rohirrim Chargers", "{2}{R}{W}");
        Assert.Equal("4/4", Is(game, it));
        Declare(game, it);
        Assert.Equal(exerts ? "C" : "A", Tops(game, 1));
        if (exerts)
        {
            Assert.Equal(("A,Forest", it), (Bottoms(game, 2), game.Find(bottomless).AttachedTo.Value));
        }
        Strike(game);
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal(exerts, Tapped(game, it));
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    /// <summary>Has the next d20 come up as said.</summary>
    static void Load(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number)
            game.Rng.Next(1, 21);
    }

    [Theory]
    [InlineData(5, "Two|Three|Four", "Two,Three")]
    [InlineData(20, "Two|Three|Four", "Two,Three,Four")]
    [InlineData(1, "Two|Three|Four", "")]
    public void Ancient_Brass_Dragon_raises_creatures_up_to_what_it_rolls(int roll, string wants, string raised)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Ancient Brass Dragon", "{5}{B}{B}");
        ObjectId[] dead = [Grave(game, Body("Two", cost: "{2}")), Grave(game, Body("Three", cost: "{3}"), P1), Grave(game, Body("Four", cost: "{4}"))];
        Grave(game, Trick());
        Load(game, roll);
        Fight(game, [it]);
        Assert.Equal(("7/6 Flying", 13, roll), (Is(game, it), Life(game, P1), game.LastDice.Single()));
        Assert.Equal(raised, Names(game, dead.Where(x => In(game, x) == Zone.Battlefield)));
        Assert.All(game.State.Battlefield, x => Assert.Equal(P0, x.Controller));
    }

    [Fact]
    public void Ancient_Bronze_Dragon_gives_two_creatures_what_it_rolls()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Ancient Bronze Dragon", "{5}{G}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Load(game, 13);
        Fight(game, [it]);
        Assert.Equal(("7/7 Flying", "0,13,13", 13), (Is(game, it), Counted(game, "+1/+1", it, mine, foe), Life(game, P1)));
    }

    [Fact]
    public void Rewrite_History_plans_as_creatures_are_tapped_and_returns_two_spells()
    {
        var game = Start(new Do("Idle|One|Two"));
        Deck(game, string.Join(" ", Enumerable.Repeat("Idle:1", 5)));
        var it = Play(game, "Rewrite History", "{2}{U}");
        ObjectId[] team = [Mine(game), Mine(game)];
        ObjectId[] cards = [Grave(game, Trick("{1}", "Instant", "One")), Grave(game, Trick("{1}", "Sorcery", "Two")), Grave(game, Trick("{1}", "Artifact", "Three"))];
        Declare(game, team);
        Assert.Equal((1, 0, 4, 1), (Counters(game, it, "plan"), Hand(game), Buried(game), game.Log.OfType<Drew>().Count()));
        game.Tap(Stone(game));
        game.Tap(Foe(game));
        Settle(game);
        Assert.Equal(1, Counters(game, it, "plan"));
        for (var i = 2; i <= 4; i++)
        {
            Assert.Equal((Zone.Battlefield, i - 1), (In(game, it), Counters(game, it, "plan")));
            game.Emit(new Untapped(team[0]));
            game.Tap(team[0]);
            Settle(game);
        }
        Assert.Equal((Zone.Graveyard, "Hand,Hand,Graveyard", "One,Two"), (In(game, it), Zones(game, cards), Offer(game)));
    }

    [Fact]
    public void Villainous_Syndication_plans_with_Villains_and_raises_a_creature()
    {
        var game = Start(new Do("Great"));
        Deck(game, "A:1 B:2 C:3 D:4");
        var it = Play(game, "Villainous Syndication", "{1}{B}");
        Mine(game);
        Assert.False(Offered(game, it));
        var villain = Mine(game, type: "Villain", name: "Villain");
        var great = Grave(game, Body("Great", cost: "{9}"));
        OnlyAsASorcery(game, it, "");
        for (var i = 1; i <= 4; i++)
        {
            game.Emit(new Untapped(villain));
            Pay(game, it, "");
            Assert.Equal(("T", i + 1), (Turned(game, villain), Buried(game)));
            if (i < 4) Assert.Equal((Zone.Battlefield, i, false), (In(game, it), Counters(game, it, "plan"), Offered(game, it)));
        }
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, "A,B,C,D,Great"), (In(game, it), In(game, great), Offer(game)));
    }

    [Fact]
    public void Smoke_Bomb_hides_all_creatures_until_your_upkeep()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, wall) = (Mine(game), Foe(game), Foe(game, name: "Wall"));
        Turn(game, P1);
        var it = Play(game, "Smoke Bomb", "{3}");
        Assert.Equal("2/2 Shroud; 2/2 Shroud", Is(game, mine, foe));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var second = Mine(game, name: "Second");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "2/2", "Mine,Second"), (In(game, it), Is(game, mine), Offer(game)));
        Declare(game, mine, second);
        Assert.Equal("Wall", Blocks(game, (foe, mine), (wall, second)));
        Turn(game, P0);
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
    }

    [Theory]
    [InlineData("P1", "0,7,0")]
    [InlineData("P1|Foe", "0,3,4")]
    public void Death_to_Our_Enemies_plans_with_noncreature_spells_and_deals_seven(string wants, string after)
    {
        var game = Start(new Do(wants, number: 3));
        var it = Play(game, "Death to Our Enemies", "{2}{R}");
        var foe = Foe(game, 9, 9);
        if (!wants.Contains('|')) Say(game, "target", "P1");
        As(game, Bear, "{1}{G}");
        Spell(game, "{1}", by: P1);
        Assert.Equal((0, ""), (Counters(game, it, "plan"), Made(game)));
        for (var i = 1; i <= 4; i++)
        {
            Assert.Equal((Zone.Battlefield, i - 1), (In(game, it), Counters(game, it, "plan")));
            Spell(game, "{1}");
        }
        Assert.Equal((Zone.Graveyard, 4, true), (In(game, it), On(game, "Treasure"), Tokens(game).All(x => x.Tapped)));
        Assert.Equal(after, $"{20 - Life(game)},{20 - Life(game, P1)},{Damage(game, foe)}");
    }

    [Theory]
    [InlineData("Plains", "{W}")]
    [InlineData("Island", "{U}")]
    public void Brokers_Hideout_becomes_a_basic_land_and_a_life(string wants, string color)
    {
        var game = Start(new Do(wants));
        foreach (var name in new[] { "Plains", "Island", "Swamp", "Mountain" }) Top(game, name);
        var it = PlayLand(game, "Brokers Hideout");
        var land = game.State.Battlefield.Single();
        Assert.Equal((Zone.Graveyard, wants, true, 21, 43), (In(game, it), land.Card.Name, land.Tapped, Life(game), Library(game)));
        Assert.Equal("Forest,Island,Plains", string.Join(",", Of(game).Asked.OfType<ChooseTargets>().Last().Candidates.Select(x => Name(game.State, x)).Distinct().Order()));
        Assert.Equal(color, $"{{{TapsFor(game, land.Id)}}}");
    }

    [Theory]
    [InlineData(2, 1, 1)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 0, 0)]
    public void Flourishing_Bloom_Kin_turned_face_up_finds_two_Forests(int left, int ground, int hand)
    {
        var game = Start();
        foreach (var id in game.P0().Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile);
        Top(game, "Island");
        var it = Way(game, "Flourishing Bloom-Kin", "{3}", "face down");
        Assert.Equal("2/2 Ward", Is(game, it));
        ObjectId[] forests = [Put(game, "Forest"), Put(game, "Forest")];
        Put(game, "Forest", P1);
        Assert.Equal("2/2 Ward", Is(game, it));
        Tire(game, forests);
        Unmask(game, it, "{4}{G}");
        Assert.Equal((ground, hand, $"{2 + ground}/{2 + ground}"), (game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Controller == P0) - 2, HandOf(game) == "Forest" ? 1 : Hand(game), Is(game, it)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Forest" && x.Controller == P0), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Flourishing_Bloom_Kin_cast_openly_counts_your_Forests()
    {
        var game = Start();
        Tire(game, Put(game, "Forest"));
        Assert.Equal("1/1", Is(game, Play(game, "Flourishing Bloom-Kin", "{1}{G}")));
    }

    [Theory]
    [InlineData("Black|Green|Blue", "Black,Blue,Green")]
    [InlineData("All|Green|Blue", "All,Blue,Green")]
    public void Lotuslight_Dancers_bury_a_card_of_each_color(string wants, string grave)
    {
        var game = Start(new Do(wants));
        foreach (var (name, cost) in new[] { ("Black", "{B}"), ("Green", "{G}"), ("Blue", "{U}"), ("All", "{B}{G}{U}"), ("Red", "{R}") }) Top(game, Body(name, cost: cost));
        var it = Play(game, "Lotuslight Dancers", "{2}{B}{G}{U}");
        Assert.Equal(("3/6 Lifelink", grave, 42), (Is(game, it), GraveOf(game), Library(game)));
    }

    [Fact]
    public void Merfolk_Trickster_taps_a_creature_and_takes_its_abilities_for_the_turn()
    {
        var game = Start();
        Mine(game);
        var foe = Put(game, "Ancient Bronze Dragon", P1);
        Turn(game, P1);
        var it = Play(game, "Merfolk Trickster", "{U}{U}");
        Assert.Equal(("2/2 Flash", "T", "7/7", "Ancient Bronze Dragon"), (Is(game, it), Turned(game, foe), Is(game, foe), Offer(game)));
        Hit(game, foe, P0, 1);
        Assert.Equal("0", Counted(game, "+1/+1", it));
        Turn(game, P0);
        Assert.Equal("7/7 Flying", Is(game, foe));
    }

    [Fact]
    public void Yosei_dying_ties_down_a_player_for_an_untap_step()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Yosei, the Morning Star", "{4}{W}{W}");
        Assert.Equal("5/5 Flying", Is(game, it));
        var mine = Mine(game);
        ObjectId[] theirs = [.. Enumerable.Range(0, 6).Select(x => x < 3 ? Foe(game, name: $"F{x}") : Put(game, "Plains", P1))];
        Dies(game, it);
        Assert.Equal((5, "U"), (theirs.Count(x => Tapped(game, x)), Turned(game, mine)));
        game.PlayTurn(P1);
        Assert.Equal(5, theirs.Count(x => Tapped(game, x)));
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.Equal(0, theirs.Count(x => Tapped(game, x) && !Now(game, x).Types.Contains("Creature")));
    }

    [Fact]
    public void Natures_Will_turns_the_lands_when_your_creatures_strike_a_player()
    {
        var game = Start();
        Play(game, "Nature's Will", "{2}{G}{G}");
        ObjectId[] all = [Put(game, "Forest"), Stone(game), Put(game, "Plains", P1), Foe(game)];
        ObjectId[] team = [Mine(game), Mine(game)];
        Tire(game, all[0], all[1]);
        Hit(game, team[0], P1, 2, combat: false);
        Assert.Equal("TTUU", Turned(game, all));
        Fight(game, team);
        Assert.Equal(("UTTU", 14), (Turned(game, all), Life(game, P1)));
    }

    [Theory]
    [InlineData("P1", 0, "20:10")]
    [InlineData("P0", -16, "10:20")]
    public void Magister_Sphinx_sets_a_life_total_to_ten(string who, int before, string lives)
    {
        var game = Start(new Do(who));
        if (before != 0) Gain(game, before);
        var it = Play(game, "Magister Sphinx", "{4}{W}{U}{B}");
        Assert.Equal(("5/5 Flying", lives), (Is(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-17)]
    public void The_Endstone_draws_for_lands_and_spells_and_halves_your_life(int before)
    {
        var game = Start();
        Play(game, "The Endstone", "{7}");
        Assert.Equal(0, Hand(game));
        PlayLand(game, "Forest");
        Assert.Equal(1, Hand(game));
        Spell(game, "{1}");
        Spell(game, "{1}", by: P1);
        Come(game, Bear);
        Assert.Equal(2, Hand(game));
        if (before != 0) Gain(game, before);
        Go(game, Step.End);
        Assert.Equal("10:20", Lives(game));
        Gain(game, 5);
        Turn(game, P1, Step.End);
        Assert.Equal("15:20", Lives(game));
    }

    [Fact]
    public void Alabaster_Dragon_is_shuffled_into_its_owners_library()
    {
        var game = Start();
        var it = Play(game, "Alabaster Dragon", "{4}{W}{W}");
        Assert.Equal("4/4 Flying", Is(game, it));
        var stolen = Put(game, "Alabaster Dragon", P1);
        game.Emit(new ControlChanged(stolen, P0));
        Dies(game, it);
        Dies(game, stolen);
        Assert.Equal((Zone.Library, Zone.Library, 41, 41), (In(game, it), In(game, stolen), Library(game), Library(game, P1)));
        Assert.Equal([P0, P1], game.Log.OfType<LibraryShuffled>().TakeLast(2).Select(x => x.Player));
    }

    [Fact]
    public void Stonehorn_Dignitary_keeps_an_opponent_from_one_combat()
    {
        var game = Start();
        Assert.Equal("1/4", Is(game, Play(game, "Stonehorn Dignitary", "{3}{W}")));
        Dies(game, game.Find("Stonehorn Dignitary").Id);
        var (mine, foe) = (Mine(game), Foe(game, 3, 3));
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
        All(game);
        game.PlayTurn(P1);
        Assert.Equal(20, Life(game));
        game.PlayTurn(P1);
        Assert.Equal((17, true), (Life(game), Tapped(game, foe)));
    }

    [Fact]
    public void Blinding_Angel_keeps_who_it_strikes_from_one_combat()
    {
        var game = Start();
        var it = Play(game, "Blinding Angel", "{3}{W}{W}");
        Assert.Equal("2/4 Flying", Is(game, it));
        Foe(game, 3, 3);
        Fight(game, [it]);
        Assert.Equal(18, Life(game, P1));
        All(game);
        game.PlayTurn(P1);
        Assert.Equal(20, Life(game));
        game.PlayTurn(P1);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("stays", "1,1,0")]
    [InlineData("leaves at once", "1,0,1")]
    [InlineData("leaves after the turn was skipped", "0,1,0")]
    public void Wormfang_Manta_costs_a_turn_and_gives_one_back(string how, string turns)
    {
        var game = Start();
        var it = Play(game, "Wormfang Manta", "{5}{U}{U}");
        Assert.Equal("6/1 Flying", Is(game, it));
        if (how.Contains("skipped")) game.TurnsToSkip.Clear();
        if (how != "stays") game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(turns, Order(game, 3));
    }

    [Theory]
    [InlineData("P0", "5/5; 2/2", "UTT")]
    [InlineData("P1", "2/2; 5/5", "TUT")]
    public void Trystans_Command_strengthens_and_untaps_a_players_creatures(string who, string all, string taps)
    {
        var game = CardPlay.Start(new Modes(new Do(who + "|Charm"), "destroy", "target player controls"));
        var (mine, foe, stone, charm) = (Mine(game), Foe(game), Stone(game), Charm(game, P1));
        Tire(game, mine, foe, stone);
        As(game, "Trystan's Command", "{4}{B}{G}");
        Assert.Equal((all, taps, Zone.Graveyard), (Is(game, mine, foe), Turned(game, mine, foe, stone), In(game, charm)));
    }

    [Fact]
    public void Conflux_finds_five_cards_though_one_is_every_color()
    {
        var game = Start(new Do("All|White|Blue|Black|Red|Green"));
        foreach (var (name, cost) in new[] { ("White", "{W}"), ("Blue", "{U}"), ("Black", "{B}"), ("Red", "{R}"), ("Green", "{G}"), ("All", "{W}{U}{B}{R}{G}"), ("None", "{1}") }) Top(game, Body(name, cost: cost));
        As(game, "Conflux", "{3}{W}{U}{B}{R}{G}");
        Assert.Equal("All,Black,Blue,Green,Red", HandOf(game));
    }

    [Theory]
    [InlineData(3, "Graveyard,Battlefield,Graveyard")]
    [InlineData(6, "Graveyard,Graveyard,Graveyard")]
    public void Rampaging_Yao_Guai_destroys_no_more_than_x_together(int x, string zones)
    {
        var game = Start(new Do("Two|Three|One", number: x));
        ObjectId[] things = [Put(game, Thing("Two", "{2}", "Artifact"), P1), Put(game, Thing("Three", "{3}", "Enchantment"), P1), Put(game, Thing("One", "{1}", "Artifact"), P1)];
        Cast(game, "Rampaging Yao Guai");
        Assert.Equal(zones, Zones(game, things));
    }
}
