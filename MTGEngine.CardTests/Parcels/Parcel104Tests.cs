using System.Text.RegularExpressions;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 104: {T} abilities with a tail, conditions of time and place, additional and alternative costs, and the chapters of Sagas.</summary>
public sealed class Parcel104Tests : CardPlay
{
    const int FaceDownCast = -3, SuspendCast = -5, ForetellExile = -6, Foretold = -7, Escape = -16, BackFace = -26;

    /// <summary>Answers as its <see cref="Do"/> does, names the card <see cref="Names"/>, and keeps what was asked.</summary>
    sealed class Mind(Do first) : IDecisionMaker
    {
        public Do Rest { get; set; } = first;

        public string Names { get; set; }

        /// <summary>A card cast in this step, the first time it may be.</summary>
        public (Step Step, ObjectId Card)? Casts { get; set; }

        public readonly List<Decision> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAction action && Casts is { } casts && state.Step == casts.Step && action.Options.FindIndex(x => x is CastSpell cast && cast.Card == casts.Card) is >= 0 and var at)
                return DecisionResponse.Choose(at);
            return decision is ChooseOne { AnyName: not null } && Names is not null ? new DecisionResponse(Text: Names) : Rest.Decide(state, decision);
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Open(Do me = null, Do them = null)
    {
        Mind[] minds = [new(me ?? new Do()), new(them ?? new Do())];
        var game = Start(minds[0], minds[1]);
        game.CardNamed = Named;
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    static void Tell(Game game, Do answers, PlayerId? who = null)
    {
        Of(game, who).Rest = answers;
        _agents.AddOrUpdate(game, [Of(game).Rest, Of(game, P1).Rest]);
    }

    static void Tell(Game game, string wants, PlayerId? who = null) => Tell(game, new Do(wants), who);

    static string NameOf(Game game, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? game.State.Object(x.Object.Value)?.Card.Name.Split(" // ")[0] : "?";

    /// <summary>The names offered by the last choice of objects or players.</summary>
    static string Offer(Game game, PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault() is { } asked ? string.Join(",", asked.Candidates.Select(x => NameOf(game, x)).Order()) : null;

    /// <summary>"Foe 3/3 Zombie white {3}" (a green 2/2 Bear unless said), "Rock is Artifact {2}", or a card of the corpus.</summary>
    static CardDefinition Card(string name)
    {
        if (Regex.Match(name, @"^(\S+) is ([\w-]+)(?: (\{\S+))?$") is { Success: true } thing)
            return Thing(thing.Groups[1].Value, thing.Groups[3].Success ? thing.Groups[3].Value : "{2}", thing.Groups[2].Value.Split('-'));
        if (Regex.Match(name, @"^(\S+) (\d+)/(\d+)(?: ([A-Z][\w-]+))?(?: (white|blue|black|red|green|gold|colorless))?(?: (\{\S+))?$") is not { Success: true } made)
            return Named(name);
        var cost = made.Groups[6].Success ? made.Groups[6].Value : made.Groups[5].Value switch { "white" => "{1}{W}", "blue" => "{1}{U}", "black" => "{1}{B}", "red" => "{1}{R}", "gold" => "{R}{G}", "colorless" => "{2}", _ => "{1}{G}" };
        return Cards.Vanilla(made.Groups[1].Value, cost, int.Parse(made.Groups[2].Value), int.Parse(made.Groups[3].Value), made.Groups[4].Success ? made.Groups[4].Value.Split('-') : ["Bear"]);
    }

    /// <summary>
    /// Puts down what is listed, in this order: "2 tapped Forest, their Foe 2/2, grave Shock, their hand Forest, exiled Opt, top Shock, outside Opt, legendary Hero 1/1,
    /// token Runt 1/1, their casts Shock" (left on the stack); a comma in a name is written ";".
    /// </summary>
    static ObjectId[] Lay(Game game, string board)
    {
        List<ObjectId> all = [];
        foreach (var item in board.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(x => x.Replace(';', ',')))
        {
            var (who, zone, times, tapped, casts, top, legendary, token, rest) = (P0, Zone.Battlefield, 1, false, false, false, false, false, item);
            while (true)
            {
                var word = rest.Split(' ')[0];
                if (int.TryParse(word, out var number)) times = number;
                else if (word == "their") who = P1;
                else if (word == "grave") zone = Zone.Graveyard;
                else if (word == "exiled") zone = Zone.Exile;
                else if (word == "hand") zone = Zone.Hand;
                else if (word == "outside") zone = Zone.Outside;
                else if (word == "top") top = true;
                else if (word == "tapped") tapped = true;
                else if (word == "casts") casts = true;
                else if (word == "legendary") legendary = true;
                else if (word == "token") token = true;
                else break;
                rest = rest[(word.Length + 1)..];
            }
            var card = Card(rest);
            if (legendary) card = card with { Supertypes = ["Legendary"] };
            if (token) card = card with { IsToken = true };
            for (var i = 0; i < times; i++)
            {
                if (casts) { all.Add(Cast(game, card, who, settle: false)); continue; }
                if (top) { all.Add(Top(game, card, who)); continue; }
                var it = new ObjectId(game.State.NextObjectId);
                if (zone == Zone.Outside)
                    game.Emit(new ObjectCreated(new GameObject(it = new ObjectId(5_000_000 + all.Count), card, who, who, zone)));
                else
                    it = Put(game, card, who, zone);
                if (tapped) game.Emit(new Tapped(it));
                all.Add(it);
            }
        }
        if (game.State.Stack.Count == 0) Settle(game);
        return [.. all];
    }

    static ObjectId Id(Game game, string name) => game.State.All.Concat(game.State.Outside?.Values ?? []).Where(x => x.Card.Name.Split(" // ")[0] == name || x.OriginalCard?.Name == name).OrderBy(x => x.Zone == Zone.Library).Select(x => (ObjectId?)x.Id).FirstOrDefault() ?? throw new InvalidOperationException($"no {name}");

    /// <summary>What <paramref name="item"/> says, as it is: "Foe grave", "Foe 3/3", "Foe x2" (+1/+1 counters), "Foe time=2", "Foe damage=1", "Foe +Flying", "Foe tapped", "Foe theirs", "life 23", "their hand 2".</summary>
    static string AsItIs(Game game, string item)
    {
        var at = item.LastIndexOf(' ');
        var (name, what) = (item[..at], item[(at + 1)..]);
        var who = name.StartsWith("their ") ? P1 : P0;
        switch (name.Replace("their ", ""))
        {
            case "life": return $"{name} {Life(game, who)}";
            case "hand": return $"{name} {Hand(game, who)}";
            case "library": return $"{name} {Library(game, who)}";
            case "graveyard": return $"{name} {game.State.Player(who).Graveyard.Count}";
            case "tokens": return $"{name} {Tokens(game, who).Count}";
        }
        var id = Id(game, name);
        var it = game.State.Object(id);
        return name + " " + (what switch
        {
            _ when Regex.IsMatch(what, @"^-?\d+/-?\d+$") => PT(game, id),
            _ when Regex.IsMatch(what, @"^x\d+$") => $"x{Counters(game, id)}",
            _ when what.StartsWith("damage=") => $"damage={it.Damage}",
            _ when what.Contains('=') => $"{what.Split('=')[0]}={Counters(game, id, what.Split('=')[0])}",
            _ when what[0] is '+' or '-' => (Has(game, id, what[1..]) ? "+" : "-") + what[1..],
            "tapped" or "untapped" => it.Tapped ? "tapped" : "untapped",
            "mine" or "theirs" => it.Controller == P0 ? "mine" : "theirs",
            "top" or "bottom" => game.State.Player(it.Owner).Library is var cards && it.Zone != Zone.Library ? it.Zone.ToString() : cards[0] == id ? "top" : cards[^1] == id ? "bottom" : "within",
            _ => it.Zone switch { Zone.Graveyard => "grave", Zone.Battlefield => "field", var zone => zone.ToString().ToLowerInvariant() },
        });
    }

    static void Shows(Game game, string after)
    {
        var said = after.Split(", ", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(string.Join(", ", said), string.Join(", ", said.Select(x => AsItIs(game, x.Replace(';', ',')).Replace(',', ';'))));
    }

    static LegalAction Way(Game game, ObjectId card, PlayerId? by = null, int? way = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).FirstOrDefault(x => x is CastSpell cast && cast.Card == card && (way is null ? cast.Alternative is not BackFace and not ForetellExile : cast.Alternative == way) || way is null && x is PlayLand land && land.Card == card);
    }

    /// <summary>Whether a card can be cast or played, from wherever it is, with just this mana.</summary>
    static bool MayPlay(Game game, ObjectId card, string mana, PlayerId? by = null, int? way = null)
    {
        Pool(game, mana, by);
        return Way(game, card, by, way) is not null;
    }

    /// <summary>Casts or plays a card from where it is for this mana (or what is in the pool), all of which it takes.</summary>
    static ObjectId PlayFrom(Game game, ObjectId card, string mana = null, PlayerId? by = null, bool settle = true, int? way = null)
    {
        if (mana is not null)
            Pool(game, mana, by);
        var action = Way(game, card, by, way);
        Assert.True(action is not null, "can't be played");
        game.Take(action, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    /// <summary>Casts a card from the hand for exactly this mana, all of which it takes.</summary>
    static ObjectId Buy(Game game, string name, string mana, PlayerId? by = null, bool settle = true, int? way = null)
    {
        var id = PlayFrom(game, Put(game, Card(name), by ?? P0, Zone.Hand), mana, by, settle, way);
        if (settle)
            game.Emit(new SummoningSicknessCleared(by ?? P0));
        return id;
    }

    static string InPool(Game game, PlayerId? of = null)
    {
        var (pool, kept) = (game.State.Player(of ?? P0).Pool, game.State.Player(of ?? P0).RestrictedList);
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x) + kept.Where(k => k.Color == x).Sum(k => k.Amount))))) + new string('C', pool.Colorless + kept.Where(k => k.Color is null).Sum(k => k.Amount));
    }

    /// <summary>Taps an untapped permanent for mana of this color ("C" for colorless), which uses no stack, and says what is in the emptied pool after it.</summary>
    static string Taps(Game game, ObjectId id, string color)
    {
        var who = game.State.Object(id).Controller;
        game.Emit(new Untapped(id));
        Pool(game, "", who);
        game.TapsForManaByHand = [who];
        game.Emit(new PriorityGiven(who));
        var action = game.LegalActions(who).OfType<TapForMana>().FirstOrDefault(x => x.Source == id && (x.Color is { } c ? ManaCost.Symbol(c) : "C") == color);
        if (action is not null)
            game.Take(action, who);
        game.TapsForManaByHand = [];
        if (action is null && color != "C" && Abilities(game, id, who).FirstOrDefault(x => Regex.IsMatch(x.Text, "add .*color", RegexOptions.IgnoreCase)) is { } ability)
        {
            var before = Of(game, who).Rest;
            Tell(game, new Do(says: Colors.OfSymbol(color).ToString()), who);
            game.Take(ability, who);
            Tell(game, before, who);
        }
        Assert.Empty(game.State.Stack);
        return Tapped(game, id) ? InPool(game, who) : "no";
    }

    /// <summary>A player's next turn, its untap step carried out.</summary>
    static void Turn(Game game, PlayerId player)
    {
        Next(game, player, Step.Cleanup);
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))]));
        Combat(game, Step.Untap, []);
        Begin(game, Step.Upkeep, player);
        Begin(game, Step.Main1, player);
    }

    /// <summary>The other player's turn goes by, and then the Saga's controller's turn begins with the lore counter the engine adds.</summary>
    static void Page(Game game)
    {
        Next(game, P1);
        Next(game, P0, Step.Upkeep);
        Combat(game, Step.Main1, []);
    }

    /// <summary>The same with the main phase still going on: mana a chapter adds is there.</summary>
    static void Lore(Game game, ObjectId saga)
    {
        Next(game, P1);
        Next(game, P0);
        Count(game, saga, "lore", 1);
    }

    /// <summary>A Saga whose third chapter has turned it over.</summary>
    static ObjectId Told(Game game, string name)
    {
        var it = Enter(game, name);
        Page(game);
        Page(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return it;
    }

    /// <summary>The names of what attacks once these are asked to, the combat still going on.</summary>
    static string Attacks(Game game, params ObjectId[] asked)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, asked);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());
    }

    /// <summary>The blocks of these that are legal, "Ox>Elk", the combat still going on.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] asked)
    {
        Combat(game, Step.DeclareBlockers, [], asked);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => $"{x.Card.Name}>{game.State.Object(x.Blocking.Value).Card.Name}").Order());
    }

    static void EndOfCombat(Game game) => game.Emit(new CombatEnded());

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => NameOf(game, TargetRef.Of(x))).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => NameOf(game, TargetRef.Of(x))).Order());

    /// <summary>Uses a loyalty ability by its label ("[+1]"), once its loyalty is <paramref name="with"/>.</summary>
    static void Loyal(Game game, ObjectId walker, string label, int with = 0)
    {
        if (with > 0) Count(game, walker, "loyalty", with - Counters(game, walker, "loyalty"));
        var before = Counters(game, walker, "loyalty");
        game.Take(Abilities(game, walker).First(x => x.Text.StartsWith(label)), P0);
        if (In(game, walker) == Zone.Battlefield)
            Assert.Equal(before + int.Parse(label.Trim('[', ']')), Counters(game, walker, "loyalty"));
        Settle(game);
    }

    // ---- "{T}:" and what comes with it ------------------------------------------------------------------------------

    [Fact]
    public void Nyx_Lotus_enters_tapped_and_gives_as_much_as_the_devotion()
    {
        var game = Open();
        Lay(game, "Mine 2/2 {1}{G}{G}, Both 1/1 {G/W}, their Foe 2/2 {G}{G}{G}{U}");
        var it = Play(game, "Nyx Lotus", "{4}");
        Assert.True(Tapped(game, it));
        Assert.Equal(("GGG", "W"), (Taps(game, it, "G"), Taps(game, it, "W")));
        Assert.Contains(Taps(game, it, "U"), new[] { "", "no" });
    }

    [Fact]
    public void Altar_of_the_Pantheon_adds_to_the_devotion_of_Nyx_Lotus()
    {
        var game = Open();
        var (_, lotus) = (Play(game, "Altar of the Pantheon", "{3}"), Put(game, "Nyx Lotus"));
        Lay(game, "Mine 2/2 {G}");
        Assert.Equal(("GG", "U"), (Taps(game, lotus, "G"), Taps(game, lotus, "U")));
    }

    [Theory]
    [InlineData("Ape 1/1 {R}{R}{G}", false)]
    [InlineData("Ape 1/1 {R}{R}{G}{G}", true)]
    public void Altar_of_the_Pantheon_adds_one_to_the_devotion_to_two_colors(string ape, bool creature)
    {
        var game = Open();
        Lay(game, ape + ", Klothys; God of Destiny");
        Assert.DoesNotContain("Creature", Now(game, Id(game, "Klothys, God of Destiny")).Types);
        Put(game, "Altar of the Pantheon");
        Assert.Equal(creature, Now(game, Id(game, "Klothys, God of Destiny")).Types.Contains("Creature"));
    }

    [Theory]
    [InlineData("Thassa; God of the Sea, Sanctum of Stone Fangs", 21)]
    [InlineData("Half 1/1 Demigod", 21)]
    [InlineData("Sanctum of Stone Fangs", 21)]
    [InlineData("legendary Hero 1/1, Charm is Enchantment", 20)]
    [InlineData("their Thassa; God of the Sea, their Half 1/1 Demigod", 20)]
    public void Altar_of_the_Pantheon_gives_life_with_a_God_a_Demigod_or_a_legendary_enchantment(string board, int life)
    {
        var game = Open();
        Lay(game, board);
        var it = Put(game, "Altar of the Pantheon");
        Assert.Equal(("R", life), (Taps(game, it, "R"), Life(game)));
    }

    [Theory]
    [InlineData(true, false, "theirs")]
    [InlineData(false, false, "mine")]
    [InlineData(true, true, "theirs")]
    public void Rainbow_Vale_goes_to_the_opponent_of_who_tapped_it(bool taps, bool taken, string whose)
    {
        var game = Open();
        var it = PlayLand(game, "Rainbow Vale");
        if (taps)
            Assert.Equal("U", Taps(game, it, "U"));
        if (taken)
            game.Emit(new ControlChanged(it, P1));
        else
            Shows(game, "Rainbow Vale mine");
        Begin(game, Step.End);
        Shows(game, $"Rainbow Vale {whose}, Rainbow Vale {(taps ? "tapped" : "untapped")}");
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Shows(game, $"Rainbow Vale {whose}");
    }

    [Fact]
    public void Second_City_pays_for_the_second_spell_alone_and_makes_a_pizza()
    {
        var game = Open();
        var it = PlayLand(game, "Second City");
        ObjectId[] held = Lay(game, "hand A 1/1 {G}, hand B 1/1 {G}, hand C 1/1 {G}, hand Rock is Artifact {1}");
        Assert.Equal("C", Taps(game, it, "C"));
        game.Emit(new Untapped(it));
        Assert.Equal((true, false), (MayPlay(game, held[3], ""), MayPlay(game, held[0], "")));
        Buy(game, "Theirs is Instant {1}", "{1}", P1);
        Assert.False(MayPlay(game, held[0], ""));
        game.Emit(new Tapped(it));
        PlayFrom(game, held[0], "{G}");
        Assert.Empty(Tokens(game));
        game.Emit(new Untapped(it));
        PlayFrom(game, held[1], "");
        Assert.True(Tapped(game, it));
        var pizza = Assert.Single(Tokens(game));
        Assert.Equal(("Deep Dish Pizza", "Colorless Artifact Food"), (pizza.Card.Name, Looks(game, pizza.Id)));
        game.Emit(new Untapped(it));
        Assert.Equal((true, false), (MayPlay(game, held[3], ""), MayPlay(game, held[2], "")));
        Next(game, P1);
        PlayFrom(game, Lay(game, "hand First is Instant {1}")[0], "{1}");
        PlayFrom(game, Lay(game, "hand Second is Instant {W}")[0], "");
        Assert.Equal(2, Tokens(game).Count);
        Next(game, P0);
        Pay(game, pizza.Id, "{3}{T}");
        Shows(game, "life 23, hand 3, tokens 1");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Primal_Amulet_makes_spells_cheaper_and_turns_with_the_fourth(bool yes)
    {
        var game = Open(new Do(yes: yes));
        var it = Play(game, "Primal Amulet // Primal Wellspring", "{4}");
        var ape = Lay(game, "hand Ape 1/1 {2}")[0];
        Assert.False(MayPlay(game, ape, "{1}"));
        PlayFrom(game, ape, "{2}");
        foreach (var type in new[] { "Instant", "Sorcery", "Instant" })
            Buy(game, $"Zap is {type} {{2}}", "{1}");
        Buy(game, "Theirs is Instant {1}", "{1}", P1);
        Assert.Equal((3, "Colorless Artifact"), (Counters(game, it, "charge"), Looks(game, it)));
        Buy(game, "Zap is Sorcery {2}", "{1}");
        Assert.Equal(yes ? (0, "Colorless Land") : (4, "Colorless Artifact"), (Counters(game, it, "charge"), Looks(game, it)));
    }

    [Theory]
    [InlineData("Shock", "R", 18, "grave")]
    [InlineData("Ape 1/1 {R}", "R", 20, "field")]
    public void Primal_Wellspring_copies_the_instant_or_sorcery_its_mana_pays_for(string spell, string color, int life, string foe)
    {
        var game = Open(new Do("P1"));
        Lay(game, "their Foe 2/2");
        var it = Put(game, "Primal Amulet // Primal Wellspring");
        Count(game, it, "charge", 3);
        Buy(game, "Zap is Instant {1}", "");
        Assert.Equal((color, "no"), (Taps(game, it, color), Taps(game, it, "C")));
        Taps(game, it, color);
        var card = PlayFrom(game, Lay(game, "hand " + spell)[0], settle: false);
        Tell(game, "Foe");
        Settle(game);
        Shows(game, $"their life {life}, Foe {foe}, tokens 0");
        Buy(game, "Shock", "{R}");
        Assert.Equal(1, game.Log.OfType<SpellCopied>().Count() + (spell == "Shock" ? 0 : 1));
    }

    [Fact]
    public void Exploding_Barrel_gathers_pressure_and_explodes_for_less()
    {
        var game = Open(new Do("Foe"));
        Lay(game, "their Foe 2/20");
        var it = Play(game, "Exploding Barrel", "{3}");
        Assert.Equal(("U", "G"), (Taps(game, it, "U"), Taps(game, it, "G")));
        Assert.Equal(2, Counters(game, it, "pressure"));
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{6}", "20 damage");
        Pay(game, it, "{6}{T}", "20 damage");
        Shows(game, "Foe grave, Exploding Barrel grave");
    }

    [Theory]
    [InlineData("gains", true)]
    [InlineData("loses", false)]
    public void Amoeboid_Changeling_gives_or_takes_all_creature_types(string text, bool all)
    {
        var game = Open(new Do("Foe"));
        var foe = Lay(game, all ? "their Foe 2/2" : "their Foe 2/2 Goblin")[0];
        var it = Play(game, "Amoeboid Changeling", "{1}{U}");
        Assert.True(Has(game, it, "Changeling"));
        Put(game, "Goblin King", P1);
        Shows(game, all ? "Foe 2/2, Amoeboid Changeling 2/2" : "Foe 3/3");
        Pay(game, it, "{T}", text);
        Assert.Equal((all ? "3/3" : "2/2", all), (PT(game, foe), Has(game, foe, "Changeling")));
        Assert.Equal(all, Now(game, foe).Subtypes.Contains(all ? "Bear" : "Goblin"));
        Next(game, P1);
        Assert.Equal((all ? "2/2 Green Creature Bear" : "3/3 Green Creature Goblin", false), (Looks(game, foe), Has(game, foe, "Changeling")));
    }

    [Theory]
    [InlineData("their Foe 2/2, their Other 1/1", "grave")]
    [InlineData("their Foe 2/2 black, Mine 1/1, Third 1/1, their Other 1/1", "field")]
    [InlineData("their Foe 2/2 black, Mine 1/1, their Other 1/1", "grave")]
    [InlineData("their Foe 2/2 colorless, their Rock is Artifact, Stone is Artifact", "field")]
    [InlineData("their Foe 2/2 gold, Mine 1/1, their Vine is Enchantment {G}", "grave")]
    [InlineData("their Foe 2/2 black, their Vine is Enchantment {G}, Ivy is Enchantment {G}, Hedge is Enchantment {G}", "field")]
    public void Tsabos_Assassin_kills_what_has_the_most_common_color(string board, string after)
    {
        var game = Open(new Do("Foe"));
        Lay(game, board);
        Pay(game, Play(game, "Tsabo's Assassin", "{2}{B}{B}"), "{T}");
        Shows(game, "Foe " + after);
    }

    [Theory]
    [InlineData("Tsabo's Assassin")]
    [InlineData("Avatar of Woe")]
    public void Tsabos_Assassin_and_Avatar_of_Woe_let_nothing_regenerate(string name)
    {
        var game = Open(new Do("Cudgel Troll"));
        Lay(game, "their Cudgel Troll, Ape 1/1, Bee 1/1");
        var it = Put(game, name);
        Use(game, Id(game, "Cudgel Troll"), "regenerate", P1);
        Pay(game, it, "{T}");
        Shows(game, "Cudgel Troll grave");
    }

    [Theory]
    [InlineData(6, 4, "{B}{B}")]
    [InlineData(5, 4, "{6}{B}{B}")]
    public void Avatar_of_Woe_costs_less_with_ten_creature_cards_in_graveyards(int mine, int theirs, string mana)
    {
        var game = Open(new Do("Foe"));
        Lay(game, $"{mine} grave Ape 1/1, {theirs} their grave Bee 1/1, 5 grave Opt, their Foe 2/2 black");
        var it = Play(game, "Avatar of Woe", mana);
        Assert.Equal(("6/5", true), (PT(game, it), Has(game, it, "Fear")));
        Pay(game, it, "{T}");
        Shows(game, "Foe grave");
    }

    [Fact]
    public void Oracle_en_Vec_has_the_opponent_choose_who_will_attack()
    {
        var game = Open(them: new Do("Foe|Sick"));
        ObjectId[] theirs = Lay(game, "their Foe 1/1, their Sick 1/1, their Other 1/1");
        var it = Play(game, "Oracle en-Vec", "{1}{W}");
        Pay(game, it, "{T}");
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        game.Emit(new Tapped(theirs[1]));
        Assert.Equal("Foe", Attacks(game, theirs[2]));
        EndOfCombat(game);
        Begin(game, Step.End, P1);
        Shows(game, "Foe field, Sick grave, Other field");
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("Other", Attacks(game, theirs[2]));
        Begin(game, Step.End, P1);
        Shows(game, "Foe field");
    }

    [Theory]
    [InlineData("P1", "Shock", "hand")]
    [InlineData("P1", "Opt", "grave")]
    [InlineData("P0", "Shock", "hand")]
    public void Petra_Sphinx_has_a_player_name_the_top_card(string who, string named, string zone)
    {
        var game = Open(new Do(who));
        var player = who == "P0" ? P0 : P1;
        Lay(game, who == "P0" ? "top Shock" : "their top Shock");
        Of(game, player).Names = named;
        Pay(game, Play(game, "Petra Sphinx", "{2}{W}{W}{W}"), "{T}");
        Shows(game, $"Shock {zone}, library 40, their library 40");
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(Id(game, "Shock")));
    }

    [Theory]
    [InlineData(true, -1)]
    [InlineData(false, 1)]
    public void Portent_Tracker_untaps_a_land_and_counts_on_a_battle(bool mine, int by)
    {
        var game = Open();
        var forest = Lay(game, "tapped Forest")[0];
        var it = Play(game, "Portent Tracker", "{1}{G}");
        Pay(game, it, "{T}", "untap");
        Assert.False(Tapped(game, forest));
        game.Emit(new Tapped(forest));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "", "battle"));
        var battle = Enter(game, "Invasion of Zendikar // Awakened Skyclave", mine ? P0 : P1);
        var before = Counters(game, battle, "defense");
        Assert.Equal(3, before);
        OnlyAsASorcery(game, it, "", "battle");
        Pay(game, it, "{T}", "battle");
        Assert.Equal(by, Counters(game, battle, "defense") - before);
    }

    [Fact]
    public void Emry_Lurker_of_the_Loch_mills_and_lets_an_artifact_be_cast_this_turn()
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "2 Rock is Artifact, grave Gear is Artifact {3}, grave Wheel is Artifact {1}, grave Opt, grave Darksteel Citadel");
        var it = Play(game, "Emry, Lurker of the Loch", "{U}");
        Shows(game, "library 36, graveyard 8");
        Tell(game, "Gear");
        Pay(game, it, "{T}");
        Assert.Equal("Darksteel Citadel,Gear,Wheel", Offer(game));
        Assert.Equal((false, true, false), (MayPlay(game, laid[2], "{2}"), MayPlay(game, laid[2], "{3}"), MayPlay(game, laid[3], "{1}")));
        PlayFrom(game, laid[2], "{3}");
        Dies(game, laid[2]);
        Assert.False(MayPlay(game, laid[2], "{3}"));
        game.Emit(new Untapped(it));
        Tell(game, "Darksteel Citadel");
        Pay(game, it, "{T}");
        Assert.False(MayPlay(game, laid[5], ""));
        game.Emit(new Untapped(it));
        Tell(game, "Wheel");
        Pay(game, it, "{T}");
        Assert.True(MayPlay(game, laid[3], "{1}"));
        Next(game, P1);
        Next(game, P0);
        Assert.False(MayPlay(game, laid[3], "{1}"));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Jace_Vryns_Prodigy_loots_and_turns_with_five_cards_in_the_graveyard(int grave, bool turns)
    {
        var game = Open(new Do("Junk"));
        Lay(game, $"{grave} grave Opt, hand Junk is Instant, 9 their grave Opt");
        var it = Play(game, "Jace, Vryn's Prodigy // Jace, Telepath Unbound", "{1}{U}");
        Pay(game, it, "{T}");
        Assert.Equal(("Forest", grave + 1, 39), (HandOf(game), game.P0().Graveyard.Count, Library(game)));
        var jace = Id(game, turns ? "Jace, Telepath Unbound" : "Jace, Vryn's Prodigy");
        Assert.Equal(turns ? ("Blue Planeswalker Jace", 5) : ("0/2 Blue Creature Human Wizard", 0), (Looks(game, jace), Counters(game, jace, "loyalty")));
    }

    static ObjectId Telepath(Game game)
    {
        Lay(game, "5 grave Forest");
        var it = Put(game, "Jace, Vryn's Prodigy // Jace, Telepath Unbound");
        Use(game, it);
        Shows(game, "hand 0");
        Pool(game, "");
        return Id(game, "Jace, Telepath Unbound");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jace_Telepath_Unbound_recasts_a_spell_this_turn_and_exiles_it(bool countered)
    {
        var game = Open(new Do("P1|Shock"));
        var jace = Telepath(game);
        ObjectId[] grave = Lay(game, "grave Shock, grave Divination, grave Ape 1/1");
        Loyal(game, jace, "[-3]");
        Assert.Equal("Divination,Shock", Offer(game));
        Assert.Equal((2, false, false, true), (Counters(game, jace, "loyalty"), MayPlay(game, grave[0], ""), MayPlay(game, grave[1], "{2}{U}"), MayPlay(game, grave[0], "{R}")));
        PlayFrom(game, grave[0], "{R}", settle: !countered);
        if (countered)
        {
            Tell(game, "Shock", P1);
            Buy(game, "Counterspell", "{U}{U}", P1);
        }
        Shows(game, $"Shock exile, their life {(countered ? 20 : 18)}");
    }

    [Fact]
    public void Jace_Telepath_Unbound_weakens_a_creature_until_your_next_turn_and_forgets_the_spell_after_this_one()
    {
        var game = Open(new Do("Foe"));
        Lay(game, "their Foe 3/2");
        var jace = Telepath(game);
        Loyal(game, jace, "[+1]");
        Shows(game, "Foe 1/2");
        Next(game, P1);
        Shows(game, "Foe 1/2");
        Next(game, P0);
        Shows(game, "Foe 3/2");
        var shock = Lay(game, "grave Shock")[0];
        Loyal(game, jace, "[-3]");
        Next(game, P1);
        Assert.False(MayPlay(game, shock, "{R}"));
    }

    [Fact]
    public void Jace_Telepath_Unbound_leaves_an_emblem_that_mills_five()
    {
        var game = Open();
        Loyal(game, Telepath(game), "[-9]", with: 9);
        Shows(game, "their library 40");
        Buy(game, "Ape 1/1 {G}", "{G}");
        Shows(game, "their library 35, library 39");
        Buy(game, "Zap is Instant {G}", "{G}", P1);
        Shows(game, "their library 35");
    }

    [Theory]
    [InlineData("Junk is Instant", "21:19")]
    [InlineData("Junk is Sorcery", "21:19")]
    [InlineData("Junk is Artifact", "20:20")]
    public void Vohar_Vodalian_Desecrator_drains_for_an_instant_or_sorcery_discarded(string junk, string lives)
    {
        var game = Open(new Do("Junk"));
        Lay(game, "hand " + junk);
        Pay(game, Play(game, "Vohar, Vodalian Desecrator", "{U}{B}"), "{T}");
        Assert.Equal((lives, "Forest", "Junk"), (Lives(game), HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vohar_Vodalian_Desecrator_gives_himself_for_a_spell_of_the_graveyard(bool now)
    {
        var game = Open(new Do("P1|Shock"));
        ObjectId[] grave = Lay(game, "grave Shock, grave Opt");
        var it = Put(game, "Vohar, Vodalian Desecrator");

        OnlyAsASorcery(game, it, "{2}", "you may cast");
        Pay(game, it, "{2}", "you may cast");
        Shows(game, "Vohar; Vodalian Desecrator grave, Shock grave");
        Assert.Equal((false, true, false), (MayPlay(game, grave[0], ""), MayPlay(game, grave[0], "{R}"), MayPlay(game, grave[1], "{U}")));
        if (now)
        {
            PlayFrom(game, grave[0], "{R}");
            Shows(game, "Shock exile, their life 18");
            return;
        }
        Next(game, P1);
        Assert.False(MayPlay(game, grave[0], "{R}"));
    }

    [Theory]
    [InlineData(6, true, true)]
    [InlineData(5, true, false)]
    [InlineData(6, false, false)]
    public void Jacob_Hauken_Inspector_hides_a_card_and_turns_for_six_mana(int islands, bool yes, bool turns)
    {
        var game = Open(new Do("Ape", yes: yes));
        ObjectId ape = Lay(game, "hand Ape 3/3 {5}{G}")[0];
        var it = Play(game, "Jacob Hauken, Inspector // Hauken's Insight", "{1}{U}");
        Lay(game, $"{islands} Island");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Exile, true, true, false), (In(game, ape), game.State.Object(ape).FaceDown, game.State.Object(ape).IsKnownTo(P0), game.State.Object(ape).IsKnownTo(P1)));
        Assert.Equal(("Forest", turns ? "Blue Enchantment" : "0/2 Blue Creature Advisor Human"), (HandOf(game), Looks(game, it)));
        Assert.Equal(turns, game.State.Battlefield.Count(x => x.Card.Name == "Island" && x.Tapped) == 6);
        Assert.Equal(turns, MayPlay(game, ape, ""));
    }

    [Fact]
    public void Haukens_Insight_hides_the_top_card_each_upkeep_and_plays_one_a_turn()
    {
        var game = Open(new Do("Ape"));
        var ape = Lay(game, "hand Ape 3/3 {5}{G}, 6 Island")[0];
        Use(game, Put(game, "Jacob Hauken, Inspector // Hauken's Insight"));
        ObjectId[] tops = Lay(game, "top Forest, top Shock");
        Next(game, P1, Step.Upkeep);
        Shows(game, "Shock top");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, true, true, false), (In(game, tops[1]), game.State.Object(tops[1]).FaceDown, game.State.Object(tops[1]).IsKnownTo(P0), game.State.Object(tops[1]).IsKnownTo(P1)));
        Begin(game, Step.Main1);
        Assert.True(MayPlay(game, tops[1], ""));
        PlayFrom(game, ape, "");
        Shows(game, "Ape field");
        Assert.False(MayPlay(game, tops[1], ""));
        Next(game, P1);
        Assert.False(MayPlay(game, tops[1], ""));
        Next(game, P0, Step.Upkeep);
        Begin(game, Step.Main1);
        PlayFrom(game, tops[0], "");
        Shows(game, "hand 1");
        Assert.Equal(Zone.Battlefield, In(game, tops[0]));
        Assert.False(MayPlay(game, tops[1], ""));
    }

    [Theory]
    [InlineData("Junk 1/1", true)]
    [InlineData("Junk is Artifact", false)]
    public void Civilized_Scholar_turns_when_a_creature_card_is_discarded(string junk, bool turns)
    {
        var game = Open(new Do("Junk"));
        Lay(game, "hand " + junk);
        var it = Play(game, "Civilized Scholar // Homicidal Brute", "{2}{U}");
        Pay(game, it, "{T}");
        Assert.Equal((turns ? "5/1 Red Creature Human Mutant" : "0/1 Blue Creature Advisor Human", !turns, "Forest", "Junk"), (Looks(game, it), Tapped(game, it), HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Homicidal_Brute_turns_back_when_it_did_not_attack(bool attacks)
    {
        var game = Open(new Do("Junk"));
        Lay(game, "hand Junk 1/1");
        var it = Put(game, "Civilized Scholar // Homicidal Brute");
        Use(game, it);
        if (attacks)
        {
            Fight(game, [it]);
            Shows(game, "their life 15");
            game.Emit(new Untapped(it));
        }
        Begin(game, Step.End);
        Assert.Equal(attacks ? ("5/1", false) : ("0/1", true), (PT(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Agathas_Soul_Cauldron_gives_the_abilities_of_the_creatures_it_exiled()
    {
        var game = Open(new Do("Prodigal Pyromancer|Mine|P1"));
        ObjectId[] laid = Lay(game, "Mine 2/2, Other 2/2, their grave Prodigal Pyromancer");
        var it = Play(game, "Agatha's Soul Cauldron", "{2}");
        Assert.Empty(Abilities(game, laid[0]));
        Pay(game, it, "{T}", "exile");
        Shows(game, "Prodigal Pyromancer exile, Mine x1, Other x0");
        Assert.Empty(Abilities(game, laid[1]));
        Tell(game, "P1");
        Pay(game, laid[0], "{T}");
        Shows(game, "their life 19");
        game.Emit(new Untapped(laid[0]));
        Count(game, laid[0], "+1/+1", -1);
        Assert.Empty(Abilities(game, laid[0]));
    }

    [Fact]
    public void Agathas_Soul_Cauldron_gives_no_counter_for_another_card_and_lets_any_mana_pay_for_abilities()
    {
        var game = Open(new Do("Shock|Mine"));
        Lay(game, "Mine 2/2, grave Shock, Cudgel Troll, their Cudgel Troll");
        var (mine, theirs) = (game.State.Battlefield.First(x => x.Card.Name == "Cudgel Troll" && x.Controller == P0).Id, game.State.Battlefield.First(x => x.Card.Name == "Cudgel Troll" && x.Controller == P1).Id);
        Assert.False(Offered(game, mine, "{R}"));
        var it = Put(game, "Agatha's Soul Cauldron");
        Pay(game, it, "{T}", "exile");
        Shows(game, "Shock exile, Mine x0");
        Assert.Equal((true, false, false), (Offered(game, mine, "{R}"), Offered(game, theirs, "{R}", by: P1), Castable(game, Lay(game, "hand Ape 1/1 {G}")[0], "{R}")));
    }

    [Theory]
    [InlineData("Phantasmal Mount", "Mine", true)]
    [InlineData("Mine", "Phantasmal Mount", true)]
    [InlineData("Phantasmal Mount", "Mine", false)]
    [InlineData("Mine", "Phantasmal Mount", false)]
    public void Phantasmal_Mount_and_its_rider_fall_together_this_turn(string leaves, string other, bool now)
    {
        var game = Open(new Do("Big|Mine"));
        Lay(game, "Big 2/3, Mine 2/2, their Foe 1/1");
        var it = Play(game, "Phantasmal Mount", "{1}{U}");
        Assert.True(Has(game, it, "Flying"));
        Pay(game, it, "{T}");
        Assert.Equal("Mine,Phantasmal Mount", Offer(game));
        Shows(game, "Mine 3/3, Mine +Flying");
        if (!now)
            Next(game, P1);
        Shows(game, now ? "Mine 3/3" : "Mine 2/2, Mine -Flying");
        game.MoveToZone(Id(game, leaves), Zone.Hand);
        Settle(game);
        Shows(game, $"{leaves} hand, {other} {(now ? "grave" : "field")}");
    }

    [Fact]
    public void Arcade_Gannon_casts_an_artifact_or_a_Human_as_dear_as_his_quest_once_a_turn()
    {
        var game = Open(new Do("Junk"));
        ObjectId[] grave = Lay(game, "grave Cog is Artifact {1}, grave Big is Artifact {2}, grave Man 1/1 Human {W}, grave Ape 1/1 Ape {G}, hand Junk is Instant");
        var it = Play(game, "Arcade Gannon", "{2}{W}{U}");
        Assert.False(MayPlay(game, grave[0], "{1}"));
        Pay(game, it, "{T}");
        Assert.Equal((1, "Forest", Zone.Graveyard), (Counters(game, it, "quest"), HandOf(game), In(game, Id(game, "Junk"))));
        Assert.Equal((true, false, true, false), (MayPlay(game, grave[0], "{1}"), MayPlay(game, grave[1], "{2}"), MayPlay(game, grave[2], "{W}"), MayPlay(game, grave[3], "{G}")));
        PlayFrom(game, grave[2], "{W}");
        Shows(game, "Man field");
        Assert.False(MayPlay(game, grave[0], "{1}"));
        Next(game, P1);
        Next(game, P0);
        Count(game, it, "quest", 1);
        PlayFrom(game, grave[1], "{2}");
        Shows(game, "Big field");
    }

    [Fact]
    public void Alaundo_the_Seer_exiles_cards_and_casts_them_when_their_time_has_come()
    {
        var game = Open(new Do("Ape"));
        ObjectId[] laid = Lay(game, "hand Ape 3/3 {1}{G}, hand Bee 1/1 {3}{G}, hand Mountain, their exiled Opt, exiled Shock");
        Count(game, laid[3], "time", 1);
        var it = Play(game, "Alaundo the Seer", "{2}{G}{U}");
        Pay(game, it, "{T}");
        Shows(game, "Ape exile, Ape time=2, library 39, hand 3");
        game.Emit(new Untapped(it));
        Tell(game, "Bee");
        Pay(game, it, "{T}");
        Shows(game, "Ape time=1, Bee time=4, library 38");
        game.Emit(new Untapped(it));
        Tell(game, "Mountain");
        Pay(game, it, "{T}");
        Shows(game, "Ape field, Ape +Haste, Bee time=3, Mountain exile, Mountain time=0, Opt time=1, Shock exile");
        Next(game, P1);
        Shows(game, "Ape -Haste");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gusthas_Scepter_hides_cards_and_gives_them_back_until_it_is_lost(bool dies)
    {
        var game = Open(new Do("Ape|Bee"));
        ObjectId[] laid = Lay(game, "hand Ape 1/1, hand Bee 1/1, hand Cow 1/1, exiled Opt");
        var it = Buy(game, "Gustha's Scepter", "");
        foreach (var _ in "123")
        {
            Pay(game, it, "{T}", "from your hand");
            game.Emit(new Untapped(it));
        }
        Assert.All(laid[..3], x => Assert.Equal((Zone.Exile, true, true, false), (In(game, x), game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0), game.State.Object(x).IsKnownTo(P1))));
        Pay(game, it, "{T}", "to your hand");
        Assert.Equal("Ape,Bee,Cow", Offer(game));
        Shows(game, "Ape hand, Bee exile");
        if (dies)
            Dies(game, it);
        else
        {
            game.Emit(new ControlChanged(it, P1));
            Settle(game);
        }
        Shows(game, "Ape hand, Bee grave, Cow grave, Opt exile");
    }

    [Theory]
    [InlineData(true, "20:19", 1, "20:19", 5)]
    [InlineData(false, "21:19", 0, "24:19", 1)]
    public void Niv_Mizzet_Ghost_Counsel_drains_and_buys_cards_with_the_life(bool yes, string lives, int hand, string after, int then)
    {
        var game = Open(new Do(yes: yes));
        var it = Play(game, "Niv-Mizzet, Ghost Counsel", "{2}{W}{W}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Pay(game, it, "{T}");
        Assert.Equal((lives, hand), (Lives(game), Hand(game)));
        Buy(game, "Revitalize", "{1}{W}");
        Assert.Equal((after, then), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("top Forest, top Opt", 21)]
    [InlineData("top Forest, top Island", 22)]
    [InlineData("top Forest, top Opt, top Opt", 20)]
    public void Dune_Chanter_makes_Deserts_and_gives_life_for_lands_milled(string top, int life)
    {
        var game = Open();
        ObjectId[] lands = Lay(game, "tapped Forest, their Plains, hand Mountain, grave Swamp, their hand Plains");
        Lay(game, top);
        var it = Play(game, "Dune Chanter", "{2}{G}");
        Assert.True(Has(game, it, "Reach"));
        Assert.Equal("Desert Forest;Plains;Desert Mountain;Desert Swamp;Plains", string.Join(";", lands.Select(x => string.Join(" ", Now(game, x).Subtypes.Order()))));
        Assert.Equal(("BGRUW", "W"), (string.Concat(TapsFor(game, lands[0]).Distinct()), TapsFor(game, lands[1])));
        Pay(game, it, "{T}");
        Shows(game, $"life {life}, graveyard 3, library {38 + top.Split(',').Length}");
    }

    [Fact]
    public void The_Master_Mesmerist_gives_skulk_and_goads()
    {
        var game = Open(new Do("Big|Mine|Foe"));
        var foe = Lay(game, "Mine 1/1, their Foe 3/3, their Big 4/4")[1];
        var it = Play(game, "The Master, Mesmerist", "{2}{U}{B}");
        Pay(game, it, "{T}");
        Assert.Equal("Foe", Offer(game));
        Shows(game, "Foe +Skulk, Big -Skulk");
        Turn(game, P1);
        Shows(game, "Foe -Skulk");
        Assert.Equal("Foe", Attacks(game));
        EndOfCombat(game);
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("", Attacks(game));
    }

    [Theory]
    [InlineData("Skulk", true, 1)]
    [InlineData("Flying", true, 0)]
    [InlineData("Skulk", false, 0)]
    public void The_Master_Mesmerist_grows_when_skulkers_hit_an_opponent(string keyword, bool mine, int gains)
    {
        var game = Open();
        var it = Put(game, "The Master, Mesmerist");
        var sneak = Put(game, Creature("Sneak") with { Keywords = [keyword] }, mine ? P0 : P1);
        if (!mine)
            Turn(game, P1);
        Fight(game, [sneak]);
        Assert.Equal((18, gains, gains), (Life(game, mine ? P1 : P0), Counters(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ark_of_Hunger_mills_a_card_to_play_this_turn_and_bites_when_it_leaves(bool now)
    {
        var game = Open();
        var it = Play(game, "Ark of Hunger", "{2}{R}{W}");
        ObjectId[] cards = Lay(game, "top Mountain, grave Island");
        Pay(game, it, "{T}");
        Shows(game, "Mountain grave, library 40");
        if (!now)
        {
            Next(game, P1);
            Next(game, P0);
        }
        Assert.Equal((now, false), (MayPlay(game, cards[0], ""), MayPlay(game, cards[1], "")));
        if (now)
            PlayFrom(game, cards[0], "");
        Assert.Equal((now ? "21:19" : "20:20", now ? Zone.Battlefield : Zone.Graveyard), (Lives(game), In(game, cards[0])));
    }

    [Theory]
    [InlineData("P0", "21:19")]
    [InlineData("P1", "20:20")]
    public void Ark_of_Hunger_bites_once_for_cards_that_leave_your_graveyard_together(string whose, string lives)
    {
        var game = Open(new Do(whose));
        Put(game, "Ark of Hunger");
        Lay(game, "3 grave Opt, 3 their grave Opt");
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal((lives, whose == "P0" ? 0 : 3, whose == "P0" ? 3 : 0), (Lives(game), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Opt"), game.P1().Graveyard.Count));
    }

    [Fact]
    public void Ith_High_Arcanist_untaps_an_attacker_and_prevents_its_combat_damage()
    {
        var game = Open(new Do("Lazy|Foe"));
        ObjectId[] laid = Lay(game, "Mine 2/2, their Foe 3/3, their Other 1/1, their Lazy 1/1");
        var it = Play(game, "Ith, High Arcanist", "{5}{W}{U}");
        Assert.True(Has(game, it, "Vigilance"));
        Turn(game, P1);
        Assert.Equal("Foe,Other", Attacks(game, laid[1], laid[2]));
        Pay(game, it, "{T}");
        Assert.Equal("Foe,Other", Offer(game));
        Shows(game, "Foe untapped, Other tapped");
        Assert.Equal("Mine>Foe", Blocks(game, (laid[0], laid[1])));
        Combat(game, Step.CombatDamage, []);
        Shows(game, "life 19, Mine field, Mine damage=0, Foe damage=0");
        Hit(game, laid[1], laid[0], 1);
        Shows(game, "Mine damage=1");
    }

    [Fact]
    public void Ith_High_Arcanist_can_be_suspended()
    {
        var game = Open();
        var it = Put(game, "Ith, High Arcanist", P0, Zone.Hand);
        Assert.False(MayPlay(game, it, "{1}{W}", way: SuspendCast));
        PlayFrom(game, it, "{W}{U}", way: SuspendCast);
        Assert.Equal((Zone.Exile, 4), (In(game, it), Counters(game, it, "time")));
        for (var left = 3; left >= 0; left--)
        {
            Next(game, P1, Step.Upkeep);
            Next(game, P0, Step.Upkeep);
            if (left > 0)
                Assert.Equal((Zone.Exile, left), (In(game, it), Counters(game, it, "time")));
        }
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("{R}{G}", true, 1)]
    [InlineData("{W}{G}", false, 0)]
    public void Kaust_Eyes_of_the_Glade_unmasks_an_attacker_and_draws_for_it(string mana, bool thisTurn, int drawn)
    {
        var game = Open(new Do("Battering Craghorn"));
        var craghorn = Put(game, "Battering Craghorn", P0, Zone.Hand);
        PlayFrom(game, craghorn, "{3}", way: FaceDownCast);
        var it = Buy(game, "Kaust, Eyes of the Glade", mana);
        Lay(game, "Mine 1/1");
        Assert.Equal("2/2", PT(game, craghorn));
        Assert.False(Offered(game, it));
        Attacks(game, craghorn);
        Pay(game, it, "{T}");
        Assert.Equal((false, "3/1", true), (game.State.Object(craghorn).FaceDown, PT(game, craghorn), game.State.Object(craghorn).Attacking));
        Combat(game, Step.DeclareBlockers, []);
        if (!thisTurn)
        {
            EndOfCombat(game);
            Turn(game, P1);
            Turn(game, P0);
            Attacks(game, craghorn, Id(game, "Mine"));
        }
        Combat(game, Step.CombatDamage, []);
        Shows(game, $"their life {(thisTurn ? 17 : 16)}, hand {drawn}");
    }

    [Theory]
    [InlineData("Diabolic Edict", "{1}{B}", "their Foe 1/1", true, "Foe field, Foe mine")]
    [InlineData("Diabolic Edict", "{1}{B}", "their Foe 1/1", false, "Foe grave")]
    [InlineData("Diabolic Edict", "{1}{B}", "their token Foe 1/1", true, "tokens 0")]
    [InlineData("Mind Rot", "{2}{B}", "their hand Foe 1/1, their hand Zap is Instant", true, "Foe field, Foe mine, Zap grave")]
    public void Tergrid_God_of_Fright_takes_what_opponents_sacrifice_and_discard(string spell, string mana, string board, bool yes, string after)
    {
        var game = Open(new Do("P1", yes: yes));
        var it = Play(game, "Tergrid, God of Fright // Tergrid's Lantern", "{3}{B}{B}");
        Assert.Equal(("4/5", true), (PT(game, it), Has(game, it, "Menace")));
        Lay(game, board);
        Buy(game, spell, mana);
        Shows(game, after);
    }

    [Theory]
    [InlineData("Foe", false, 17, "Foe field, Junk hand")]
    [InlineData("Foe", true, 20, "Foe grave, Junk hand")]
    [InlineData("Junk", true, 20, "Foe field, Junk grave")]
    public void Tergrids_Lantern_takes_three_life_unless_something_is_given(string gives, bool yes, int life, string after)
    {
        var game = Open(new Do("P1"), new Do(gives, yes: yes, says: gives == "Foe" ? "sacrifice" : "discard"));
        Lay(game, "their Foe 1/1, their Forest, their hand Junk is Instant");
        var it = Buy(game, "Tergrid, God of Fright // Tergrid's Lantern", "{3}{B}", way: BackFace);
        Assert.Equal("Black Artifact", Looks(game, it));
        Pay(game, it, "{T}", "loses 3 life");
        Shows(game, $"their life {life}, {after}, Forest field");
        Pay(game, it, "{3}{B}", "untap");
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Tergrids_Lantern_takes_three_life_from_who_has_only_lands()
    {
        var game = Open(new Do("P1"));
        Lay(game, "their Forest");
        Pay(game, Buy(game, "Tergrid, God of Fright // Tergrid's Lantern", "{3}{B}", way: BackFace), "{T}", "loses 3 life");
        Shows(game, "their life 17, Forest field");
    }

    // ---- Only at a time, or under a condition ------------------------------------------------------------------------

    [Fact]
    public void Master_Warcraft_sends_their_attackers_and_my_blockers()
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "their Foe 2/2, their Other 3/3, Mine 1/1, hand Master Warcraft");
        Turn(game, P1);
        Assert.True(MayPlay(game, laid[3], "{2}{R}{R}"));
        PlayFrom(game, laid[3], "{2}{R}{W}");
        Assert.Equal("Other", Attacks(game, laid[1]));
        Assert.Equal("Mine>Other", Blocks(game, (laid[2], laid[1])));
        Assert.Equal((1, 0, 1, 0), (Of(game).Asked.OfType<ChooseAttackers>().Count(), Of(game, P1).Asked.OfType<ChooseAttackers>().Count(), Of(game).Asked.OfType<ChooseBlockers>().Count(), Of(game, P1).Asked.OfType<ChooseBlockers>().Count()));
        EndOfCombat(game);
        Turn(game, P0);
        Turn(game, P1);
        Attacks(game, laid[0]);
        Assert.Equal((1, 1), (Of(game).Asked.OfType<ChooseAttackers>().Count(), Of(game, P1).Asked.OfType<ChooseAttackers>().Count()));
    }

    [Fact]
    public void Master_Warcraft_chooses_their_blocks_and_is_cast_only_before_attackers()
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "Mine 2/2, their Foe 2/2, hand Master Warcraft, hand Master Warcraft");
        Combat(game, Step.BeginCombat, []);
        PlayFrom(game, laid[2], "{2}{W}{W}");
        Combat(game, Step.DeclareAttackers, [laid[0]]);
        Assert.False(MayPlay(game, laid[3], "{2}{W}{W}"));
        Assert.Equal("", Blocks(game));
        Assert.Equal((1, 0), (Of(game).Asked.OfType<ChooseBlockers>().Count(), Of(game, P1).Asked.OfType<ChooseBlockers>().Count()));
        EndOfCombat(game);
        Combat(game, Step.Main2, []);
        Assert.False(MayPlay(game, laid[3], "{2}{W}{W}"));
        Combat(game, Step.BeginCombat, []);
        Assert.False(MayPlay(game, laid[3], "{2}{W}{W}"));
    }

    [Fact]
    public void Take_the_Bait_is_cast_in_a_combat_of_theirs_and_makes_the_attackers_come_again()
    {
        var game = Open();
        ObjectId[] laid = [.. Lay(game, "their Foe 3/3, their Other 1/1, their tapped Idle 1/1"), Put(game, "Take the Bait", P0, Zone.Hand)];
        Assert.False(MayPlay(game, laid[3], "{2}{R}{W}"));
        Combat(game, Step.BeginCombat, []);
        Assert.False(MayPlay(game, laid[3], "{2}{R}{W}"));
        EndOfCombat(game);
        Turn(game, P1);
        game.Emit(new Tapped(laid[2]));
        Assert.False(MayPlay(game, laid[3], "{2}{R}{W}"));
        Attacks(game, laid[0]);
        PlayFrom(game, laid[3], "{2}{R}{W}");
        Shows(game, "Foe untapped, Idle tapped");
        Combat(game, Step.DeclareBlockers, []);
        Combat(game, Step.CombatDamage, []);
        Shows(game, "life 20");
        Hit(game, laid[0], P0, 1, combat: false);
        Shows(game, "life 19");
        EndOfCombat(game);
        Assert.Equal("Foe", Attacks(game));
        EndOfCombat(game);
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("", Attacks(game));
    }

    [Theory]
    [InlineData(true, 2, 20)]
    [InlineData(false, 1, 17)]
    public void Take_the_Bait_adds_a_combat_phase(bool cast, int combats, int life)
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "their Foe 3/3, hand Take the Bait, 2 Mountain, 2 Plains");
        Tell(game, new Do { Attacking = [laid[0]] }, P1);
        if (cast)
            Of(game).Casts = (Step.DeclareAttackers, laid[1]);
        game.PlayTurn(P1);
        Assert.Equal((combats, life), (game.Log.OfType<AttackersDeclared>().Count(x => x.Attackers.Contains(laid[0])), Life(game)));
    }

    [Fact]
    public void Camouflage_has_them_divide_their_blockers_into_piles()
    {
        var game = Open(them: new Do("Ox"));
        ObjectId[] laid = [.. Lay(game, "Ape 2/2, Bee 2/2, their Ox 1/4, their Elk 1/4"), Put(game, "Camouflage", P0, Zone.Hand), Put(game, "Camouflage", P1, Zone.Hand)];
        Assert.False(MayPlay(game, laid[4], "{G}"));
        Combat(game, Step.BeginCombat, []);
        Assert.False(MayPlay(game, laid[4], "{G}"));
        Combat(game, Step.DeclareAttackers, [laid[0], laid[1]]);
        Assert.False(MayPlay(game, laid[5], "{G}", P1));
        PlayFrom(game, laid[4], "{G}");
        var blocks = Blocks(game);
        Assert.Contains(blocks, new[] { "Elk>Ape,Ox>Bee", "Elk>Bee,Ox>Ape" });
        Assert.Empty(Of(game, P1).Asked.OfType<ChooseBlockers>());
        EndOfCombat(game);
        Turn(game, P1);
        Turn(game, P0);
        Attacks(game, laid[0], laid[1]);
        Assert.Equal("Ox>Ape", Blocks(game, (laid[2], laid[0])));
    }

    [Theory]
    [InlineData("their 2 Forest, tapped Plains", true)]
    [InlineData("their Forest, tapped Plains", false)]
    public void Weathered_Wayfarer_finds_a_land_while_behind(string board, bool offered)
    {
        var game = Open(new Do("Bayou"));
        Put(game, "Bayou", P0, Zone.Library);
        Lay(game, board);
        var it = Play(game, "Weathered Wayfarer", "{W}");
        Assert.Equal(offered, Offered(game, it, "{W}"));
        if (!offered)
            return;
        Pay(game, it, "{W}{T}");
        Assert.Equal("Bayou", HandOf(game));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.SequenceEqual(game.P0().Hand));
        Assert.Contains(game.Log, x => x is LibraryShuffled);
    }

    [Fact]
    public void Haunted_Plate_Mail_is_a_Spirit_for_who_has_no_creature()
    {
        var game = Open();
        Lay(game, "their Foe 1/1");
        var it = Play(game, "Haunted Plate Mail", "{4}");
        Pay(game, it, "", "until end of turn");
        Assert.Equal("4/4 Colorless Artifact Creature Spirit", Looks(game, it));
        Assert.False(Offered(game, it, "", "until end of turn"));
        Next(game, P1);
        Assert.Equal("Colorless Artifact Equipment", Looks(game, it));
        Next(game, P0);
        Lay(game, "Mine 2/2");
        Assert.False(Offered(game, it, "", "until end of turn"));
        Pay(game, it, "{4}", "equip");
        Shows(game, "Mine 6/6");
    }

    [Theory]
    [InlineData(true, false, true, 1)]
    [InlineData(false, false, true, 0)]
    [InlineData(true, true, true, 0)]
    [InlineData(true, false, false, 0)]
    public void Luminarch_Ascension_counts_their_end_steps_without_a_loss(bool theirs, bool hurt, bool yes, int counters)
    {
        var game = Open(new Do(yes: yes));
        var it = Play(game, "Luminarch Ascension", "{1}{W}");
        if (theirs)
            Next(game, P1);
        if (hurt)
        {
            Hit(game, Lay(game, "their Foe 1/1")[0], P0, 1);
            Buy(game, "Revitalize", "{1}{W}");
        }
        Begin(game, Step.End, theirs ? P1 : P0);
        Assert.Equal(counters, Counters(game, it, "quest"));
    }

    [Fact]
    public void Luminarch_Ascension_makes_angels_with_four_quest_counters()
    {
        var game = Open();
        var it = Put(game, "Luminarch Ascension");
        Count(game, it, "quest", 3);
        Assert.False(Offered(game, it, "{1}{W}"));
        Count(game, it, "quest", 1);
        Pay(game, it, "{1}{W}");
        Assert.Equal("4/4 White Creature Angel", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Theory]
    [InlineData(Zone.Battlefield, 19)]
    [InlineData(Zone.Graveyard, 20)]
    public void Sahir_Visitor_in_Darkness_hurts_you_each_upkeep_of_yours(Zone zone, int life)
    {
        var game = Open();
        var it = Put(game, "Sahir, Visitor in Darkness", P0, zone);
        Next(game, P1, Step.Upkeep);
        Shows(game, "life 20");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((life, zone == Zone.Battlefield ? 1 : 0), (Life(game), Counters(game, it)));
    }

    [Fact]
    public void Sahir_Visitor_in_Darkness_grows_for_one_damage_or_one_life_and_draws_at_the_second()
    {
        var game = Open();
        var it = Play(game, "Sahir, Visitor in Darkness", "{1}{B}{B}");
        Assert.Equal("3/3", PT(game, it));
        var (mine, foe) = (Lay(game, "Mine 1/1")[0], Lay(game, "their Foe 1/1")[0]);
        Hit(game, mine, P0, 2);
        Hit(game, foe, P0, 1);
        Hit(game, mine, P1, 1);
        Assert.Equal(0, Counters(game, it));
        Hit(game, mine, P0, 1);
        Assert.Equal((1, 0), (Counters(game, it), Hand(game)));
        Hit(game, mine, P0, 1);
        Assert.Equal((2, 1), (Counters(game, it), Hand(game)));
        Hit(game, mine, P0, 1);
        Assert.Equal((3, 1), (Counters(game, it), Hand(game)));
        Put(game, "Phyrexian Arena");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((5, 3, 12), (Counters(game, it), Hand(game), Life(game)));
    }

    [Fact]
    public void Dark_Fortress_gives_black_or_red_as_it_enters_or_beside_a_basic_land()
    {
        var game = Open();
        var it = PlayLand(game, "Dark Fortress");
        Lay(game, "their Forest, Bayou");
        Assert.Equal("BCR", TapsFor(game, it));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("C", TapsFor(game, it));
        Lay(game, "Forest");
        Assert.Equal("BCR", TapsFor(game, it));
        Assert.Equal(("B", "R"), (Taps(game, it, "B"), Taps(game, it, "R")));
    }

    [Theory]
    [InlineData(true, "field")]
    [InlineData(false, "grave")]
    public void Nettling_Imp_goads_a_creature_that_was_there_or_kills_it(bool attacks, string after)
    {
        var game = Open(new Do("Foe"));
        ObjectId[] laid = Lay(game, "Mine 1/1, their Foe 1/1, their Brick 0/4 Wall, their Other 1/1");
        var it = Play(game, "Nettling Imp", "{2}{B}");
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Cast(game, Creature("Late"), P1);
        Pay(game, it, "{T}");
        Assert.Equal("Foe,Other", Offer(game));
        if (!attacks)
            game.Emit(new Tapped(laid[1]));
        Assert.Equal(attacks ? "Foe" : "", Attacks(game));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        EndOfCombat(game);
        Dies(game, it);
        Begin(game, Step.End, P1);
        Shows(game, $"Foe {after}, Other field");
    }

    [Theory]
    [InlineData("their Foe 1/5", "grave", "Foe")]
    [InlineData("their Foe 1/5 Wall", "field", "Foe")]
    public void Acidic_Dagger_destroys_what_the_creature_hits(string foe, string after, string name)
    {
        var game = Open(new Do("Mine"));
        ObjectId[] laid = Lay(game, "Mine 1/2, " + foe);
        var it = Play(game, "Acidic Dagger", "{4}");
        Pay(game, it, "{4}{T}");
        game.Emit(new Untapped(it));
        Attacks(game, laid[0]);
        Assert.True(Offered(game, it, "{4}"));
        Assert.Equal("Foe>Mine", Blocks(game, (laid[1], laid[0])));
        Assert.False(Offered(game, it, "{4}"));
        Combat(game, Step.CombatDamage, []);
        Shows(game, $"{name} {after}, Mine field, Acidic Dagger field");
    }

    [Theory]
    [InlineData(true, "grave")]
    [InlineData(false, "field")]
    public void Acidic_Dagger_goes_with_the_creature_this_turn(bool now, string after)
    {
        var game = Open(new Do("Foe"));
        ObjectId foe = Lay(game, "Mine 1/1, their Foe 2/2")[1];
        Pay(game, Put(game, "Acidic Dagger"), "{4}{T}");
        Dies(game, Id(game, "Mine"));
        Shows(game, "Acidic Dagger field");
        if (!now)
            Next(game, P1);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Shows(game, "Acidic Dagger " + after);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Desert_burns_an_attacker_at_the_end_of_combat_alone(bool theirs)
    {
        var game = Open(new Do("Idle|Foe"));
        ObjectId[] laid = Lay(game, theirs ? "their Foe 1/2, their Idle 1/1" : "Foe 1/2, Idle 1/1");
        var it = PlayLand(game, "Desert");
        Assert.Equal("C", Taps(game, it, "C"));
        Turn(game, theirs ? P1 : P0);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "", "damage"));
        Attacks(game, laid[0]);
        Assert.False(Offered(game, it, "", "damage"));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, []);
        Assert.False(Offered(game, it, "", "damage"));
        Combat(game, Step.EndCombat, []);
        Pay(game, it, "{T}", "damage");
        Shows(game, "Foe damage=1, Idle damage=0");
    }

    // ---- Additional and alternative costs ----------------------------------------------------------------------------

    [Theory]
    [InlineData("Zap is Instant {1}{R}", true)]
    [InlineData("Ape 1/1 gold", true)]
    [InlineData("Ape 1/1 {G}", true)]
    [InlineData("Zap is Instant {1}{U}", false)]
    public void Surge_of_Strength_takes_a_red_or_green_card(string other, bool may)
    {
        var game = Open(new Do("Mine"));
        Lay(game, $"Mine 1/3 {{3}}{{G}}, hand Blue is Instant {{U}}, hand {other}");
        var it = Put(game, "Surge of Strength", P0, Zone.Hand);
        Assert.Equal(may, MayPlay(game, it, "{R}{G}"));
        if (!may)
            return;
        PlayFrom(game, it, "{R}{G}");
        Shows(game, $"Mine 5/3, Mine +Trample, Blue hand, {other.Split(' ')[0]} grave");
        Next(game, P1);
        Shows(game, "Mine 1/3, Mine -Trample");
    }

    [Theory]
    [InlineData(0, "{6}{B}{B}")]
    [InlineData(1, "{4}{B}{B}")]
    [InlineData(3, "{B}{B}")]
    [InlineData(4, "{B}{B}")]
    public void Gorex_the_Tombshell_is_cheaper_for_creature_cards_exiled(int exiled, string mana)
    {
        var game = Open(new Do("Ape"));
        Lay(game, $"{exiled} grave Ape 1/1, grave Opt, their grave Bee 1/1");
        var card = Lay(game, "hand Gorex; the Tombshell")[0];
        if (exiled < 4 && mana != "{B}{B}")
            Assert.False(MayPlay(game, card, mana.Replace("{6}", "{5}").Replace("{4}", "{3}")));
        PlayFrom(game, card, mana);
        Assert.Equal(("4/4", true, exiled), (PT(game, card), Has(game, card, "Deathtouch"), game.P0().Exile.Count));
        Shows(game, "Opt grave, Bee grave");
    }

    [Fact]
    public void Gorex_the_Tombshell_gives_a_card_back_when_it_attacks_or_dies()
    {
        var game = Open(new Do("Ape|Bee"));
        Lay(game, "grave Ape 1/1, grave Bee 1/1, exiled Cow 1/1");
        var it = PlayFrom(game, Lay(game, "hand Gorex; the Tombshell")[0], "{2}{B}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, it);
        Assert.Contains(HandOf(game), new[] { "Ape", "Bee" });
        EndOfCombat(game);
        Dies(game, it);
        Assert.Equal(("Ape,Bee", "Gorex, the Tombshell"), (HandOf(game), GraveOf(game)));
        Shows(game, "Cow exile");
    }

    [Theory]
    [InlineData(true, 4, "grave")]
    [InlineData(false, 2, "field")]
    public void Voltage_Surge_hits_harder_for_an_artifact(bool yes, int damage, string rock)
    {
        var game = Open(new Do("Foe|Rock", yes: yes));
        Lay(game, "their Foe 1/9, Rock is Artifact, Charm is Enchantment");
        Buy(game, "Voltage Surge", "{R}");
        Shows(game, $"Foe damage={damage}, Rock {rock}, Charm field");
        Lay(game, "their Jace Beleren");
        Dies(game, Id(game, "Foe"));
        var loyalty = Counters(game, Id(game, "Jace Beleren"), "loyalty");
        Buy(game, "Voltage Surge", "{R}");
        Assert.Equal(loyalty - 2, Counters(game, Id(game, "Jace Beleren"), "loyalty"));
    }

    [Theory]
    [InlineData("Ape 1/1 {U}", true)]
    [InlineData("Ape 1/1 {W}{U}", true)]
    [InlineData("Ape 1/1 {G}", false)]
    [InlineData("their Ape 1/1 {U}", false)]
    public void Abjure_takes_a_blue_permanent_to_counter_a_spell(string ape, bool may)
    {
        var game = Open(new Do("Shock|Ape"));
        Lay(game, ape + ", Green 1/1, tapped Island, hand Abjure");
        var abjure = Id(game, "Abjure");
        Assert.False(MayPlay(game, abjure, "{U}"));
        Lay(game, "their casts Shock");
        Assert.Equal(may, MayPlay(game, abjure, "{U}"));
        if (!may)
            return;
        PlayFrom(game, abjure, "{U}");
        Shows(game, "Ape grave, Green field, Island field, Shock grave, life 20");
        Assert.Single(game.Log.OfType<Countered>());
    }

    [Theory]
    [InlineData("legendary Hero 1/1", "{U}", "grave")]
    [InlineData("legendary Hero 1/1", "{2}{U}", "field")]
    [InlineData("Hero 1/1", "{U}", null)]
    [InlineData("Hero 1/1", "{2}{U}", "field")]
    public void Louisoixs_Sacrifice_costs_a_legend_or_two_mana(string hero, string mana, string after)
    {
        var game = Open(new Do("Shock|Hero", says: after == "field" ? "{2}" : "sacrifice", no: after == "field" ? "sacrifice" : null));
        Lay(game, hero + ", hand Louisoix's Sacrifice, their casts Shock");
        var it = Id(game, "Louisoix's Sacrifice");
        if (after is null)
        {
            Assert.False(MayPlay(game, it, mana));
            return;
        }
        PlayFrom(game, it, mana);
        Shows(game, $"Hero {after}, Shock grave, life 20");
    }

    [Fact]
    public void Louisoixs_Sacrifice_counters_abilities_but_no_creature_spell()
    {
        var game = Open(new Do("Prodigal Pyromancer"), new Do("P0"));
        Lay(game, "hand Louisoix's Sacrifice, their Prodigal Pyromancer");
        var it = Id(game, "Louisoix's Sacrifice");
        var ape = Cast(game, Creature("Ape") with { Keywords = ["Flash"] }, P1, settle: false);
        Assert.False(MayPlay(game, it, "{2}{U}"));
        Settle(game);
        Pay(game, Id(game, "Prodigal Pyromancer"), "{T}", by: P1, settle: false);
        PlayFrom(game, it, "{2}{U}");
        Shows(game, "life 20, Prodigal Pyromancer field");
        Assert.Equal(Zone.Battlefield, In(game, ape));
    }

    [Theory]
    [InlineData("Island", true, 0, 20)]
    [InlineData("Tropical Island", true, 0, 20)]
    [InlineData("Island", true, 1, 18)]
    [InlineData("Forest", false, 0, 18)]
    [InlineData("their Island", false, 0, 18)]
    public void Daze_returns_an_Island_and_asks_for_one_mana(string land, bool may, int left, int life)
    {
        var game = Open(new Do("Shock"), new Do("P0"));
        Lay(game, $"tapped {land}, hand Daze, their casts Shock");
        game.Emit(new PoolEmptied(P1));
        if (left > 0)
            game.Emit(new ManaAdded(P1, Color.Red, left));
        var daze = Id(game, "Daze");
        Assert.Equal(may, MayPlay(game, daze, ""));
        if (may)
        {
            PlayFrom(game, daze, "", settle: false);
            Shows(game, land + " hand");
        }
        Settle(game);
        Shows(game, $"life {life}, hand 1");
    }

    [Fact]
    public void Daze_can_be_paid_with_mana()
    {
        var game = Open(new Do("Shock"), new Do("P0"));
        Lay(game, "hand Daze, their casts Shock");
        game.Emit(new PoolEmptied(P1));
        Assert.Equal((false, false), (MayPlay(game, Id(game, "Daze"), "{U}"), MayPlay(game, Id(game, "Daze"), "{2}")));
        PlayFrom(game, Id(game, "Daze"), "{1}{U}");
        Shows(game, "life 20, hand 0");
    }

    [Theory]
    [InlineData("", "exile")]
    [InlineData("{3}{W}", "hand")]
    public void Reverent_Mantra_is_free_for_a_white_card_and_protects_all_from_a_color(string mana, string white)
    {
        var game = Open(new Do("White", says: "Red"));
        ObjectId[] laid = [.. Lay(game, "Mine 1/1, their Foe 1/1, hand Zap is Instant {U}"), Put(game, "Reverent Mantra", P0, Zone.Hand)];
        Assert.False(MayPlay(game, laid[3], ""));
        Lay(game, "hand White is Instant {1}{W}");
        PlayFrom(game, laid[3], mana);
        Shows(game, $"White {white}, Zap hand");
        Tell(game, "Mine|Foe|P1");
        Buy(game, "Shock", "{R}");
        Assert.Equal(("P0,P1", "20:18"), (Offer(game), Lives(game)));
        Next(game, P1);
        Buy(game, "Shock", "{R}");
        Assert.Equal(("Foe,Mine,P0,P1", Zone.Graveyard), (Offer(game), In(game, laid[0])));
    }

    [Theory]
    [InlineData("3 Dwarf 1/1 Dwarf", true)]
    [InlineData("2 Dwarf 1/1 Dwarf, tapped Dwarf 1/1 Dwarf", false)]
    [InlineData("2 Dwarf 1/1 Dwarf, their Dwarf 1/1 Dwarf, Ape 1/1", false)]
    public void The_Lady_of_Otaria_comes_for_three_dwarves_tapped(string board, bool may)
    {
        var game = Open(new Do("Dwarf"));
        var dwarves = Lay(game, board);
        var it = Lay(game, "hand The Lady of Otaria")[0];
        Assert.Equal(may, MayPlay(game, it, ""));
        if (!may)
        {
            PlayFrom(game, it, "{3}{R}{G}");
            return;
        }
        PlayFrom(game, it, "");
        Assert.Equal(("5/5", true), (PT(game, it), dwarves.All(x => Tapped(game, x))));
    }

    [Theory]
    [InlineData("Forest", "Gimli,Thorin")]
    [InlineData("their Plains", "")]
    [InlineData("Mine 1/1", "")]
    public void The_Lady_of_Otaria_finds_dwarves_when_a_land_was_lost(string lost, string found)
    {
        var game = Open(new Do("Gimli|Thorin|Ape|Fifth"));
        Put(game, "The Lady of Otaria");
        Lay(game, "top Fifth 1/1 Dwarf, top Gimli 1/1 Dwarf, top Ape 1/1, top Thorin 1/1 Dwarf, top Opt");
        Dies(game, Lay(game, lost)[0]);
        Begin(game, Step.End);
        Assert.Equal(found, HandOf(game));
        Shows(game, found == "" ? "Opt top" : "Fifth top");
    }

    // ---- Sagas -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_Legend_of_Roku_lends_three_cards_gives_mana_and_becomes_the_Avatar()
    {
        var game = Open(new Do(says: "Blue"));
        ObjectId[] tops = Lay(game, "top Opt, top Shock, top Mountain");
        var it = Play(game, "The Legend of Roku // Avatar Roku", "{2}{R}{R}");
        Assert.Equal("Exile,Exile,Exile", Zones(game, tops));
        PlayFrom(game, tops[2], "");
        Shows(game, "Mountain field");
        game.Emit(new Tapped(tops[2]));
        Lore(game, it);
        Assert.Equal("U", InPool(game));
        Assert.Equal((true, false), (MayPlay(game, tops[1], "{R}"), MayPlay(game, tops[1], "")));
        Page(game);
        game.Emit(new Tapped(tops[2]));
        Assert.False(MayPlay(game, tops[1], "{R}"));
        Assert.Equal("4/4 Colorless Creature Avatar", Looks(game, it));
        Pay(game, it, "{8}");
        var dragon = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("4/4 Red Creature Dragon", true), (Looks(game, dragon), Has(game, dragon, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        Attacks(game, it);
        Assert.Equal("RRRR", InPool(game));
        EndOfCombat(game);
        Pool(game, "");
        game.Emit(new Untapped(it));
        Attacks(game, dragon);
        Assert.Equal("RRRR", InPool(game));
    }

    [Fact]
    public void The_Three_Seasons_returns_snow_permanents_and_shuffles_three_cards_of_each_graveyard()
    {
        var game = Open();
        Lay(game, "top Snow-Covered Forest, top Opt, top Ape 1/1, grave Snow-Covered Island, grave Snow-Covered Swamp, grave Blessing of Frost, grave Island, 4 their grave Opt, their grave Snow-Covered Plains");
        Play(game, "The Three Seasons", "{G}{U}");
        Shows(game, "graveyard 7, library 40");
        Tell(game, "Snow-Covered Forest|Snow-Covered Swamp");
        Page(game);
        Assert.Equal(("Snow-Covered Forest,Snow-Covered Swamp", "Snow-Covered Forest,Snow-Covered Island,Snow-Covered Swamp"), (HandOf(game), Offer(game)));
        Tell(game, "Ape|Opt|Island");
        Page(game);
        Assert.Equal(("Blessing of Frost,Snow-Covered Island,The Three Seasons", 43), (GraveOf(game), Library(game)));
        Shows(game, "their graveyard 2, their library 43");
    }

    [Fact]
    public void The_Revelations_of_Ezio_kills_a_tapped_creature_and_brings_an_Assassin_back()
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "their tapped Foe 1/1, their Other 1/1, tapped Mine 1/1, Blade 1/1 Assassin, Bear 1/1, grave Dagger 2/2 Assassin, grave Ape 1/1, their grave Theirs 1/1 Assassin");
        Play(game, "The Revelations of Ezio", "{2}{B}");
        Shows(game, "Foe grave, Other field, Mine field");
        Assert.Equal("Foe", Offer(game));
        Page(game);
        Attacks(game, laid[3], laid[4]);
        Shows(game, "Blade x1, Bear x0");
        EndOfCombat(game);
        Page(game);
        Assert.Equal("Dagger", Offer(game));
        Shows(game, "Dagger field, Dagger x1, Dagger 3/3, The Revelations of Ezio grave");
        Attacks(game, laid[3]);
        Shows(game, "Blade x1");
    }

    [Fact]
    public void Niko_Defies_Destiny_counts_foretold_cards_and_helps_to_foretell()
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "hand Behold the Multiverse, hand Saw It Coming, hand Opt, grave Doomskar, grave Shock, exiled Augury Raven");
        PlayFrom(game, laid[0], "{2}", way: ForetellExile);
        var it = Play(game, "Niko Defies Destiny", "{1}{W}{U}");
        Shows(game, "life 22");
        Lore(game, it);
        Assert.Equal("WU", InPool(game));
        Assert.Equal((false, true, true), (Way(game, laid[2]) is not null, Way(game, laid[1], way: ForetellExile) is not null, Way(game, laid[0], way: Foretold) is not null));
        PlayFrom(game, laid[1], way: ForetellExile);
        Assert.Equal((Zone.Exile, ""), (In(game, laid[1]), InPool(game)));
        Page(game);
        Shows(game, "Doomskar hand, Shock grave");
        Assert.Equal("Doomskar", Offer(game));
    }

    [Theory]
    [InlineData("Ape", "mine")]
    [InlineData("Jace Beleren", "mine")]
    public void The_Eldest_Reborn_takes_from_the_opponent_and_raises_from_any_graveyard(string raised, string whose)
    {
        var game = Open(them: new Do("Foe|Junk"));
        Lay(game, "their Foe 1/1, their Other 1/1, their Rock is Artifact, Mine 1/1, their hand Junk is Instant, their hand Keep is Instant, hand Own is Instant");
        Play(game, "The Eldest Reborn", "{4}{B}");
        Shows(game, "Foe grave, Other field, Rock field, Mine field");
        Page(game);
        Shows(game, "Junk grave, Keep hand, Own hand");
        Lay(game, "grave Ape 1/1, their grave Jace Beleren");
        Tell(game, raised);
        Page(game);
        Assert.Equal("Ape,Foe,Jace Beleren", Offer(game));
        Shows(game, $"{raised} field, {raised} {whose}, Foe grave");
    }

    [Fact]
    public void The_Binding_of_the_Titans_mills_exiles_and_returns()
    {
        var game = Open(new Do("Foe|Mine"));
        Lay(game, "grave Mine 1/1, grave Keep 1/1, their grave Foe 1/1, grave Opt");
        Play(game, "The Binding of the Titans", "{1}{G}");
        Shows(game, "graveyard 6, their graveyard 4, library 37, their library 37");
        Page(game);
        Shows(game, "Mine exile, Foe exile, Keep grave, life 22");
        Tell(game, "Keep");
        Page(game);
        Assert.Equal(("Keep", "Forest,Forest,Forest,Keep"), (HandOf(game), Offer(game)));
    }

    [Theory]
    [InlineData(true, true, "field")]
    [InlineData(false, true, "library")]
    [InlineData(true, false, "library")]
    public void Fugitive_of_the_Judoon_trades_a_Human_and_an_artifact_for_a_Doctor(bool yes, bool artifact, string doctor)
    {
        var game = Open(new Do("Rhino", yes: yes), new Do("Human", yes: false));
        Put(game, "The Tenth Doctor", P0, Zone.Library);
        Play(game, "Fugitive of the Judoon", "{4}{G}");
        Assert.Equal("1/1 White Creature Human; 4/4 White Creature Alien Rhino", Made(game));
        var human = Tokens(game).Single(x => x.Card.Subtypes.Contains("Human")).Id;
        Tell(game, new Do(game.State.Object(human).Card.Name, yes: false), P1);
        Buy(game, "Shock", "{R}", P1);
        Assert.Equal(Zone.Battlefield, In(game, human));
        Page(game);
        var clue = Tokens(game).Single(x => x.Card.Subtypes.Contains("Clue")).Id;
        if (!artifact)
            Dies(game, clue);
        Tell(game, new Do("The Tenth Doctor", yes: yes));
        Page(game);
        Shows(game, "The Tenth Doctor " + doctor);
        Assert.Equal(doctor == "field" ? "4/4 White Creature Alien Rhino" : "1/1 White Creature Human; 4/4 White Creature Alien Rhino", string.Join("; ", Made(game).Split("; ").Where(x => !x.Contains("Clue"))));
        Assert.Equal(artifact && !yes ? 1 : 0, Tokens(game).Count(x => x.Card.Subtypes.Contains("Clue")));
    }

    [Theory]
    [InlineData(0, 2, 0, "field")]
    [InlineData(1, 20, 6, "grave")]
    public void Genesis_of_the_Daleks_makes_more_each_turn_and_a_villainous_choice(int choice, int life, int daleks, string others)
    {
        var game = Open();
        Lay(game, "Mine 1/1, their Foe 1/1");
        Play(game, "Genesis of the Daleks", "{4}{B}{B}");
        Assert.Equal("3/3 Black Artifact Creature Dalek", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Menace"));
        Page(game);
        Shows(game, "tokens 3");
        Page(game);
        Shows(game, "tokens 6");
        Tell(game, new Do(says: choice == 0 ? "destroy all dalek" : "non-dalek"), P1);
        Page(game);
        Shows(game, $"their life {life}, life 20, tokens {daleks}, Mine {others}, Foe {others}, Genesis of the Daleks grave");
    }

    [Fact]
    public void The_Coming_of_Galactus_destroys_drains_and_brings_him()
    {
        var game = Open(new Do("Rock"));
        Lay(game, "their Rock is Artifact, their Forest");
        Play(game, "The Coming of Galactus", "{2}{B}{B}{G}");
        Assert.Equal("Rock,The Coming of Galactus", Offer(game));
        Shows(game, "Rock grave, their life 20");
        Page(game);
        Assert.Equal("20:18", Lives(game));
        Page(game);
        Assert.Equal("20:16", Lives(game));
        Page(game);
        var galactus = Assert.Single(Tokens(game));
        Assert.Equal(("Galactus", "16/16 Black Creature Alien Elder", true, true, true), (galactus.Card.Name, Looks(game, galactus.Id), Now(game, galactus.Id).Supertypes.Contains("Legendary"), Has(game, galactus.Id, "Flying"), Has(game, galactus.Id, "Trample")));
        Assert.Equal("20:16", Lives(game));
        game.Emit(new SummoningSicknessCleared(P0));
        Tell(game, "Forest");
        Attacks(game, galactus.Id);
        Shows(game, "Forest grave");
    }

    [Fact]
    public void The_Coming_of_Galactus_may_destroy_nothing()
    {
        var game = Open(new Do(few: true));
        Lay(game, "their Rock is Artifact");
        Play(game, "The Coming of Galactus", "{2}{B}{B}{G}");
        Shows(game, "Rock field, The Coming of Galactus field");
    }

    [Fact]
    public void Battle_at_the_Helvault_holds_a_permanent_of_each_player_until_Avacyn_comes()
    {
        var game = Open(new Do("Mine|Foe"));
        Lay(game, "Mine 1/1, their Foe 1/1, their Rock is Artifact, their Forest, their History of Benalia");
        Play(game, "Battle at the Helvault", "{4}{W}{W}");
        Shows(game, "Mine exile, Foe exile, Rock field");
        Tell(game, "Forest|History of Benalia|Rock");
        Page(game);
        Shows(game, "Rock exile, Forest field, History of Benalia field, Foe exile");
        Page(game);
        var avacyn = Assert.Single(Tokens(game));
        Assert.Equal(("Avacyn", "8/8 White Creature Angel", "Flying,Vigilance,Indestructible", true), (avacyn.Card.Name, Looks(game, avacyn.Id), string.Join(",", new[] { "Flying", "Vigilance", "Indestructible" }.Where(x => Has(game, avacyn.Id, x))), Now(game, avacyn.Id).Supertypes.Contains("Legendary")));
        Shows(game, "Battle at the Helvault grave, Mine field, Foe field, Foe theirs, Rock field");
    }

    [Fact]
    public void Joshua_Phoenixs_Dominant_burns_as_the_Phoenix_and_comes_back()
    {
        var game = Open(new Do("Junk"));
        Lay(game, "hand Junk is Instant, hand Junk is Instant, hand Keep is Instant");
        var it = Play(game, "Joshua, Phoenix's Dominant // Phoenix, Warden of Fire", "{1}{R}{W}");
        Assert.Equal(("Forest,Forest,Keep", "3/4"), (HandOf(game), PT(game, it)));
        OnlyAsASorcery(game, it, "{3}{R}{W}");
        Lay(game, "grave Big 1/1 {3}{G}, grave Two 1/1 {1}{G}, grave Three 1/1 {2}{G}, their grave Foe 1/1 {G}");
        Pay(game, it, "{3}{R}{W}{T}");
        Assert.Equal(("4/4 White Red Creature Enchantment Phoenix Saga", "22:18", true, true), (Looks(game, it), Lives(game), Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Page(game);
        Assert.Equal("24:16", Lives(game));
    }

    [Fact]
    public void Phoenix_Warden_of_Fire_raises_six_mana_of_creatures()
    {
        var game = Open(new Do("Big|Two|Three"));
        var it = Put(game, "Joshua, Phoenix's Dominant // Phoenix, Warden of Fire");
        Use(game, it);
        Page(game);
        Lay(game, "grave Big 1/1 {3}{G}, grave Two 1/1 {1}{G}, grave Three 1/1 {2}{G}, their grave Foe 1/1 {G}");
        Page(game);
        Shows(game, "Big field, Two field, Three grave, Foe grave, their life 16");
        Assert.Equal(("3/4", 0), (PT(game, it), Counters(game, it, "lore")));
    }

    [Fact]
    public void Kumano_Faces_Kakkazan_burns_strengthens_the_next_creature_and_becomes_Etching_of_Kumano()
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "their Jace Beleren, Mine 1/1, their Foe 2/2, their Other 2/2");
        var loyalty = Counters(game, laid[0], "loyalty");
        var it = Play(game, "Kumano Faces Kakkazan // Etching of Kumano", "{R}");
        Assert.Equal(("20:19", loyalty - 1), (Lives(game), Counters(game, laid[0], "loyalty")));
        Shows(game, "Foe damage=0");
        Page(game);
        Buy(game, "Zap is Instant {1}", "{1}");
        Buy(game, "Ape 1/1", "{1}{G}");
        Buy(game, "Bee 1/1", "{1}{G}");
        Shows(game, "Ape x1, Bee x0");
        Page(game);
        Assert.Equal(("2/2 Red Creature Enchantment Human Shaman", true), (Looks(game, it), Has(game, it, "Haste")));
        Hit(game, laid[1], laid[2], 1);
        Dies(game, laid[2]);
        Dies(game, laid[3]);
        Shows(game, "Foe exile, Other grave");
    }

    [Fact]
    public void Battle_of_Frost_and_Fire_burns_all_but_Giants_and_draws_for_great_spells()
    {
        var game = Open(new Do("Zap"));
        Lay(game, "Mine 1/5, Big 1/5 Giant, their Foe 1/4, Tezzeret the Seeker, their Jace Beleren");
        Play(game, "Battle of Frost and Fire", "{3}{U}{R}");
        Shows(game, "Mine damage=4, Big damage=0, Foe grave, Tezzeret the Seeker grave, Jace Beleren grave, life 20, their life 20");
        Page(game);
        Assert.Equal(3, game.Log.OfType<Scryed>().Single() is var scry ? scry.Top.Count + scry.Bottom.Count : 0);
        Page(game);
        Shows(game, "Battle of Frost and Fire grave");
        Buy(game, "Four is Instant {4}", "{4}");
        Shows(game, "hand 0");
        Buy(game, "Five is Instant {5}", "{5}");
        Shows(game, "hand 1, library 38");
        Buy(game, "Six is Sorcery {6}", "{6}");
        Shows(game, "hand 2, library 36");
        Buy(game, "Theirs is Instant {6}", "{6}", P1);
        Shows(game, "hand 2");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void The_Elder_Dragon_War_begins_at_any_chapter(int chapter)
    {
        var game = Open(new Do("Junk", number: chapter));
        Lay(game, "Mine 1/3, their Foe 1/3, hand Junk is Instant, hand Junk is Instant, hand Keep is Instant");
        var it = Play(game, "The Elder Dragon War", "{2}{R}{R}");
        for (var i = 1; i <= 3; i++)
        {
            if (i > chapter)
                Page(game);
            var burned = i == chapter && chapter == 1 ? 2 : 0;
            if (i >= chapter)
                Shows(game, $"Mine damage={burned}, Foe damage={burned}, life 20, their life {(chapter == 1 ? 18 : 20)}, tokens {(i == 3 ? 1 : 0)}");
            if (i >= chapter)
                Assert.Equal(i == 1 || chapter == 3 ? "Junk,Junk,Keep" : "Forest,Forest,Keep", HandOf(game));
        }
        Assert.Equal(("4/4 Red Creature Dragon", true, Zone.Graveyard), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), In(game, it)));
    }

    [Fact]
    public void Gadwicks_First_Duel_curses_a_creature_and_copies_a_small_spell()
    {
        var game = Open(new Do("Foe"));
        ObjectId foe = Lay(game, "their Foe 3/3")[0];
        Play(game, "Gadwick's First Duel", "{1}{U}");
        Shows(game, "Foe 1/1");
        var role = Assert.Single(Tokens(game));
        Assert.Equal((foe, "Colorless Enchantment Aura Role"), (role.AttachedTo, Looks(game, role.Id)));
        Page(game);
        Assert.Equal(2, game.Log.OfType<Scryed>().Single() is var scry ? scry.Top.Count + scry.Bottom.Count : 0);
        Page(game);
        Buy(game, "Big is Sorcery {4}", "{4}");
        Buy(game, "Ape 1/1", "{1}{G}");
        Assert.Empty(game.Log.OfType<SpellCopied>());
        Tell(game, "P1");
        PlayFrom(game, Lay(game, "hand Shock")[0], "{R}", settle: false);
        Tell(game, "Foe");
        Settle(game);
        Shows(game, "Foe grave, their life 18");
        Tell(game, "P1");
        Buy(game, "Shock", "{R}");
        Shows(game, "their life 16");
    }

    [Fact]
    public void Summon_Brynhildr_lends_a_card_in_her_turns_and_hurries_the_next_creature()
    {
        var game = Open(new Do("P1"));
        var shock = Lay(game, "top Shock")[0];
        var it = Play(game, "Summon: Brynhildr", "{1}{R}");
        Assert.Equal(("2/1", Zone.Exile), (PT(game, it), In(game, shock)));
        Assert.True(MayPlay(game, shock, "{R}"));
        Next(game, P1);
        Assert.False(MayPlay(game, shock, "{R}"));
        Next(game, P0, Step.Upkeep);
        Assert.False(MayPlay(game, shock, "{R}"));
        Combat(game, Step.Main1, []);
        Assert.True(MayPlay(game, shock, "{R}"));
        Buy(game, "Ape 1/1", "{1}{G}");
        Buy(game, "Bee 1/1", "{1}{G}");
        Shows(game, "Ape +Haste, Bee -Haste");
        Page(game);
        PlayFrom(game, shock, "{R}");
        Buy(game, "Cow 1/1", "{1}{G}");
        Shows(game, "Cow +Haste, Ape -Haste, their life 18, Summon: Brynhildr grave");
    }

    [Theory]
    [InlineData("Ape", 1)]
    [InlineData("Bee", 0)]
    public void The_Clone_Saga_surveils_copies_a_creature_and_draws_for_a_name(string named, int drawn)
    {
        var game = Open(new Do("Opt"));
        game.CardNamed = x => Creature(x);
        ObjectId[] laid = Lay(game, "Ape 1/1, Cow 1/1, top Opt, top Shock, top Forest");
        Play(game, "The Clone Saga", "{3}{U}");
        Assert.Equal(3, game.Log.OfType<Scryed>().Single(x => x.Surveil) is var scry ? scry.Top.Count + scry.Bottom.Count : 0);
        Page(game);
        var hero = Creature("Hero", 3, 3) with { Supertypes = ["Legendary"] };
        PlayFrom(game, Put(game, hero, P0, Zone.Hand), "{1}{G}");
        PlayFrom(game, Put(game, Creature("Later"), P0, Zone.Hand), "{1}{G}");
        Assert.Equal((2, 1, false), (On(game, "Hero"), Tokens(game).Count, Now(game, Tokens(game)[0].Id).Supertypes.Contains("Legendary")));
        Of(game).Names = named;
        Page(game);
        Fight(game, [laid[0], laid[1]]);
        Shows(game, $"hand {drawn}, their life 18");
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [laid[0]]);
        Shows(game, $"hand {drawn}");
    }

    [Fact]
    public void Hidetsugu_Consumes_All_sweeps_the_cheap_and_the_graveyards_and_becomes_the_Vessel()
    {
        var game = Open();
        Lay(game, "Cheap 1/1 {G}, Dear 1/1 {1}{G}, their token Foe 2/2 {G}, their Rock is Artifact {1}, their Stone is Artifact {2}, their Forest, grave Opt, their grave Shock");
        var it = Play(game, "Hidetsugu Consumes All // Vessel of the All-Consuming", "{1}{B}{R}");
        Shows(game, "Cheap grave, Dear field, their tokens 0, Rock grave, Stone field, Forest field, their graveyard 2");
        Page(game);
        Shows(game, "graveyard 0, their graveyard 0, Opt exile, Shock exile, Rock exile");
        Page(game);
        Assert.Equal(("3/3 Black Red Creature Enchantment Ogre Shaman", true), (Looks(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(6, 9, false)]
    [InlineData(7, 10, true)]
    public void Vessel_of_the_All_Consuming_grows_with_each_damage_and_wins_with_ten(int counters, int damage, bool lost)
    {
        var game = Open();
        var it = Told(game, "Hidetsugu Consumes All // Vessel of the All-Consuming");
        game.Emit(new LifeChanged(P1, 20, "test"));
        var foe = Lay(game, "their Foe 1/2")[0];
        Hit(game, it, foe, 1);
        Assert.Equal(1, Counters(game, it));
        Count(game, it, "+1/+1", counters - 1);
        Fight(game, [it]);
        Assert.Equal((40 - damage, counters + 1, lost), (Life(game, P1), Counters(game, it), game.State.Player(P1).Lost));
    }

    [Fact]
    public void Vessel_of_the_All_Consuming_grows_once_for_damage_dealt_together()
    {
        var game = Open();
        var it = Told(game, "Hidetsugu Consumes All // Vessel of the All-Consuming");
        var foe = Lay(game, "their Foe 1/2")[0];
        Fight(game, [it], (foe, it));
        Shows(game, "their life 19, Foe grave");
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void The_First_Tyrannic_War_lands_a_creature_and_doubles_counters()
    {
        var game = Open(new Do("Ripper"));
        Lay(game, "3 tapped Forest, 2 their Forest, their Foe 1/1, hand Ripper 0/0 Hydra {X}{G}, hand Ape 1/1");
        Play(game, "The First Tyrannic War", "{2}{G}{U}{R}");
        Shows(game, "Ripper field, Ripper x3, Ape hand");
        Count(game, Id(game, "Ripper"), "charge", 1);
        Page(game);
        Assert.Equal("Ripper", Offer(game));
        Shows(game, "Ripper x6, Ripper charge=2");
        Page(game);
        Shows(game, "Ripper x12, Ripper charge=4");
    }

    [Fact]
    public void The_First_Tyrannic_War_gives_no_counters_without_an_X()
    {
        var game = Open(new Do("Ape"));
        Lay(game, "3 tapped Forest, hand Ape 1/1");
        Play(game, "The First Tyrannic War", "{2}{G}{U}{R}");
        Shows(game, "Ape field, Ape x0");
    }

    [Fact]
    public void Fall_of_the_First_Civilization_draws_exiles_and_leaves_three_each()
    {
        var game = Open(new Do("P1|Rock|A|B|C"));
        Lay(game, "their Rock is Artifact, Mine is Artifact, A 1/1, B 1/1, C 1/1, D 1/1, 4 Forest, their E 1/1, their F 1/1, their G 1/1, their H 1/1, their Swamp");
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")).ToList())
            game.Emit(new Tapped(land.Id));
        Play(game, "Fall of the First Civilization", "{2}{W}");
        Shows(game, "hand 2, their hand 2");
        Page(game);
        Assert.Equal("Rock", Offer(game));
        Shows(game, "Rock exile, Mine field");
        Tell(game, "E|F|G", P1);
        Page(game);
        Shows(game, "A field, B field, C field, D grave, Mine grave, E field, F field, G field, H grave, Swamp field, Fall of the First Civilization grave");
        Assert.Equal(4, On(game, "Forest"));
    }

    [Theory]
    [InlineData("P0|P1", "exile", "exile")]
    [InlineData("P1", "grave", "exile")]
    public void The_Death_of_Gwen_Stacy_kills_and_empties_graveyards(string players, string mine, string theirs)
    {
        var game = Open(new Do("Foe|Junk"), new Do(yes: false));
        Lay(game, "their Foe 1/1, their Other 1/1, hand Junk is Instant, their hand Keep is Instant, grave Opt, their grave Shock");
        Play(game, "The Death of Gwen Stacy", "{2}{B}");
        Shows(game, "Foe grave, Other field");
        Page(game);
        Shows(game, "Junk grave, Keep hand, life 20, their life 17");
        Tell(game, players);
        Page(game);
        Shows(game, $"Opt {mine}, Junk {mine}, Shock {theirs}, Foe {theirs}, The Death of Gwen Stacy grave");
    }

    [Fact]
    public void Phyrexian_Scriptures_spares_the_artifact_it_made_and_exiles_their_graveyard()
    {
        var game = Open(new Do("Mine"));
        Lay(game, "Mine 1/1, Other 1/1, their Foe 1/1, grave Opt, their grave Shock");
        Play(game, "Phyrexian Scriptures", "{2}{B}{B}");
        Assert.Equal("2/2 Green Artifact Creature Bear", Looks(game, Id(game, "Mine")));
        Page(game);
        Shows(game, "Mine field, Other grave, Foe grave");
        Page(game);
        Shows(game, "Opt grave, Other grave, Shock exile, Foe exile");
        Assert.Equal("2/2 Green Artifact Creature Bear", Looks(game, Id(game, "Mine")));
    }

    [Fact]
    public void Welcome_to_makes_their_artifact_a_Wall_and_destroys_it_for_Jurassic_Park()
    {
        var game = Open();
        var rock = Lay(game, "their Rock is Artifact {1}, their Golem is Artifact-Creature, Mine is Artifact, their Brick 0/4 Wall")[0];
        var it = Play(game, "Welcome to . . . // Jurassic Park", "{1}{G}{G}");
        Assert.Equal("Rock", Offer(game));
        Assert.Equal(("0/4 Colorless Artifact Creature Wall", true), (Looks(game, rock), Has(game, rock, "Defender")));
        Page(game);
        var dino = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3 Green Creature Dinosaur", true, true), (Looks(game, dino), Has(game, dino, "Trample"), Has(game, dino, "Haste")));
        Page(game);
        Shows(game, "Rock grave, Brick grave, Golem field, tokens 1");
        Assert.False(Has(game, dino, "Haste"));
        Assert.Equal(("Colorless Land", "G"), (Looks(game, it), TapsFor(game, it)));
        Lay(game, "Rex 5/5 Dinosaur, their Raptor 1/1 Dinosaur");
        Assert.Equal("GG", Taps(game, it, "G"));
        ObjectId[] grave = Lay(game, "grave Dead 2/2 Dinosaur, grave Bear 2/2, 2 grave Opt");
        Assert.False(MayPlay(game, grave[1], "{1}{G}"));
        Assert.True(MayPlay(game, grave[0], "{1}{G}"));
        PlayFrom(game, grave[0], "{1}{G}", way: Escape);
        Shows(game, "Dead field, graveyard 0");
        Assert.Equal(Zone.Exile, In(game, grave[1]));
    }

    [Fact]
    public void Welcome_to_lets_the_artifact_go_when_it_leaves()
    {
        var game = Open();
        var rock = Lay(game, "their Rock is Artifact {1}")[0];
        var it = Play(game, "Welcome to . . . // Jurassic Park", "{1}{G}{G}");
        Next(game, P1);
        Assert.Equal("0/4 Colorless Artifact Creature Wall", Looks(game, rock));
        Dies(game, it);
        Assert.Equal("Colorless Artifact", Looks(game, rock));
    }

    [Fact]
    public void The_Horus_Heresy_borrows_a_creature_draws_for_it_and_has_each_choose_one_to_die()
    {
        var game = Open(new Do("Foe"), new Do("Mine"));
        Lay(game, "their Foe 1/1, their legendary Hero 3/3, their Other 1/1, Mine 1/1, Own 1/1");
        Play(game, "The Horus Heresy", "{3}{U}{B}{R}");
        Assert.Equal("Foe,Other", Offer(game));
        Shows(game, "Foe mine, hand 0");
        Page(game);
        Shows(game, "hand 1");
        Tell(game, "Hero");
        Page(game);
        Shows(game, "Hero grave, Mine grave, Own field, Foe field, Foe theirs, Other field, The Horus Heresy grave");
    }

    [Fact]
    public void Urzas_Saga_makes_mana_then_constructs_then_finds_a_cheap_artifact()
    {
        var game = Open(new Do("Sol Ring"));
        Put(game, "Sol Ring", P0, Zone.Library);
        var it = PlayLand(game, "Urza's Saga");
        Assert.True(Now(game, it).Types.SetEquals(["Enchantment", "Land"]) && Now(game, it).Subtypes.Contains("Saga"));
        Assert.Equal("C", TapsFor(game, it));
        Assert.False(Offered(game, it, "{2}", "construct"));
        Page(game);
        Pay(game, it, "{2}{T}", "construct");
        var construct = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Colorless Artifact Creature Construct", Looks(game, construct));
        Lay(game, "Rock is Artifact, their Rock is Artifact");
        Assert.Equal(("2/2", "C"), (PT(game, construct), TapsFor(game, it)));
        Page(game);
        Shows(game, "Sol Ring field, Urza's Saga grave");
        Assert.Equal("3/3", PT(game, construct));
    }

    [Theory]
    [InlineData("top Elf 1/1 Elf", "Elf", true, "field")]
    [InlineData("grave Elf 1/1 Elf", "Elf", true, "field")]
    [InlineData("top Tyvar Kell", "Tyvar Kell", true, "field")]
    [InlineData("top Elf 1/1 Elf", "Elf", false, "grave")]
    [InlineData("top Ape 1/1", "Ape", true, "grave")]
    public void Harald_Unites_the_Elves_mills_three_and_raises_an_Elf_or_Tyvar(string board, string name, bool yes, string after)
    {
        var game = Open(new Do(yes: yes));
        Lay(game, board);
        var library = Library(game);
        Play(game, "Harald Unites the Elves", "{2}{B}{G}");
        Shows(game, $"{name} {after}, library {library - 3}");
    }

    [Fact]
    public void Harald_Unites_the_Elves_strengthens_Elves_and_weakens_a_foe_for_each_that_attacks()
    {
        var game = Open(new Do("Foe"));
        ObjectId[] laid = Lay(game, "Elf 1/1 Elf, Ape 1/1, their Foe 3/3, their Theirs 1/1 Elf");
        Play(game, "Harald Unites the Elves", "{2}{B}{G}");
        Page(game);
        Shows(game, "Elf x1, Ape x0, Theirs x0");
        Page(game);
        var late = Lay(game, "Late 1/1 Elf")[0];
        Attacks(game, laid[0], laid[1], late);
        Shows(game, "Foe 1/1, Late x0");
        Next(game, P1);
        Shows(game, "Foe 3/3");
    }

    [Fact]
    public void The_Ravens_Warning_brings_a_bird_tells_of_their_hand_and_fetches_a_card_from_outside()
    {
        var game = Open(new Do("Ace|Forest"));
        ObjectId[] laid = Lay(game, "Ape 1/1, their hand Shock, outside Ace is Instant");
        Play(game, "The Raven's Warning", "{1}{W}{U}");
        var bird = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 Blue Creature Bird", true, 22), (Looks(game, bird), Has(game, bird, "Flying"), Life(game)));
        Page(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [laid[0]]);
        Shows(game, "hand 0");
        Assert.DoesNotContain(P0, game.State.Object(laid[1]).KnownTo ?? []);
        var wings = Put(game, Creature("Wings") with { Keywords = ["Flying"] }, P0);
        Fight(game, [bird, wings]);
        Shows(game, "hand 1");
        Assert.True(game.State.Object(laid[1]).IsKnownTo(P0));
        Page(game);
        Assert.Equal("Ace", NameOf(game, TargetRef.Of(game.P0().Library[0])));
        Shows(game, "hand 1");
    }

    [Fact]
    public void The_Bloodsky_Massacre_makes_a_Berserker_that_draws_and_gives_lasting_mana()
    {
        var game = Open();
        var ape = Lay(game, "Ape 1/1, their Foe 1/1 Berserker")[0];
        var it = Play(game, "The Bloodsky Massacre", "{1}{B}{R}");
        var demon = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/3 Red Creature Berserker Demon", true), (Looks(game, demon), Has(game, demon, "Menace")));
        Page(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [ape, demon]);
        Shows(game, "hand 1, life 19");
        game.Emit(new Untapped(demon));
        Lay(game, "Late 1/1 Berserker");
        Lore(game, it);
        Assert.Equal("RR", InPool(game));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Combat(game, Step.BeginCombat, []);
        Assert.Equal("RR", InPool(game));
        Attacks(game, demon);
        Shows(game, "hand 1, life 19");
    }

    [Fact]
    public void Thunder_of_Unity_draws_and_drains_for_each_creature_that_enters()
    {
        var game = Open();
        Play(game, "Thunder of Unity", "{R}{W}{B}");
        Assert.Equal(("18:20", 2), (Lives(game), Hand(game)));
        Buy(game, "Ape 1/1", "{1}{G}");
        Assert.Equal("18:20", Lives(game));
        foreach (var lives in new[] { "20:18", "22:16" })
        {
            Page(game);
            Buy(game, "Ape 1/1", "{1}{G}");
            Buy(game, "Rock is Artifact", "{2}");
            Buy(game, "Theirs is Instant {1}", "{1}", P1);
            Lay(game, "their Foe 1/1");
            Lay(game, "token Bee 1/1");
            Assert.Equal(lives, Lives(game));
        }
    }

    [Fact]
    public void Tamiyo_Meets_the_Story_Circle_weakens_attackers_trades_cards_for_clues_and_shuffles_three_away()
    {
        var game = Open(new Do("Junk"));
        var foe = Lay(game, "their Foe 3/3, Mine 3/3, hand Junk is Instant, hand Junk is Instant, hand Keep is Instant, grave Opt, grave Shock, grave Ape 1/1, their grave Bee 1/1")[0];
        Play(game, "Tamiyo Meets the Story Circle", "{1}{U}");
        Turn(game, P1);
        Fight(game, [foe]);
        Shows(game, "life 19, Foe 1/3");
        Turn(game, P0);
        Shows(game, "Foe 3/3");
        Combat(game, Step.Main1, []);
        Assert.Equal(("Keep", 4), (HandOf(game), Tokens(game).Count(x => x.Card.Subtypes.Contains("Clue"))));
        Attacks(game, Id(game, "Mine"));
        Shows(game, "Mine 3/3");
        EndOfCombat(game);
        Tell(game, "Opt|Shock|Ape|Junk");
        Page(game);
        Assert.Equal("Junk,Junk,Tamiyo Meets the Story Circle", GraveOf(game));
        Shows(game, "library 43, Bee grave");
    }

    [Fact]
    public void The_Brothers_War_makes_Powerstones_sets_all_on_each_other_and_burns_twice()
    {
        var game = Open(new Do("P0|P1"));
        Lay(game, "Mine 1/1, their Foe 1/4, their Other 1/1");
        Play(game, "The Brothers' War", "{3}{R}");
        Assert.Equal("Colorless Artifact Powerstone; Colorless Artifact Powerstone", Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
        Turn(game, P1);
        Turn(game, P0);
        Combat(game, Step.Main1, []);
        Assert.Equal("Mine", Attacks(game));
        EndOfCombat(game);
        Turn(game, P1);
        Assert.Equal("Foe,Other", Attacks(game));
        EndOfCombat(game);
        Lay(game, "Rock is Artifact, their Stone is Artifact");
        Next(game, P0, Step.Upkeep);
        Tell(game, "P1|Foe");
        Combat(game, Step.Main1, []);
        Shows(game, "their life 17, Foe damage=3, life 20, Other field");
        Assert.Equal("", Attacks(game));
    }

    [Fact]
    public void Medomais_Prophecy_draws_for_the_spell_it_named_and_shows_the_top_cards()
    {
        var game = Open(new Do("P1"));
        Play(game, "Medomai's Prophecy", "{1}{U}");
        Assert.Equal(2, game.Log.OfType<Scryed>().Single() is var scry ? scry.Top.Count + scry.Bottom.Count : 0);
        Of(game).Names = "Shock";
        Page(game);
        Page(game);
        Buy(game, "Zap is Instant {1}", "{1}");
        Shows(game, "hand 0");
        Buy(game, "Shock", "{R}");
        Shows(game, "hand 2");
        Buy(game, "Shock", "{R}");
        Shows(game, "hand 2, library 38");
        ObjectId[] tops = Lay(game, "top Opt, their top Ape 1/1, their top Bee 1/1");
        Page(game);
        Assert.Equal((true, false, true, false), (game.State.Object(tops[0]).IsKnownTo(P0), game.State.Object(tops[1]).IsKnownTo(P0), game.State.Object(tops[2]).IsKnownTo(P0), game.State.Object(tops[2]).IsKnownTo(P1)));
        Shows(game, "Opt top, Bee top, Medomai's Prophecy grave");
    }

    [Fact]
    public void One_Ring_to_Rule_Them_All_tempts_mills_kills_and_drains()
    {
        var game = Open(new Do("Mine"));
        Lay(game, "Mine 2/2, Other 3/3, their Foe 1/1, their legendary Hero 1/1, their grave Ape 1/1, grave Bee 1/1");
        Play(game, "One Ring to Rule Them All", "{2}{B}{B}");
        Shows(game, "library 38, their library 38, graveyard 3, their graveyard 3");
        Page(game);
        Shows(game, "Mine field, Other grave, Foe grave, Hero field, One Ring to Rule Them All field");
        Page(game);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Old_Fat_Spider_Cant_See_Me_hides_a_creature_and_dulls_another_while_it_stays()
    {
        var game = Open(new Do("Foe|Mine"));
        ObjectId[] laid = Lay(game, "Mine 1/9, their Foe 3/3, their Other 1/1");
        Play(game, "Old Fat Spider Can't See Me", "{2}{U}");
        Assert.Equal("Mine", Offer(game));
        Next(game, P1);
        Shows(game, "Mine +Hexproof, Foe -Hexproof");
        Page(game);
        Hit(game, laid[1], laid[0], 3);
        Hit(game, laid[1], P0, 3);
        Hit(game, laid[2], laid[0], 1);
        Shows(game, "life 20, Mine damage=1, hand 0");
        Page(game);
        Shows(game, "hand 1, Mine +Hexproof");
        Hit(game, laid[1], P0, 3);
        Shows(game, "life 20");
        Page(game);
        Shows(game, "hand 2, Old Fat Spider Can't See Me grave, Mine -Hexproof");
        Hit(game, laid[1], P0, 3);
        Shows(game, "life 17");
    }

    [Fact]
    public void Vault_12_The_Necropolis_irradiates_all_raises_mutants_and_strengthens_them()
    {
        var game = Open();
        Lay(game, "Ghoul 1/1 Zombie, Freak 1/1 Mutant, Ape 1/1, their Foe 1/1 Zombie");
        Play(game, "Vault 12: The Necropolis", "{4}{B}{B}");
        Assert.Equal((3, 3), (Rad(game, P0), Rad(game, P1)));
        Page(game);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("2/2 Black Creature Mutant Zombie", 6)), Made(game));
        Page(game);
        Shows(game, "Ghoul x2, Freak x2, Ape x0, Foe x0");
        Assert.All(Tokens(game), x => Assert.Equal(2, Counters(game, x.Id)));
    }

    static int Rad(Game game, PlayerId who) => game.State.Player(who).CountersOf("rad");

    [Fact]
    public void The_Caves_of_Androzani_stuns_two_adds_counters_and_finds_a_Doctor()
    {
        var game = Open(new Do("Foe|Idle|Mine|The Tenth Doctor"));
        Put(game, "The Tenth Doctor", P0, Zone.Library);
        ObjectId[] laid = Lay(game, "their tapped Foe 1/1, their tapped Idle 1/1, their Awake 1/1, Mine 1/1, their Rock is Artifact");
        Count(game, laid[3], "+1/+1", 1);
        Play(game, "The Caves of Androzani", "{3}{W}");
        Assert.Equal("Foe,Idle", Offer(game));
        Shows(game, "Foe stun=2, Idle stun=2, Awake stun=0");
        Page(game);
        Shows(game, "Foe stun=3, Idle stun=3, Mine x2, Awake stun=0, The Caves of Androzani lore=2");
        Tell(game, new Do("The Tenth Doctor", yes: false, number: 0, few: true));
        Page(game);
        Shows(game, "Foe stun=3, Mine x2");
        Page(game);
        Assert.Equal("The Tenth Doctor", HandOf(game));
    }

    [Fact]
    public void The_Apprentices_Folly_copies_creatures_and_gives_up_all_Reflections()
    {
        var game = Open(new Do("Hero"));
        Lay(game, "legendary Hero 2/2 Human, Ape 1/1, token Bee 1/1, Mirror 1/1 Reflection, their Foe 1/1 Reflection");
        Play(game, "The Apprentice's Folly", "{2}{U}{R}");
        Assert.Equal("Ape,Hero,Mirror", Offer(game));
        var copy = Tokens(game).Single(x => x.Card.Name == "Hero").Id;
        Assert.Equal(("2/2 Green Creature Human Reflection", false, true), (Looks(game, copy), Now(game, copy).Supertypes.Contains("Legendary"), Has(game, copy, "Haste")));
        Shows(game, "Hero field");
        Tell(game, "Hero|Ape");
        Page(game);
        Assert.Equal("Ape,Mirror", Offer(game));
        Shows(game, "tokens 3");
        Page(game);
        Shows(game, "tokens 1, Mirror grave, Foe field");
        Assert.Equal((1, 1), (On(game, "Hero"), On(game, "Ape")));
    }

    [Theory]
    [InlineData("Ape", true, 3)]
    [InlineData("Clue", true, 2)]
    [InlineData("Charm", false, 1)]
    public void In_the_Pale_Moonlight_takes_a_creature_investigates_and_raises_Romulans(string gives, bool yes, int tokens)
    {
        var game = Open(new Do(gives, yes: yes), new Do("Runt|Foe"));
        Lay(game, "their token Runt 1/1, their Foe 1/1, their Other 1/1, Ape 1/1, Charm is Enchantment");
        Play(game, "In the Pale Moonlight", "{3}{B}{B}");
        Shows(game, "Foe grave, Other field, their tokens 1, Ape field");
        Page(game);
        Assert.Equal("Colorless Artifact Clue", Made(game));
        Page(game);
        Shows(game, $"tokens {tokens}, Ape {(gives == "Ape" ? "grave" : "field")}, Charm field");
        Assert.Equal(yes ? 2 : 0, Made(game).Split("; ").Count(x => x == "2/2 Black Creature Romulan"));
    }

    [Theory]
    [InlineData("Halvar, God of Battle // Sword of the Realms")]
    [InlineData("Short Sword")]
    public void Forging_the_Tyrite_Sword_makes_treasures_and_finds_Halvar_or_an_Equipment(string found)
    {
        var game = Open(new Do("Sol Ring|" + found));
        foreach (var name in new[] { "Sol Ring", "Short Sword", "Halvar, God of Battle // Sword of the Realms" })
            Put(game, name, P0, Zone.Library);
        Play(game, "Forging the Tyrite Sword", "{1}{R}{W}");
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Page(game);
        Shows(game, "tokens 2, hand 0");
        Page(game);
        Assert.Equal(found, game.State.Object(Assert.Single(game.P0().Hand)).Card.Name);
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.SequenceEqual(game.P0().Hand));
    }

    [Fact]
    public void Origin_of_Spider_Man_makes_a_spider_and_a_legendary_hero()
    {
        var game = Open(new Do("Ape"));
        var ape = Lay(game, "Ape 1/1, their Foe 1/1")[0];
        Play(game, "Origin of Spider-Man", "{1}{W}");
        Assert.Equal(("2/1 Green Creature Spider", true), (Made(game), Has(game, Tokens(game)[0].Id, "Reach")));
        Page(game);
        Assert.Equal("Ape,Spider", Offer(game));
        Assert.Equal(("2/2 Green Creature Bear Hero Spider", 1, true), (Looks(game, ape), Counters(game, ape), Now(game, ape).Supertypes.Contains("Legendary")));
        Page(game);
        Shows(game, "Ape +DoubleStrike");
        Next(game, P1);
        Shows(game, "Ape -DoubleStrike");
        Assert.Equal("2/2 Green Creature Bear Hero Spider", Looks(game, ape));
    }

    [Fact]
    public void Ascent_of_the_Worthy_turns_damage_to_one_creature_and_raises_an_Angel()
    {
        var game = Open(new Do("Tank"));
        ObjectId[] laid = Lay(game, "Mine 1/1, Tank 1/9, their Foe 1/1, their Other 1/5, grave Ape 2/2");
        Play(game, "Ascent of the Worthy", "{1}{W}{B}");
        Next(game, P1);
        Hit(game, laid[2], laid[0], 3);
        Hit(game, laid[0], laid[3], 1);
        Hit(game, laid[2], P0, 1);
        Shows(game, "Mine damage=0, Tank damage=3, Other damage=1, life 19");
        Tell(game, "Mine");
        Page(game);
        Hit(game, laid[2], laid[1], 1);
        Shows(game, "Mine grave, Tank damage=0");
        Hit(game, laid[2], laid[1], 1);
        Shows(game, "Tank damage=1");
        Tell(game, "Ape");
        Page(game);
        Assert.Equal(("2/2 Green Creature Angel Bear Warrior", true, 1), (Looks(game, laid[4]), Has(game, laid[4], "Flying"), Counters(game, laid[4], "flying")));
    }

    [Fact]
    public void An_Unearthly_Child_finds_a_Doctor_a_companion_or_a_Vehicle_each_time()
    {
        var game = Open();
        foreach (var name in new[] { "Smuggler's Copter", "Shock", "Sarah Jane Smith", "The Tenth Doctor", "Opt", "Ornithopter" })
            Top(game, name);
        Play(game, "An Unearthly Child", "{1}{U}{U}");
        Assert.Equal("The Tenth Doctor", HandOf(game));
        Assert.Equal("Opt,Ornithopter", string.Join(",", game.P0().Library.TakeLast(2).Select(x => game.State.Object(x).Card.Name).Order()));
        Page(game);
        Assert.Equal("Sarah Jane Smith,The Tenth Doctor", HandOf(game));
        Page(game);
        Assert.Equal("Sarah Jane Smith,Smuggler's Copter,The Tenth Doctor", HandOf(game));
        Shows(game, "Shock bottom, library 43");
    }

    [Fact]
    public void The_Dragon_Kami_Reborn_hides_cards_that_its_Egg_hatches()
    {
        var game = Open(new Do("Ape"));
        ObjectId[] laid = Lay(game, "top Zap is Instant, top Bee 1/1 {5}{G}, top Cow 1/1, top Ape 7/7 {7}{G}, top Opt, top Shock, exiled Elsewhere 1/1");
        var it = Play(game, "The Dragon-Kami Reborn // Dragon-Kami's Egg", "{2}{G}");
        Assert.Equal((22, Zone.Exile, true, 1, true, false), (Life(game), In(game, laid[3]), game.State.Object(laid[3]).FaceDown, Counters(game, laid[3], "hatching"), game.State.Object(laid[3]).IsKnownTo(P0), game.State.Object(laid[3]).IsKnownTo(P1)));
        Assert.Equal("Opt,Shock", string.Join(",", game.P0().Library.TakeLast(2).Select(x => game.State.Object(x).Card.Name).Order()));
        Tell(game, "Bee");
        Page(game);
        Shows(game, "life 24, library 44");
        Assert.Equal("Cow,Zap", string.Join(",", game.P0().Library.TakeLast(2).Select(x => game.State.Object(x).Card.Name).Order()));
        Assert.Equal((Zone.Exile, 1), (In(game, laid[1]), Counters(game, laid[1], "hatching")));
        Page(game);
        Assert.Equal("0/1 Green Creature Enchantment Egg", Looks(game, it));
        Dies(game, Lay(game, "Mine 1/1")[0]);
        Assert.Equal(Zone.Exile, In(game, laid[3]));
        Tell(game, new Do(no: "Cast Bee"));
        Dies(game, Lay(game, "Wyrm 1/1 Dragon")[0]);
        Assert.Equal((Zone.Battlefield, Zone.Exile, Zone.Exile), (In(game, laid[3]), In(game, laid[1]), In(game, laid[6])));
        Tell(game, "Bee");
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, laid[1]));
    }

    [Theory]
    [InlineData("library", "Insect|Ape", 3, "field")]
    [InlineData("grave", "Insect|Ape", 3, "field")]
    [InlineData("grave", "Mine|Ape", 1, "grave")]
    public void The_Hunger_Tide_Rises_trades_creatures_for_a_greater_one(string where, string wants, int sacrificed, string after)
    {
        var game = Open(new Do(wants));
        var zone = where == "library" ? Zone.Library : Zone.Graveyard;
        var (ape, big) = (Put(game, Card("Ape 9/9 {2}{G}"), P0, zone), Put(game, Card("Big 9/9 {3}{G}"), P0, zone));
        Lay(game, "Mine 1/1");
        Play(game, "The Hunger Tide Rises", "{2}{G}");
        Assert.Equal("1/1 Black Green Creature Insect", Made(game));
        Page(game);
        Page(game);
        Shows(game, "tokens 3");
        Page(game);
        Assert.Equal((after == "field" ? Zone.Battlefield : Zone.Graveyard, zone), (In(game, ape), In(game, big)));
        Shows(game, $"tokens {(sacrificed == 3 ? 0 : 3)}, Mine {(sacrificed == 3 ? "field" : "grave")}");
    }

    [Theory]
    [InlineData("grave Rock is Artifact, grave Opt", "Rock")]
    [InlineData("grave Opt, their grave Rock is Artifact", "Forest")]
    public void Inventive_Iteration_bounces_returns_an_artifact_or_draws(string grave, string hand)
    {
        var game = Open(new Do("Foe"));
        Lay(game, "their Foe 1/1, their Stone is Artifact, " + grave);
        var it = Play(game, "Inventive Iteration // Living Breakthrough", "{3}{U}");
        Assert.Equal("Foe", Offer(game));
        Shows(game, "Foe hand, hand 0");
        Page(game);
        Assert.Equal(hand, HandOf(game));
        Page(game);
        Assert.Equal(("3/3 Blue Creature Enchantment Moonfolk", true), (Looks(game, it), Has(game, it, "Flying")));
        ObjectId[] theirs = Lay(game, "their hand Two is Instant {1}{W}, their hand Three is Instant {2}{W}");
        Assert.True(MayPlay(game, theirs[0], "{1}{W}", P1));
        Buy(game, "Zap is Instant {2}", "{2}");
        Next(game, P1);
        Assert.Equal((false, true), (MayPlay(game, theirs[0], "{1}{W}", P1), MayPlay(game, theirs[1], "{2}{W}", P1)));
        Next(game, P0);
        Assert.True(MayPlay(game, theirs[0], "{1}{W}", P1));
    }

    [Theory]
    [InlineData("Ape", "+1/+1", 1)]
    [InlineData("Jace Beleren", "loyalty", 4)]
    public void Elspeth_Conquers_Death_exiles_taxes_and_raises(string raised, string counter, int count)
    {
        var game = Open(new Do("Cheap|Dear", says: counter));
        ObjectId[] laid = Lay(game, "their Dear is Artifact {3}, their Cheap is Artifact {2}, their hand Zap is Instant {1}, their hand Beast 1/1 {1}, grave Ape 1/1, grave Jace Beleren, grave Opt, hand Mine is Instant {1}");
        Play(game, "Elspeth Conquers Death", "{3}{W}{W}");
        Assert.Equal("Dear", Offer(game));
        Shows(game, "Dear exile");
        Page(game);
        Next(game, P1);
        Assert.Equal((false, true, true), (MayPlay(game, laid[2], "{2}", P1), MayPlay(game, laid[2], "{3}", P1), MayPlay(game, laid[3], "{1}", P1)));
        Assert.True(MayPlay(game, laid[7], "{1}"));
        Next(game, P0, Step.Upkeep);
        Assert.True(MayPlay(game, laid[2], "{1}", P1));
        Tell(game, new Do(raised, says: counter));
        Combat(game, Step.Main1, []);
        Assert.Equal("Ape,Jace Beleren", Offer(game));
        Assert.Equal((Zone.Battlefield, count), (In(game, Id(game, raised)), Counters(game, Id(game, raised), counter)));
    }

    [Fact]
    public void World_War_Hulk_frees_a_creature_spell_grows_and_doubles()
    {
        var game = Open(new Do("Mine"));
        ObjectId[] laid = Lay(game, "Mine 2/3, hand Blue 1/1 {U}, hand Green 1/1 {5}{G}, hand Red 1/1 {5}{R}");
        Play(game, "World War Hulk", "{3}{G}{G}");
        Assert.Equal((false, true, true), (MayPlay(game, laid[1], ""), MayPlay(game, laid[2], ""), MayPlay(game, laid[3], "")));
        PlayFrom(game, laid[2], "");
        Assert.False(MayPlay(game, laid[3], ""));
        Page(game);
        Shows(game, "Mine 5/6");
        Page(game);
        Shows(game, "Mine 10/12, Mine +Trample");
        Next(game, P1);
        Shows(game, "Mine 5/6, Mine -Trample");
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(1, 0)]
    public void Waking_the_Trolls_takes_lands_and_counts_the_difference(int mine, int trolls)
    {
        var game = Open(new Do("Swamp"));
        Lay(game, "their Swamp, their 2 Plains");
        Play(game, "Waking the Trolls", "{4}{R}{G}");
        Shows(game, "Swamp grave");
        Lay(game, $"{mine - 1} Forest");
        Page(game);
        Shows(game, "Swamp field, Swamp mine");
        Tell(game, "P1");
        Page(game);
        Assert.Equal(trolls, Tokens(game).Count);
        if (trolls > 0)
            Assert.Equal(("4/4 Green Creature Troll Warrior", true), (Looks(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Trample")));
    }

    [Fact]
    public void Kang_Dynasty_taps_and_goads_draws_for_their_blows_and_lifts_a_creature()
    {
        var game = Open(new Do("Foe"));
        ObjectId[] laid = Lay(game, "Mine 1/1, their Foe 1/1, their Other 1/1, their Third 1/1");
        Play(game, "Kang Dynasty", "{3}{U}");
        Shows(game, "Foe tapped, Other untapped");
        Turn(game, P1);
        Fight(game, [laid[2]]);
        Shows(game, "life 18, hand 1");
        Tell(game, "Other");
        Page(game);
        Shows(game, "Other tapped");
        Tell(game, "Mine");
        Page(game);
        Shows(game, "Mine 2/2");
        Attacks(game, laid[0]);
        Assert.Equal("", Blocks(game, (laid[3], laid[0])));
        Next(game, P1);
        Shows(game, "Mine 1/1");
    }

    [Theory]
    [InlineData(1, 7)]
    [InlineData(20, 0)]
    public void Heaven_Sent_comes_again_until_the_opponent_is_dead(int life, int drawn)
    {
        var game = Open();
        var it = Play(game, "Heaven Sent", "{U}{R}");
        Assert.Equal("Colorless Artifact Clue", Made(game));
        Page(game);
        Shows(game, "tokens 2");
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new CountersChanged(it, "lore", 1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal((life - 1, drawn), (Life(game, P1), Hand(game)));
        if (drawn > 0)
            return;
        Settle(game);
        Assert.Equal((Zone.Exile, false), (In(game, it), MayPlay(game, it, "{U}")));
        PlayFrom(game, it, "{U}{R}");
        Shows(game, "Heaven Sent field, tokens 3");
    }

    [Theory]
    [InlineData("top Charm is Enchantment, top Rock is Artifact", "Charm")]
    [InlineData("top Rock is Artifact", "")]
    public void Terra_Magical_Adept_mills_five_and_keeps_an_enchantment(string tops, string hand)
    {
        var game = Open(new Do("Rock|Charm"));
        Lay(game, "grave Early is Enchantment");
        Lay(game, tops);
        var library = Library(game);
        Play(game, "Terra, Magical Adept // Esper Terra", "{1}{R}{G}");
        Assert.Equal((hand, 6 - (hand == "" ? 0 : 1), 5), (HandOf(game), game.P0().Graveyard.Count, library - Library(game)));
    }

    [Fact]
    public void Esper_Terra_copies_enchantments_for_a_turn_and_returns_with_mana_of_all_colors()
    {
        var game = Open(new Do("Charm"));
        var it = Put(game, "Terra, Magical Adept // Esper Terra");
        Lay(game, "Charm is Enchantment, their Foreign is Enchantment");
        OnlyAsASorcery(game, it, "{4}{R}{G}");
        Pay(game, it, "{4}{R}{G}{T}");
        Assert.Equal(("6/6 Red Green Creature Enchantment Saga Wizard", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal("Charm", Offer(game));
        var copy = Assert.Single(Tokens(game));
        Assert.Equal(("Charm", true), (copy.Card.Name, Has(game, copy.Id, "Haste")));
        Begin(game, Step.End);
        Shows(game, "tokens 0, Charm field");
        Lay(game, "Forging the Tyrite Sword");
        game.MoveToZone(Tokens(game)[0].Id, Zone.Exile);
        Settle(game);
        Put(game, "Short Sword", P0, Zone.Library);
        Tell(game, "Forging the Tyrite Sword|Short Sword");
        Page(game);
        // Two from the copy, which goes through all its chapters, and one from the Saga copied, in its second.
        Assert.Equal(("Colorless Artifact Treasure; Colorless Artifact Treasure; Colorless Artifact Treasure", "Short Sword"), (Made(game), HandOf(game)));
        Tell(game, "Charm");
        Page(game);
        Shows(game, "tokens 4");
        Lore(game, it);
        Assert.Equal(("WWUUBBRRGG", "4/2"), (InPool(game), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Armor_Wars_draws_for_artifacts_makes_them_cheaper_and_burns(bool yes)
    {
        var game = Open(new Do("P1", yes: yes));
        Lay(game, "Rock is Artifact {2}, Big is Artifact {5}, Charm is Enchantment {7}, their Huge is Artifact {9}");
        Play(game, "Armor Wars", "{2}{U}{R}");
        Shows(game, yes ? "hand 2, their hand 1" : "hand 0, their hand 0");
        Page(game);
        ObjectId[] held = Lay(game, "hand Cog is Artifact {2}, hand Zap is Instant {2}");
        Assert.Equal((true, false), (MayPlay(game, held[0], "{1}"), MayPlay(game, held[1], "{1}")));
        Page(game);
        Assert.Equal("20:15", Lives(game));
        Assert.False(MayPlay(game, held[0], "{1}"));
    }

    [Theory]
    [InlineData(true, "Forest,Forest,Keep", "grave")]
    [InlineData(false, "Junk,Keep", "hand")]
    public void Origin_of_Thor_trades_a_card_grows_a_creature_and_strikes(bool yes, string hand, string junk)
    {
        var game = Open(new Do("Junk|Mine", yes: yes));
        Lay(game, "hand Junk is Instant, hand Keep is Instant, Mine 1/1, their Foe 1/1");
        Play(game, "Origin of Thor", "{2}{R}");
        Assert.Equal(hand, HandOf(game));
        Shows(game, "Junk " + junk);
        Page(game);
        Buy(game, "Zap is Instant {1}", "{1}");
        Buy(game, "Ape 1/1", "{1}{G}");
        Shows(game, "Mine x2");
        Page(game);
        Assert.Equal("20:17", Lives(game));
        Buy(game, "Zap is Instant {1}", "{1}");
        Shows(game, "Mine x2");
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void The_Legend_of_Yangchen_exiles_two_and_shares_three_cards(bool yes, int drawn)
    {
        var game = Open(new Do("Cheap|Big|P1", yes: yes), new Do("Mine|Vast"));
        Lay(game, "Mine is Artifact {5}, their Big is Artifact {3}, their Cheap is Artifact {2}, their Vast is Artifact {8}, their Dear is Artifact {4}");
        Play(game, "The Legend of Yangchen // Avatar Yangchen", "{3}{W}{W}");
        Shows(game, "Big exile, Vast exile, Cheap field, Dear field, Mine field");
        Page(game);
        Shows(game, $"hand {drawn}, their hand {drawn}");
    }

    [Fact]
    public void Avatar_Yangchen_airbends_with_the_second_spell()
    {
        var game = Open(new Do("Land|Avatar Yangchen|Dear"));
        var it = Told(game, "The Legend of Yangchen // Avatar Yangchen");
        ObjectId[] laid = Lay(game, "their Dear is Artifact {4}, their tapped Forest");
        Assert.Equal(("4/5 Colorless Creature Avatar", true), (Looks(game, it), Has(game, it, "Flying")));
        Buy(game, "Zap is Instant {1}", "{1}");
        Buy(game, "Theirs is Instant {1}", "{1}", P1);
        Shows(game, "Dear field");
        Buy(game, "Zap is Instant {1}", "{1}");
        Assert.Equal("Dear", Offer(game));
        Shows(game, "Dear exile");
        Lay(game, "their Rock is Artifact");
        Buy(game, "Zap is Instant {1}", "{1}");
        Shows(game, "Rock field");
        Next(game, P1);
        Assert.Equal((false, false), (MayPlay(game, laid[0], "{1}", P1), MayPlay(game, laid[0], "{4}")));
        PlayFrom(game, laid[0], "{2}", P1);
        Shows(game, "Dear field, Dear theirs");
    }

    [Fact]
    public void The_City_on_the_Edge_of_Forever_phases_all_out_while_the_Human_stands()
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "Mine 1/1, their Foe 1/1, Rock is Artifact, Charm is Enchantment, their Forest");
        string Gone() => string.Join(",", laid.Select(x => game.State.Object(x)).Where(x => x.PhasedOut).Select(x => x.Card.Name));
        Play(game, "The City on the Edge of Forever", "{3}{W}{B}");
        Assert.Equal(("Mine,Foe,Rock", "0/1 White Creature Human"), (Gone(), Made(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Mine,Foe,Rock", Gone());
        Combat(game, Step.Main1, []);
        Shows(game, "hand 2, life 18, their life 18");
        Page(game);
        Shows(game, "tokens 0, life 23");
        Turn(game, P1);
        Assert.Equal("Mine,Rock", Gone());
        Turn(game, P0);
        Assert.Equal("", Gone());
    }

    [Fact]
    public void The_City_on_the_Edge_of_Forever_gives_no_life_without_a_token()
    {
        var game = Open();
        Play(game, "The City on the Edge of Forever", "{3}{W}{B}");
        Dies(game, Tokens(game)[0].Id);
        Page(game);
        Lay(game, "Mine 1/1");
        Page(game);
        Shows(game, "life 18, Mine field");
    }

    [Theory]
    [InlineData(true, "grave", "exile")]
    [InlineData(false, "hand", "library")]
    public void Ral_and_the_Implicit_Maze_burns_lends_and_makes_a_Spellgorger_Weird(bool yes, string junk, string tops)
    {
        var game = Open(new Do("Junk", yes: yes));
        ObjectId[] laid = Lay(game, "Mine 1/3, their Foe 1/3, their Tezzeret the Seeker, top Shock, top Opt, hand Junk is Instant");
        var loyalty = Counters(game, laid[2], "loyalty");
        Play(game, "Ral and the Implicit Maze", "{3}{R}{R}");
        Shows(game, $"Mine damage=0, Foe damage=2, Tezzeret the Seeker loyalty={loyalty - 2}, life 20, their life 20");
        Page(game);
        Shows(game, $"Junk {junk}, Shock {tops}, Opt {tops}");
        Assert.Equal(yes, MayPlay(game, laid[3], "{R}"));
        Page(game);
        Assert.Equal(yes, MayPlay(game, laid[3], "{R}"));
        var weird = Assert.Single(Tokens(game));
        Assert.Equal(("Spellgorger Weird", "2/2 Red Creature Weird", 3), (weird.Card.Name, Looks(game, weird.Id), weird.Card.ManaCost.ManaValue));
        Buy(game, "Zap is Instant {1}", "{1}");
        Buy(game, "Ape 1/1", "{1}{G}");
        Assert.Equal(1, Counters(game, weird.Id));
        Next(game, P1);
        Next(game, P0);
        Assert.False(MayPlay(game, laid[3], "{R}"));
    }

    [Theory]
    [InlineData("Jace Beleren", true, "hand")]
    [InlineData("Jace Beleren", false, "top")]
    [InlineData("Shock", true, "top")]
    public void Urza_Assembles_the_Titans_scries_four_and_takes_a_planeswalker(string top, bool yes, string after)
    {
        var game = Open(new Do(yes: yes, number: 1, few: true));
        Lay(game, "top " + top);
        Play(game, "Urza Assembles the Titans", "{3}{W}{W}");
        Assert.Equal(4, game.Log.OfType<Scryed>().Single() is var scry ? scry.Top.Count + scry.Bottom.Count : 0);
        Assert.Equal((after == "hand" ? top : "", 1), (HandOf(game), Counters(game, Id(game, "Urza Assembles the Titans"), "lore")));
        Assert.Equal(yes, game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(Id(game, top))));
    }

    [Fact]
    public void Urza_Assembles_the_Titans_lands_a_planeswalker_and_doubles_their_uses()
    {
        var game = Open(new Do("Ugin, the Spirit Dragon|Jace Beleren", number: 2));
        Lay(game, "hand Ugin; the Spirit Dragon, hand Jace Beleren");
        Play(game, "Urza Assembles the Titans", "{3}{W}{W}");
        Shows(game, "Jace Beleren field");
        var jace = Id(game, "Jace Beleren");
        Loyal(game, jace, "[+2]");
        Assert.Empty(Abilities(game, jace));
        Page(game);
        Loyal(game, jace, "[+2]");
        Loyal(game, jace, "[+2]");
        Assert.Empty(Abilities(game, jace));
        Page(game);
        Loyal(game, jace, "[+2]");
        Assert.Empty(Abilities(game, jace));
    }

    [Theory]
    [InlineData("Master Warcraft", "{2}{R}{W}", false)]
    [InlineData("Rapid Fire", "{3}{W}", false)]
    [InlineData("Panic", "{R}", true)]
    public void Rapid_Fire_is_cast_before_the_first_blocks_of_a_turn_and_Panic_before_those_of_any_combat(string card, string mana, bool again)
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "Mine 2/2, their Foe 2/2, hand " + card);
        Combat(game, Step.BeginCombat, []);
        Assert.True(MayPlay(game, laid[2], mana));
        Attacks(game, laid[0]);
        Blocks(game);
        Assert.False(MayPlay(game, laid[2], mana));
        EndOfCombat(game);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(again, MayPlay(game, laid[2], mana));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.True(MayPlay(game, laid[2], mana));
    }

    [Theory]
    [InlineData("Nettling Imp", "", "attacks this turn")]
    [InlineData("Norritt", "", "attacks this turn")]
    [InlineData("Acidic Dagger", "{4}", "deals combat damage")]
    public void Nettling_Imp_Norritt_and_Acidic_Dagger_are_used_only_in_the_first_combat_of_a_turn(string card, string mana, string said)
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "their Foe 2/2, " + card);
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.True(Offered(game, laid[1], mana, said));
        Attacks(game, laid[0]);
        Blocks(game);
        EndOfCombat(game);
        Combat(game, Step.BeginCombat, []);
        Assert.False(Offered(game, laid[1], mana, said));
    }

    [Theory]
    [InlineData("Magus of the Will", "{2}{B}", "play lands and cast spells from your graveyard")]
    [InlineData("Bösium Strip", "{3}", "cast instant and sorcery spells from the top of your graveyard")]
    public void Magus_of_the_Will_and_Bösium_Strip_offer_their_abilities_in_their_own_words(string card, string mana, string said)
    {
        var game = Open(new Do("P1"));
        ObjectId[] laid = Lay(game, "grave Shock, " + card);
        Pay(game, laid[1], mana, said);
        PlayFrom(game, laid[0], "{R}");
        Shows(game, "Shock exile, their life 18");
    }

    [Theory]
    [InlineData("Goblin Electromancer", true)]
    [InlineData("Merfolk 2/1 {U}", false)]
    public void Behold_the_Multiverse_foretold_and_Alchemists_Greeting_for_madness_cost_less_by_Goblin_Electromancer(string helper, bool less)
    {
        var game = Open(new Do("Alchemist's Greeting|Foe"));
        ObjectId[] laid = Lay(game, $"hand Behold the Multiverse, hand Alchemist's Greeting, their Foe 4/4, {helper}");
        PlayFrom(game, laid[0], "{2}", way: ForetellExile);
        PlayFrom(game, Put(game, "Careful Study", P0, Zone.Hand), "{U}", settle: false);
        Pool(game, "{R}");
        Settle(game);
        Assert.Equal(less ? Zone.Graveyard : Zone.Battlefield, In(game, laid[2]));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((less, true), (MayPlay(game, laid[0], "{U}", way: Foretold), MayPlay(game, laid[0], "{1}{U}", way: Foretold)));
    }

    [Theory]
    [InlineData("Warden of Evos Isle", true)]
    [InlineData("Merfolk 2/1 {U}", false)]
    public void Baithook_Angler_disturbed_costs_less_by_Warden_of_Evos_Isle(string helper, bool less)
    {
        var game = Open();
        ObjectId[] laid = Lay(game, "grave Baithook Angler // Hook-Haunt Drifter, " + helper);
        Assert.Equal((less, true), (MayPlay(game, laid[0], "{U}"), MayPlay(game, laid[0], "{1}{U}")));
    }
}
