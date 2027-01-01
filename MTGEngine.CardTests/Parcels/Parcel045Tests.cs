using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 045: spells that do one thing, then another: destroy and proliferate, draw and discard, mill and count, pump and make unblockable.</summary>
public sealed class Parcel045Tests : CardPlay
{
    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Aura(string name = "Aurora", string cost = "{2}{W}") => Thing(name, cost, "Enchantment");

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2) => Body(name, power, toughness, "Golem", "{2}") with { Types = ["Artifact", "Creature"] };

    static CardDefinition Cart(string name = "Cart", string cost = "{3}") => Thing(name, cost, "Artifact") with { Subtypes = ["Vehicle"] };

    static CardDefinition Walker(string name = "Walker", string type = "", string cost = "{3}", int loyalty = 6) => Thing(name, cost, "Planeswalker") with { Subtypes = [.. type.Split(' ', StringSplitOptions.RemoveEmptyEntries)], Loyalty = loyalty };

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Graveyard);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Hand);

    static void Hold(Game game, PlayerId who, params CardDefinition[] cards)
    {
        foreach (var card in cards) Hold(game, card, who);
    }

    /// <summary>A creature that has just come.</summary>
    static ObjectId Fresh(Game game, CardDefinition card, PlayerId? who = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who ?? P0, who ?? P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, who ?? P0);
        return id;
    }

    /// <summary>Lands that are tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, PlayerId who, params string[] names)
    {
        ObjectId[] lands = [.. names.Select(x => Put(game, x, who))];
        foreach (var land in lands) game.Emit(new Tapped(land));
        return lands;
    }

    /// <summary>Puts these on top of a library, the first of them topmost.</summary>
    static ObjectId[] Stack(Game game, PlayerId who, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, who)).ToList().AsEnumerable().Reverse()];

    static string Name(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    static string Sorted(Game game, IEnumerable<ObjectId> ids) => string.Join("|", ids.Select(x => Name(game, x)).Order(StringComparer.Ordinal));

    static string InHand(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Hand);

    static string Graveyard(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Graveyard);

    static string Exiled(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Exile);

    static string Board(Game game, PlayerId? of = null) => Sorted(game, game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Id));

    /// <summary>The top cards of a library, the first topmost.</summary>
    static string OnTop(Game game, int count, PlayerId? of = null) => string.Join("|", game.State.Player(of ?? P0).Library.Take(count).Select(x => Name(game, x)));

    static IEnumerable<GameObject> Creatures(Game game) => game.State.Battlefield.Where(x => Now(game, x.Id).Types.Contains("Creature")).OrderBy(x => x.Card.Name, StringComparer.Ordinal);

    /// <summary>Every creature in play with its size: "Foe 2/2, Mine 3/3".</summary>
    static string Sizes(Game game) => string.Join(", ", Creatures(game).Select(x => $"{x.Card.Name} {PT(game, x.Id)}"));

    /// <summary>Every creature in play that has a keyword: "Foe|Mine".</summary>
    static string With(Game game, string keyword) => string.Join("|", Creatures(game).Where(x => Has(game, x.Id, keyword)).Select(x => x.Card.Name));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order(StringComparer.Ordinal));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>
    /// Answers each choice among objects and players with the next of its picks ("A|B" by name, "" for none, null for what <see cref="CardPlay.Do"/> would take),
    /// and keeps what was offered ("0-2 Foe|Mine") and what else was asked. A pick that isn't offered is left out.
    /// </summary>
    sealed class Player(Do by, string[] picks) : IDecisionMaker
    {
        readonly Queue<string> _picks = new(picks ?? []);

        public Do By { get; } = by;

        public string Typed { get; set; }

        public ChooseAttackers LastAttack { get; set; }

        public List<string> Offers { get; } = [];

        public List<string> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets x)
            {
                string Called(TargetRef c) => c.IsPlayer ? "P" + c.Player.Value.Value : state.Object(c.Object.Value).Card.Name;
                Offers.Add($"{x.Min}-{x.Max} {string.Join("|", x.Candidates.Select(Called).Order(StringComparer.Ordinal))}");
                if (_picks.TryDequeue(out var names) && names is not null)
                {
                    var left = x.Candidates.ToList();
                    List<TargetRef> taken = [];
                    foreach (var name in names.Split('|', StringSplitOptions.RemoveEmptyEntries))
                        if (left.FindIndex(c => Called(c) == name) is >= 0 and var at)
                        {
                            taken.Add(left[at]);
                            left.RemoveAt(at);
                        }
                    return DecisionResponse.Of(taken);
                }
            }
            else if (decision is ChooseAttackers attackers)
                LastAttack = attackers;
            else
                Asked.Add(decision is ChooseOne one ? $"{one.Prompt}: {string.Join("|", one.Options)}" : decision.Prompt);
            return decision is ChooseOne && Typed is not null ? new DecisionResponse(Text: Typed) : By.Decide(state, decision);
        }
    }

    static readonly ConditionalWeakTable<Game, Player[]> _players = [];

    static Game Open(string[] mine = null, string[] theirs = null, Do me = null, Do them = null)
    {
        Player[] players = [new(me ?? new Do(), mine), new(them ?? new Do(), theirs)];
        var game = Start(players[0], players[1]);
        _agents.AddOrUpdate(game, [players[0].By, players[1].By]);
        _players.Add(game, players);
        return game;
    }

    static Player Of(Game game, PlayerId? who = null) => _players.TryGetValue(game, out var players) ? players[(who ?? P0).Value] : throw new InvalidOperationException("not opened");

    /// <summary>What a player has been offered to choose among so far.</summary>
    static string Offers(Game game, PlayerId? who = null) => string.Join("; ", Of(game, who).Offers);

    /// <summary>A way to cast a card for just this mana: for its mana cost, or "free", "back", or by a keyword ("with escape").</summary>
    static CastSpell Way(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card
            && (way switch { null => x.Alternative == -1 && !x.Free, "free" => x.Free, "back" => x.Alternative == Game.BackFaceCast, _ => Game.AlternativeName(x.Alternative) == way }));
    }

    static bool Can(Game game, string card, string mana, string way = null) => Way(game, Hold(game, Named(card)), mana, way) is not null;

    /// <summary>Casts a card for exactly this mana, all of it being spent, after seeing that less isn't enough (unless <paramref name="x"/>: for less, X would be less).</summary>
    static ObjectId Spell(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool x = false)
    {
        var who = by ?? P0;
        foreach (var less in x ? [] : TooLittle(mana)) Assert.True(Way(game, card, less, way, who) is null, $"castable for {less}");
        var cast = Way(game, card, mana, way, who);
        Assert.True(cast is not null, $"not castable: {string.Join(", ", game.LegalActions(who))}");
        game.Take(cast, who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId Spell(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool x = false) => Spell(game, Hold(game, Named(card), by), mana, way, by, settle, x);

    /// <summary>Of these blocks of an attack by these creatures, those the engine allows, by the blockers' names; no damage is dealt.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        var made = string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => Name(game, x.Blocker)));
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, game.State.ActivePlayer));
        foreach (var attacker in attackers) game.Emit(new Untapped(attacker));
        return made;
    }

    /// <summary>Sacrifices an Eldrazi Spawn for its mana.</summary>
    static void Cash(Game game, GameObject spawn)
    {
        Pool(game, "");
        game.Take(Abilities(game, spawn.Id).Single(), P0);
        Settle(game);
        Assert.Equal((1, false), (game.P0().Pool.Total, Tokens(game).Any(x => x.Id == spawn.Id)));
    }

    /// <summary>A green 3/3 Centaur token.</summary>
    static void Centaur(Game game) => Cast(game, "Call of the Conclave");

    /// <summary>A spell of the other player's on the stack, in their own main phase, to be answered.</summary>
    static ObjectId Theirs(Game game, string card)
    {
        Next(game, P1);
        return Cast(game, card, P1, settle: false);
    }

    [Theory]
    [InlineData("Rock", "1-1 Relic|Statue", "Relic", "Foe|Plains|Statue")]
    [InlineData("Mine", "1-1 Foe|Statue", "Statue", "Foe|Plains|Relic")]
    [InlineData("Golem", "1-1 Foe|Relic|Statue", "Foe", "Plains|Relic|Statue")]
    [InlineData("Aurora", "", "Foe", "Foe|Plains|Relic|Statue")]
    public void Fatal_Grudge_takes_a_permanent_that_shares_a_type_with_the_sacrificed_one(string given, string offered, string chosen, string left)
    {
        var game = Open([given], [chosen]);
        Lands(game, P0, "Forest");
        Assert.False(Can(game, "Fatal Grudge", "{B}{R}"));
        Mine(game);
        foreach (var card in new[] { Rock(), Golem(), Aura() }) Put(game, card, P0);
        Foe(game);
        Put(game, Rock("Relic"), P1);
        Put(game, Golem("Statue"), P1);
        Lands(game, P1, "Plains");
        var hand = Hand(game);
        var it = Spell(game, "Fatal Grudge", "{B}{R}");
        Assert.Equal(("1-1 Aurora|Golem|Mine|Rock", offered), (Offers(game), Offers(game, P1)));
        Assert.Equal((left, $"Fatal Grudge|{given}", hand + 1), (Board(game, P1), string.Join("|", Graveyard(game).Split('|').OrderBy(x => x == "Fatal Grudge" ? 0 : 1)), Hand(game)));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Shock", 3, "Forest|Forest|Shock")]
    [InlineData("Giant Growth", 0, "")]
    public void Mise_draws_three_for_the_name_of_the_top_card(string typed, int drawn, string hand)
    {
        var game = Open();
        game.CardNamed = Named;
        Of(game).Typed = typed;
        var (shock, library) = (Top(game, "Shock"), Library(game));
        Spell(game, "Mise", "{U}");
        Assert.Equal((hand, library - drawn), (InHand(game), Library(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.SequenceEqual([shock]));
    }

    [Fact]
    public void Kick_in_the_Door_speeds_a_creature_past_walls_and_ventures()
    {
        var game = Open(["Mine"]);
        var (wall, foe) = (Foe(game, "Wall", type: "Wall"), Foe(game));
        var mine = Fresh(game, Body("Mine"));
        Spell(game, "Kick in the Door", "{R}");
        Assert.Equal(("1-1 Foe|Mine|Wall", "3/3", 1, 1), (Of(game).Offers[0], PT(game, mine), Counters(game, mine), game.P0().DungeonRoom));
        Assert.Equal("Foe", Blocks(game, [mine], (wall, mine), (foe, mine)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(("Wall Foe", false, "3/3"), (Blocks(game, [mine], (wall, mine), (foe, mine)), Has(game, mine, "Haste"), PT(game, mine)));
    }

    [Fact]
    public void Sea_Hag_slips_two_creatures_through_and_comes_later_to_weaken_theirs()
    {
        var game = Open(["Mine|Other"]);
        var (mine, third) = (Mine(game), Mine(game, "Third"));
        Mine(game, "Other");
        var (foe, guard) = (Foe(game), Foe(game, "Guard"));
        var hag = Spell(game, "Sea Hag // Aquatic Ingress", "{2}{U}", "back");
        Assert.Equal(("0-2 Foe|Guard|Mine|Other|Third", "Foe 2/2, Guard 2/2, Mine 3/2, Other 3/2, Third 2/2", Zone.Exile), (Offers(game), Sizes(game), In(game, hag)));
        Assert.Equal("Guard", Blocks(game, [mine, third], (foe, mine), (guard, third)));
        Spell(game, hag, "{4}{U}");
        Assert.Equal("Foe -2/2, Guard -2/2, Mine 3/2, Other 3/2, Sea Hag 3/5, Third 2/2", Sizes(game).Replace(" // Aquatic Ingress", ""));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Guard 2/2, Mine 2/2, Other 2/2, Sea Hag 3/5, Third 2/2", Sizes(game).Replace(" // Aquatic Ingress", ""));
    }

    [Theory]
    [InlineData(null, "{U}{R}", "1-1 Mine|Other", "Foe 2/2, Mine 3/2, Other 2/2", "Guard")]
    [InlineData("with overload", "{3}{U}{R}", "", "Foe 2/2, Mine 3/2, Other 3/2", "")]
    public void Teleportal_makes_a_creature_of_yours_or_all_of_them_unblockable(string way, string mana, string offers, string sizes, string blocks)
    {
        var game = Open(["Mine"]);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Spell(game, "Teleportal", mana, way);
        Assert.Equal((offers, sizes), (Offers(game), Sizes(game)));
        var guard = Foe(game, "Guard");
        Assert.Equal(blocks, Blocks(game, [mine, other], (foe, mine), (guard, other)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(("Foe", "2/2"), (Blocks(game, [mine], (foe, mine)), PT(game, mine)));
    }

    [Fact]
    public void Veil_of_Secrecy_shrouds_a_creature_and_lets_it_pass()
    {
        var game = Open(["Mine"]);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Spell(game, "Veil of Secrecy", "{1}{U}");
        Assert.Equal(("1-1 Foe|Mine|Other", "Mine"), (Offers(game), With(game, "Shroud")));
        Assert.Equal("", Blocks(game, [mine, other], (foe, mine)));
        Assert.Equal("Foe", Blocks(game, [mine, other], (foe, other)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(("", "Foe"), (With(game, "Shroud"), Blocks(game, [mine], (foe, mine))));
    }

    [Theory]
    [InlineData(null, "Merfolk|Plains|Veil of Secrecy", "Mine|Siren", "Mine", "")]
    [InlineData("splice", "Plains|Veil of Secrecy", "Merfolk|Mine|Siren", "", "Foe")]
    public void Veil_of_Secrecy_spliced_returns_a_blue_creature_of_yours(string no, string hand, string board, string shroud, string blocks)
    {
        var game = Open(me: new Do("Mine|Merfolk", no));
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, "Sailor", cost: "{U}");
        Mine(game, "Siren", cost: "{U}");
        Top(game, "Plains");
        var veil = Hold(game, Named("Veil of Secrecy"));
        Mine(game, "Merfolk", cost: "{1}{U}");
        Spell(game, "Reach Through Mists", "{U}");
        Assert.Equal((hand, board, shroud, Zone.Hand), (InHand(game), Board(game), With(game, "Shroud"), In(game, veil)));
        Assert.Equal(blocks, Blocks(game, [mine], (foe, mine)));
        Assert.Equal(no is null, Of(game).Offers.Contains("1-1 Merfolk|Siren"));
    }

    [Fact]
    public void Distortion_Strike_strikes_again_in_your_next_upkeep()
    {
        var game = Open(["Mine", "Other"]);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        var it = Spell(game, "Distortion Strike", "{U}");
        Assert.Equal(("Foe 2/2, Mine 3/2, Other 2/2", Zone.Exile), (Sizes(game), In(game, it)));
        Assert.Equal("", Blocks(game, [mine], (foe, mine)));
        Next(game, P1);
        Assert.Equal(("Foe 2/2, Mine 2/2, Other 2/2", Zone.Exile), (Sizes(game), In(game, it)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("Foe 2/2, Mine 2/2, Other 3/2", Zone.Graveyard), (Sizes(game), In(game, it)));
        Assert.Equal("Foe", Blocks(game, [mine, other], (foe, mine)));
        Assert.Equal("", Blocks(game, [mine, other], (foe, other)));
    }

    [Theory]
    [InlineData("Three", 0, Zone.Battlefield)]
    [InlineData("Three", 1, Zone.Graveyard)]
    [InlineData("Cart", 1, Zone.Graveyard)]
    [InlineData("Walker", 1, Zone.Graveyard)]
    [InlineData("Walker", 0, Zone.Battlefield)]
    public void Quag_Feast_destroys_what_costs_no_more_than_your_graveyard_holds(string target, int buried, Zone zone)
    {
        var game = Open([target]);
        foreach (var card in new[] { Body("Three", cost: "{2}{G}"), Cart(), Walker(), Rock() }) Put(game, card, P1);
        for (var i = 0; i < 5; i++) Bury(game, Rock(), P1);
        for (var i = 0; i < buried; i++) Bury(game, Rock());
        Spell(game, "Quag Feast", "{1}{B}");
        Assert.Equal(("1-1 Cart|Three|Walker", 38, zone), (Offers(game), Library(game), game.Find(target).Zone));
    }

    [Theory]
    [InlineData("Forest", 0)]
    [InlineData("Growth", 0)]
    [InlineData("Garruk", 0)]
    [InlineData("Nissa", 1)]
    public void Nissas_Defeat_draws_for_a_Nissa_only(string target, int drawn)
    {
        var game = Open([target]);
        foreach (var card in new[] { Aura("Growth", "{1}{G}"), Aura(), Walker("Garruk", "Garruk", "{3}{G}"), Walker("Nissa", "Nissa", "{1}{G}{G}"), Walker("Jace", "Jace", "{1}{U}{U}") }) Put(game, card, P1);
        Lands(game, P1, "Forest", "Plains");
        Foe(game);
        Spell(game, "Nissa's Defeat", "{2}{G}");
        Assert.Equal(("1-1 Forest|Garruk|Growth|Nissa", Zone.Graveyard, drawn), (Offers(game), game.Find(target, Zone.Graveyard)?.Zone, Hand(game)));
        Assert.Equal(7, game.State.Battlefield.Count());
    }

    [Theory]
    [InlineData(0, "Shock,P1", "1-1 Divination|Shock; 1-1 Mine|P0|P1|Sleeper", "20:18", 0, "Psionic Ritual", "Divination|Relic")]
    [InlineData(1, "Shock,Divination,P1", "1-1 Divination|Shock; 1-1 Divination|Shock; 1-1 Horror|Mine|P0|P1|Sleeper", "20:18", 2, "Divination|Psionic Ritual", "Relic")]
    public void Psionic_Ritual_casts_copies_of_spells_from_graveyards_once_more_for_each_Horror(int horrors, string picks, string offered, string lives, int drawn, string also, string left)
    {
        var game = Open(picks.Split(','), me: new Do(no: horrors == 0 ? "replicate" : null));
        for (var i = 0; i < horrors; i++) Mine(game, "Horror", type: "Horror");
        game.Emit(new Tapped(Mine(game, "Sleeper", type: "Horror")));
        Mine(game);
        Bury(game, Named("Shock"), P1);
        Bury(game, Named("Divination"));
        Bury(game, Rock("Relic"));
        Spell(game, "Psionic Ritual", "{4}{U}{U}");
        Assert.Equal(offered, Offers(game));
        Assert.Equal((lives, drawn, also, left), (Lives(game), Hand(game), Exiled(game), Graveyard(game)));
    }

    [Theory]
    [InlineData("Divination", Zone.Graveyard)]
    [InlineData("Carnage Tyrant", Zone.Battlefield)]
    public void Suffocating_Blast_counters_a_spell_and_burns_a_creature(string card, Zone zone)
    {
        var game = Open([card, "Foe"]);
        var foe = Foe(game, toughness: 4);
        Assert.False(Can(game, "Suffocating Blast", "{1}{U}{U}{R}"));
        var spell = Theirs(game, card);
        Spell(game, "Suffocating Blast", "{1}{U}{U}{R}");
        Assert.Equal((zone, 3, 0), (In(game, spell), Damage(game, foe), Hand(game, P1)));
    }

    [Fact]
    public void Fuel_for_the_Cause_counters_and_proliferates()
    {
        var game = Open(["Divination", "Foe|Mine|P1"]);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game, toughness: 4));
        Mine(game, "Bare");
        Count(game, mine, "+1/+1", 1);
        Count(game, other, "+1/+1", 1);
        Count(game, foe, "-1/-1", 1);
        game.Emit(new PoisonChanged(P1, 1));
        Assert.False(Can(game, "Fuel for the Cause", "{2}{U}{U}"));
        var spell = Theirs(game, "Divination");
        Spell(game, "Fuel for the Cause", "{2}{U}{U}");
        Assert.Equal((Zone.Graveyard, 0, "0-4 Foe|Mine|Other|P1"), (In(game, spell), Hand(game, P1), Of(game).Offers[^1]));
        Assert.Equal((2, 1, 2, 2), (Counters(game, mine), Counters(game, other), Counters(game, foe, "-1/-1"), game.P1().Poison));
    }

    [Fact]
    public void Unfathomable_Truths_is_colorless_and_brings_an_Eldrazi_Spawn()
    {
        var game = Open();
        var it = Spell(game, "Unfathomable Truths", "{4}{U}", settle: false);
        Assert.Empty(Now(game, it).Colors);
        Settle(game);
        Assert.Equal((3, "0/1 Colorless Creature Eldrazi Spawn"), (Hand(game), Made(game)));
        Cash(game, Tokens(game)[0]);
    }

    [Theory]
    [InlineData("P1", "23:17")]
    [InlineData("P0", "20:20")]
    public void Essence_Feed_drains_three_and_brings_three_Spawn(string target, string lives)
    {
        var game = Open([target]);
        Spell(game, "Essence Feed", "{5}{B}");
        Assert.Equal(("1-1 P0|P1", lives, string.Join("; ", Enumerable.Repeat("0/1 Colorless Creature Eldrazi Spawn", 3))), (Offers(game), Lives(game), Made(game)));
        foreach (var spawn in Tokens(game)) Cash(game, spawn);
    }

    [Theory]
    [InlineData("{1}{W}")]
    [InlineData("{1}{U}")]
    public void Depose_taps_a_creature_and_draws(string mana)
    {
        var game = Open(["Foe"]);
        var foe = Foe(game);
        Mine(game);
        Spell(game, "Depose // Deploy", mana);
        Assert.Equal(("1-1 Foe|Mine", true, 1), (Offers(game), Tapped(game, foe), Hand(game)));
    }

    [Fact]
    public void Deploy_brings_two_Thopters_and_a_life_for_each_creature_you_control()
    {
        var game = Open();
        Mine(game);
        Foe(game);
        Spell(game, "Depose // Deploy", "{2}{W}{U}", "back");
        Assert.Equal(("1/1 Colorless Artifact Creature Thopter; 1/1 Colorless Artifact Creature Thopter", "23:20", 0), (Made(game), Lives(game), Hand(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("Bird", "1/1 White Creature Bird; 1/1 White Creature Bird; 4/4 Green Creature Centaur")]
    [InlineData("Centaur", "1/1 White Creature Bird; 3/3 Green Creature Centaur; 4/4 Green Creature Centaur")]
    public void Eyes_in_the_Skies_sends_a_Bird_and_populates(string chosen, string made)
    {
        var game = Open([chosen]);
        Mine(game);
        Centaur(game);
        Count(game, Tokens(game)[0].Id, "+1/+1", 1);
        game.Emit(new Tapped(Tokens(game)[0].Id));
        Spell(game, "Eyes in the Skies", "{3}{W}");
        Assert.Equal(("1-1 Bird|Centaur", made, 1), (Offers(game), Made(game), Tokens(game).Count(x => x.Tapped)));
        Assert.All(Tokens(game), x => Assert.Equal(x.Card.Name == "Bird", Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Hire_a_Crew_strengthens_the_Villain_too()
    {
        var game = Open();
        Mine(game);
        Foe(game);
        Spell(game, "Hire a Crew", "{2}{R}");
        Mine(game, "Late");
        Assert.Equal(("3/1 Black Creature Villain", "Foe 2/2, Late 2/2, Mine 3/2, Villain 3/1", "Villain"), (Made(game), Sizes(game), With(game, "Menace")));
        Next(game, P1);
        Assert.Equal("Foe 2/2, Late 2/2, Mine 2/2, Villain 2/1", Sizes(game));
    }

    [Fact]
    public void Pointed_Discussion_draws_two_for_two_life_and_leaves_a_Blood()
    {
        var game = Open();
        Spell(game, "Pointed Discussion", "{2}{B}");
        Assert.Equal(("18:20", 2, "Colorless Artifact Blood"), (Lives(game), Hand(game), Made(game)));
        Pay(game, Tokens(game)[0].Id, "{1}{T}");
        Assert.Equal((2, "", "Forest|Pointed Discussion", 37), (Hand(game), Made(game), Graveyard(game), Library(game)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    public void Audience_with_Trostani_draws_for_each_different_name_among_your_creature_tokens(int centaurs, int drawn)
    {
        var game = Open();
        Mine(game);
        for (var i = 0; i < centaurs; i++) Centaur(game);
        Cast(game, "Strike It Rich");
        game.Emit(new Tapped(Tokens(game)[^1].Id));
        Cast(game, "Raise the Alarm", P1);
        Spell(game, "Audience with Trostani", "{2}{G}");
        Assert.Equal((drawn, 1, centaurs + 2), (Hand(game), Tokens(game).Count(x => Looks(game, x.Id) == "0/1 Green Creature Plant"), Tokens(game).Count));
    }

    [Fact]
    public void Quarrels_End_costs_a_discard()
    {
        var game = Open(["Relic"]);
        var it = Hold(game, Named("Quarrel's End"));
        Assert.Null(Way(game, it, "{2}{R}"));
        Hold(game, P0, Rock("Relic"), Rock());
        Spell(game, it, "{2}{R}");
        Assert.Equal(("1-1 Relic|Rock", "Forest|Forest|Rock", "Quarrel's End|Relic", "1/1 White Creature Human Soldier"), (Offers(game), InHand(game), Graveyard(game), Made(game)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Molten_Birth_comes_back_on_a_won_flip(bool won, Zone zone)
    {
        var game = Open();
        Toss(game, won);
        var it = Spell(game, "Molten Birth", "{1}{R}{R}");
        Assert.Equal(("1/1 Red Creature Elemental; 1/1 Red Creature Elemental", zone), (Made(game), In(game, it)));
    }

    [Theory]
    [InlineData("Centaur", "1/1 Red Creature Goblin; 1/1 Red Creature Goblin; 3/3 Green Creature Centaur; 3/3 Green Creature Centaur")]
    [InlineData("Goblin", "1/1 Red Creature Goblin; 1/1 Red Creature Goblin; 1/1 Red Creature Goblin; 3/3 Green Creature Centaur")]
    public void Coursers_Accord_brings_a_Centaur_and_populates(string chosen, string made)
    {
        var game = Open([chosen]);
        Cast(game, "Dragon Fodder");
        Cast(game, "Raise the Alarm", P1);
        Spell(game, "Coursers' Accord", "{4}{G}{W}");
        Assert.Equal(("1-1 Centaur|Goblin|Goblin", made), (Offers(game), Made(game)));
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(2, "4/4 Red Creature Hellion; 4/4 Red Creature Hellion")]
    public void Hellion_Eruption_makes_a_Hellion_of_each_creature_of_yours(int creatures, string made)
    {
        var game = Open();
        var (foe, rock) = (Foe(game), Put(game, Rock(), P0));
        for (var i = 0; i < creatures; i++) Mine(game);
        Spell(game, "Hellion Eruption", "{5}{R}");
        Assert.Equal((made, creatures, "Battlefield,Battlefield"), (Made(game), game.P0().Graveyard.Count(x => Name(game, x) == "Mine"), Zones(game, foe, rock)));
    }

    [Theory]
    [InlineData("P0", "Foe", 2, 0, "Foe 2/2")]
    [InlineData("P1", "Foe", 0, 2, "Foe 3/3")]
    [InlineData("P1", "", 0, 2, "Foe 5/5")]
    public void Dark_Salvation_weakens_a_creature_by_the_Zombies_of_the_player(string player, string creature, int mine, int theirs, string foe)
    {
        var game = Open([player, creature]);
        Foe(game, power: 5, toughness: 5);
        Mine(game, "Ghoul", type: "Zombie");
        Spell(game, "Dark Salvation", "{4}{B}", x: true);
        Assert.Equal(("1-1 P0|P1; 0-1 Foe|Ghoul", mine, theirs), (Offers(game), Tokens(game).Count(x => Looks(game, x.Id) == "2/2 Black Creature Zombie"), Tokens(game, P1).Count(x => Looks(game, x.Id) == "2/2 Black Creature Zombie")));
        Assert.StartsWith(foe, Sizes(game));
        Next(game, P1);
        Assert.StartsWith("Foe 5/5", Sizes(game));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Their_Number_Is_Legion_from_the_hand_and_from_the_graveyard(Zone from)
    {
        var game = Open();
        Put(game, Rock(), P0);
        Put(game, Rock(), P1);
        Mine(game);
        var it = Put(game, "Their Number Is Legion", zone: from);
        Assert.Null(Way(game, it, "{5}{B}{B}{B}"));
        Spell(game, it, "{2}{B}{B}{B}{B}", x: true);
        Assert.Equal(("2/2 Black Artifact Creature Necron Warrior; 2/2 Black Artifact Creature Necron Warrior", "23:20", Zone.Exile), (Made(game), Lives(game), In(game, it)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void United_Front_strengthens_the_Allies_it_brings_and_the_others()
    {
        var game = Open();
        var (mine, foe) = (Mine(game), Foe(game));
        Spell(game, "United Front", "{2}{W}{W}", x: true);
        Assert.Equal(("2/2 White Creature Ally; 2/2 White Creature Ally", 1, 0), (Made(game), Counters(game, mine), Counters(game, foe)));
        Assert.All(Tokens(game), x => Assert.Equal(1, Counters(game, x.Id)));
    }

    [Fact]
    public void Signature_Slam_strikes_with_every_modified_creature_of_yours()
    {
        var game = Open(["Mine", "Foe"]);
        Mine(game);
        Mine(game, "Plain", 16, 16);
        var (armed, charmed, cursed, foe) = (Mine(game, "Armed", 1, 1), Mine(game, "Charmed", 4, 4), Mine(game, "Cursed", 8, 8), Foe(game, toughness: 40));
        Count(game, Foe(game, "Grown", 32, 32), "+1/+1", 1);
        void Wears(ObjectId creature, PlayerId whose, string type, string subtype) => game.Emit(new Attached(Put(game, Thing(subtype, "{1}", type) with { Subtypes = [subtype] }, whose), creature));
        Wears(armed, P1, "Artifact", "Equipment");
        Wears(charmed, P0, "Enchantment", "Aura");
        Wears(cursed, P1, "Enchantment", "Aura");
        Spell(game, "Signature Slam", "{2}{G}");
        Assert.Equal(("1-1 Armed|Charmed|Cursed|Mine|Plain; 1-1 Foe|Grown", 3 + 1 + 4), (Offers(game), Damage(game, foe)));
    }

    [Fact]
    public void Knockout_Maneuver_grows_a_creature_and_strikes_with_it()
    {
        var game = Open(["Mine", "Foe"]);
        var mine = Mine(game);
        Assert.False(Can(game, "Knockout Maneuver", "{2}{G}"));
        var foe = Foe(game, toughness: 5);
        Spell(game, "Knockout Maneuver", "{2}{G}");
        Assert.Equal(("1-1 Mine; 1-1 Foe", 1, 3, 0), (Offers(game), Counters(game, mine), Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData("Plains", Zone.Graveyard, "20:18")]
    [InlineData("Darksteel Citadel", Zone.Battlefield, "20:19")]
    [InlineData("Forest", Zone.Graveyard, "19:20")]
    public void Roiling_Terrain_counts_the_lands_in_the_graveyard_of_the_lands_controller(string target, Zone zone, string lives)
    {
        var game = Open([target]);
        var lands = Lands(game, P1, "Plains", "Darksteel Citadel").Concat(Lands(game, P0, "Forest")).ToList();
        Bury(game, Named("Island"), P1);
        Bury(game, Rock(), P1);
        Spell(game, "Roiling Terrain", "{2}{R}{R}");
        Assert.Equal(("1-1 Darksteel Citadel|Forest|Plains", zone, lives), (Offers(game), In(game, lands.Single(x => Name(game, x) == target)), Lives(game)));
    }

    [Theory]
    [InlineData("P0", "Foe", "25:20", 5)]
    [InlineData("P1", "P1", "20:20", 0)]
    [InlineData("P0", "P1", "25:15", 0)]
    public void Inspired_Ultimatum_heals_burns_and_draws(string healed, string burned, string lives, int damage)
    {
        var game = Open([healed, burned]);
        var foe = Foe(game, toughness: 9);
        Spell(game, "Inspired Ultimatum", "{U}{U}{R}{R}{R}{W}{W}");
        Assert.Equal(("1-1 P0|P1; 1-1 Foe|P0|P1", lives, damage, 5), (Offers(game), Lives(game), Damage(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData(false, 24, Zone.Graveyard)]
    [InlineData(true, 20, Zone.Battlefield)]
    public void Enter_the_God_Eternals_gives_life_for_the_damage_really_dealt(bool shielded, int life, Zone zone)
    {
        var game = Open(["Foe", "P1"]);
        var foe = Foe(game);
        if (shielded) Count(game, foe, "shield", 1);
        Spell(game, "Enter the God-Eternals", "{2}{U}{U}{B}");
        Assert.Equal((life, zone, 36, 40, "4/4 Black Creature Army Zombie", 4), (Life(game), In(game, foe), Library(game, P1), Library(game), Made(game), Counters(game, Tokens(game)[0].Id)));
    }

    [Fact]
    public void Enter_the_God_Eternals_makes_an_Army_you_have_a_Zombie()
    {
        var game = Open(["Foe", "P0"]);
        Foe(game, toughness: 9);
        var army = Mine(game, "Host", type: "Army");
        Spell(game, "Enter the God-Eternals", "{2}{U}{U}{B}");
        Assert.Equal(("6/6 Green Creature Army Zombie", "", 36, 24), (Looks(game, army), Made(game), Library(game), Life(game)));
    }

    [Fact]
    public void Deadly_Riposte_finds_only_a_tapped_creature()
    {
        var game = Open(["Foe"]);
        var foe = Foe(game, toughness: 5);
        Foe(game, "Other");
        Assert.False(Can(game, "Deadly Riposte", "{1}{W}"));
        game.Emit(new Tapped(foe));
        Spell(game, "Deadly Riposte", "{1}{W}");
        Assert.Equal(("1-1 Foe", 3, 22), (Offers(game), Damage(game, foe), Life(game)));
    }

    [Theory]
    [InlineData("{1}{R}", "{W}")]
    [InlineData("{1}{U}", "{2}{W}")]
    public void Knockout_Blow_costs_less_against_red_and_hits_only_what_fights(string color, string mana)
    {
        var game = Open(["Foe"]);
        var (mine, foe) = (Mine(game), Foe(game, toughness: 6, cost: color));
        Foe(game, "Idler", cost: "{R}");
        Assert.False(Can(game, "Knockout Blow", "{2}{W}"));
        Attack(game, mine);
        Block(game, (foe, mine));
        Spell(game, "Knockout Blow", mana);
        Assert.Equal((mana == "{W}" ? "1-1 Foe" : "1-1 Foe|Mine", 4, 22), (Offers(game), Damage(game, foe), Life(game)));
    }

    [Fact]
    public void Burning_of_Xinye_burns_four_lands_of_each_as_each_chooses_and_every_creature()
    {
        var game = Open(me: new Do("P1|Island|Swamp|Mountain|Plains"), theirs: ["Plains|Island|Swamp|Mountain"]);
        Lands(game, P0, "Forest", "Island", "Swamp", "Mountain", "Plains", "Darksteel Citadel");
        Lands(game, P1, "Forest", "Island", "Swamp", "Mountain", "Plains", "Darksteel Citadel");
        var (mine, foe) = (Mine(game, toughness: 4), Foe(game, toughness: 5));
        Spell(game, "Burning of Xinye", "{4}{R}{R}");
        Assert.Equal(("Darksteel Citadel|Forest", "Darksteel Citadel|Foe|Forest"), (Board(game), Board(game, P1)));
        Assert.Equal((Zone.Graveyard, 4), (In(game, mine), Damage(game, foe)));
        Assert.Equal(("4-4 Forest|Island|Mountain|Plains|Swamp", "4-4 Forest|Island|Mountain|Plains|Swamp"), (Of(game).Offers[^1], Offers(game, P1)));
    }

    [Theory]
    [InlineData("P1", 40, 21)]
    [InlineData("P0|P1", 20, 21)]
    [InlineData("", 40, 41)]
    public void Singularity_Rupture_destroys_all_creatures_and_halves_libraries(string targets, int mine, int theirs)
    {
        var game = Open([targets]);
        Mine(game);
        Foe(game);
        Put(game, Rock(), P1);
        Top(game, "Plains", P1);
        Spell(game, "Singularity Rupture", "{3}{U}{B}{B}");
        Assert.Equal(("0-2 P0|P1", "", "Rock", mine, theirs), (Offers(game), Board(game), Board(game, P1), Library(game), Library(game, P1)));
    }

    [Fact]
    public void Spectacular_Pileup_wrecks_even_the_indestructible()
    {
        var game = Open();
        Mine(game, keywords: "Indestructible");
        Put(game, Cart() with { Keywords = ["Indestructible"] }, P1);
        Foe(game);
        Put(game, Rock(), P1);
        Spell(game, "Spectacular Pileup", "{3}{W}{W}");
        Assert.Equal(("", "Rock", "Mine|Spectacular Pileup", "Cart|Foe"), (Board(game), Board(game, P1), Graveyard(game), Graveyard(game, P1)));
        Pay(game, Hold(game, Named("Spectacular Pileup")), "{2}");
        Assert.Equal("Forest", InHand(game));
    }

    [Theory]
    [InlineData("", Zone.Graveyard)]
    [InlineData("Indestructible", Zone.Battlefield)]
    public void Spread_the_Sickness_proliferates_even_if_the_creature_stays(string keywords, Zone zone)
    {
        var game = Open(["Foe", "Mine"]);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game, keywords: keywords));
        Count(game, mine, "+1/+1", 1);
        Count(game, other, "+1/+1", 1);
        Spell(game, "Spread the Sickness", "{4}{B}");
        Assert.Equal((zone, 2, 1), (In(game, foe), Counters(game, mine), Counters(game, other)));
    }

    [Fact]
    public void Control_of_the_Court_draws_four_and_loses_three_by_chance()
    {
        var kept = new HashSet<string>();
        for (var i = 0; i < 12; i++)
        {
            var game = Open();
            for (var j = 0; j < i; j++) game.Rng.Next();
            Hold(game, P0, Rock(), Rock("Relic"));
            Spell(game, "Control of the Court", "{1}{R}");
            Assert.Equal((3, 4, ""), (Hand(game), game.P0().Graveyard.Count, Offers(game)));
            kept.Add(InHand(game));
        }
        Assert.True(kept.Count > 1);
    }

    [Theory]
    [InlineData("A|C", "2-2 A|B|C", "B")]
    [InlineData("", "", "")]
    public void Bad_Deal_costs_each_player_two_life(string discards, string offered, string left)
    {
        var game = Open(theirs: [discards]);
        Hold(game, P0, Rock());
        Hold(game, P1, [.. left == "" ? [Rock("A")] : new[] { Rock("A"), Rock("B"), Rock("C") }]);
        Spell(game, "Bad Deal", "{4}{B}{B}");
        Assert.Equal(("Forest|Forest|Rock", left, offered, "18:18"), (InHand(game), InHand(game, P1), left == "" ? "" : Offers(game, P1), Lives(game)));
    }

    [Theory]
    [InlineData(2, "A", "B|Relic")]
    [InlineData(0, "", "Relic")]
    public void Vicious_Rumors_burns_discards_mills_and_heals(int cards, string hand, string graveyard)
    {
        var game = Open(theirs: ["B"]);
        Hold(game, P0, Rock());
        Hold(game, P1, [.. new[] { Rock("A"), Rock("B") }.Take(cards)]);
        Top(game, Rock("Relic"), P1);
        var it = Spell(game, "Vicious Rumors", "{B}");
        Assert.Equal((hand, graveyard, "21:19", "Rock"), (InHand(game, P1), Graveyard(game, P1), Lives(game), InHand(game)));
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == it && x.Amount == 1);
    }

    [Theory]
    [InlineData("{1}{U}")]
    [InlineData("{1}{B}")]
    public void Discovery_surveils_two_then_draws(string mana)
    {
        var game = Open(["Rock"]);
        Stack(game, P0, Rock(), Rock("Relic"), Rock("Deep"));
        Spell(game, "Discovery // Dispersal", mana);
        Assert.Equal(("Relic", "Discovery // Dispersal|Rock", "Deep"), (InHand(game), Graveyard(game), OnTop(game, 1)));
    }

    [Theory]
    [InlineData(true, "1-1 Borrowed|Large; 1-1 A|B", "Borrowed", "Large|Plains|Small")]
    [InlineData(false, "1-1 A|B", "", "Plains")]
    public void Dispersal_returns_their_costliest_permanent_to_its_owner_and_they_discard(bool permanents, string offered, string returned, string left)
    {
        var game = Open(theirs: permanents ? ["Borrowed", "A"] : ["A"]);
        Lands(game, P1, "Plains");
        Mine(game, cost: "{8}{G}");
        if (permanents)
        {
            Foe(game, "Large", cost: "{4}{G}");
            Foe(game, "Small");
            game.Emit(new ControlChanged(Put(game, Rock("Borrowed", "{5}"), P0), P1));
        }
        Hold(game, P1, Rock("A"), Rock("B"));
        Spell(game, "Discovery // Dispersal", "{3}{U}{B}", "back");
        Assert.Equal((offered, returned, left, "B", "A"), (Offers(game, P1), InHand(game), Board(game, P1), InHand(game, P1), Graveyard(game, P1)));
    }

    [Fact]
    public void Urzas_Guilt_makes_each_player_draw_discard_and_lose_life()
    {
        var game = Open(["A|B|Forest"], ["Plains|C|D"]);
        Hold(game, P0, Rock("A"), Rock("B"));
        Hold(game, P1, Rock("C"), Rock("D"), Rock("E"));
        Spell(game, "Urza's Guilt", "{2}{U}{B}");
        Assert.Equal(("Forest", "E|Plains", "16:16", 38, 38), (InHand(game), InHand(game, P1), Lives(game), Library(game), Library(game, P1)));
        Assert.Equal(("3-3 A|B|Forest|Forest", "3-3 C|D|E|Plains|Plains"), (Offers(game), Offers(game, P1)));
    }

    [Theory]
    [InlineData("Purge the Profane", "{2}{W}{B}", 3, "C", "A|B", "22:20")]
    [InlineData("Purge the Profane", "{2}{W}{B}", 1, "", "A", "22:20")]
    [InlineData("Demogorgon's Clutches", "{2}{B}", 3, "C", "A|B|Deep|Relic", "20:18")]
    [InlineData("Demogorgon's Clutches", "{2}{B}", 0, "", "Deep|Relic", "20:18")]
    [InlineData("Davriel's Shadowfugue", "{3}{B}", 3, "C", "A|B", "20:18")]
    [InlineData("Davriel's Shadowfugue", "{3}{B}", 0, "", "", "20:18")]
    [InlineData("Horrifying Revelation", "{B}", 3, "B|C", "A|Relic", "20:20")]
    [InlineData("Horrifying Revelation", "{B}", 0, "", "Relic", "20:20")]
    public void Discards_as_they_choose_and_more(string card, string mana, int cards, string hand, string graveyard, string lives)
    {
        var game = Open(["P1"], [card == "Horrifying Revelation" ? "A" : "A|B"]);
        Hold(game, P0, Rock());
        Hold(game, P1, [.. new[] { Rock("A"), Rock("B"), Rock("C") }.Take(cards)]);
        Stack(game, P1, Rock("Relic"), Rock("Deep"));
        Spell(game, card, mana);
        Assert.Equal((hand, graveyard, lives, "Rock", card), (InHand(game, P1), Graveyard(game, P1), Lives(game), InHand(game), Graveyard(game)));
        if (cards == 3) Assert.Equal(card == "Horrifying Revelation" ? "1-1 A|B|C" : "2-2 A|B|C", Offers(game, P1));
        if (card is "Davriel's Shadowfugue" or "Horrifying Revelation") Assert.Equal("1-1 P0|P1", Offers(game));
    }

    [Theory]
    [InlineData("Davriel's Shadowfugue", "{3}{B}", "", "18:20", 40)]
    [InlineData("Horrifying Revelation", "{B}", "B", "20:20", 39)]
    public void Turned_on_yourself_it_takes_your_own_cards(string card, string mana, string hand, string lives, int library)
    {
        var game = Open(["P0", hand == "" ? "A|B" : "A"]);
        var it = Hold(game, Named(card));
        Hold(game, P0, Rock("A"), Rock("B"));
        Spell(game, it, mana);
        Assert.Equal((hand, lives, library), (InHand(game), Lives(game), Library(game)));
    }

    [Fact]
    public void Faithful_Mending_mends_from_the_hand_and_from_the_graveyard()
    {
        var game = Open(["A|B", "Forest|Forest"]);
        var it = Hold(game, Named("Faithful Mending"));
        Hold(game, P0, Rock("A"), Rock("B"));
        Spell(game, it, "{W}{U}");
        Assert.Equal(("2-2 A|B|Forest|Forest", "Forest|Forest", 22, "A|B|Faithful Mending"), (Offers(game), InHand(game), Life(game), Graveyard(game)));
        Spell(game, it, "{1}{W}{U}", "with flashback");
        Assert.Equal(("Forest|Forest", 24, Zone.Exile, 36), (InHand(game), Life(game), In(game, it), Library(game)));
    }

    [Fact]
    public void Pore_Over_the_Pages_untaps_lands_of_anyone()
    {
        var game = Open(["Plains|Island", "A"]);
        Lands(game, P0, "Forest", "Island");
        Lands(game, P1, "Plains");
        game.Emit(new Tapped(Put(game, Rock(), P0)));
        var it = Hold(game, Named("Pore Over the Pages"));
        Hold(game, P0, Rock("A"), Rock("B"));
        Spell(game, it, "{3}{U}{U}");
        Assert.Equal(("0-2 Forest|Island|Plains; 1-1 A|B|Forest|Forest|Forest", "B|Forest|Forest|Forest"), (Offers(game), InHand(game)));
        Assert.Equal("Forest|Rock", Sorted(game, game.State.Battlefield.Where(x => x.Tapped).Select(x => x.Id)));
    }

    [Theory]
    [InlineData(3, "Forest|Forest|Forest")]
    [InlineData(0, "")]
    public void Flow_of_Knowledge_draws_for_your_Islands(int islands, string hand)
    {
        var game = Open(["A|B"]);
        var it = Hold(game, Named("Flow of Knowledge"));
        Hold(game, P0, Rock("A"), Rock("B"));
        Lands(game, P0, [.. Enumerable.Repeat("Island", islands), "Forest"]);
        Lands(game, P1, "Island");
        Spell(game, it, "{4}{U}");
        Assert.Equal((hand, "A|B|Flow of Knowledge"), (InHand(game), Graveyard(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Undercity_Plague_comes_again_with_each_hit(bool encoded)
    {
        var game = Open(["P1", "Mine", "P1"], ["A", "Plains", "B", "Foe"], new Do(no: encoded ? null : "cipher"));
        var mine = Mine(game);
        Foe(game);
        Lands(game, P1, "Plains");
        Put(game, Rock(), P1);
        Hold(game, P1, Rock("A"), Rock("B"), Rock("C"));
        var it = Spell(game, "Undercity Plague", "{4}{B}{B}");
        Assert.Equal(("20:19", "B|C", "Foe|Rock", encoded ? Zone.Exile : Zone.Graveyard), (Lives(game), InHand(game, P1), Board(game, P1), In(game, it)));
        Assert.Equal("1-1 A|B|C; 1-1 Foe|Plains|Rock", Offers(game, P1));
        Fight(game, [mine]);
        Assert.Equal(encoded ? ("20:16", "C", "Rock", Zone.Exile) : ("20:17", "B|C", "Foe|Rock", Zone.Graveyard), (Lives(game), InHand(game, P1), Board(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("Amnesia", "{3}{U}{U}{U}", "Plains")]
    [InlineData("Trapfinder's Trick", "{1}{U}", "Plains|Red|Rock|Shock")]
    [InlineData("Persecute", "{2}{B}{B}", "Archive Trap|Plains|Rock")]
    public void Takes_every_card_of_a_kind_from_the_hand_shown(string card, string mana, string left)
    {
        var game = Open(["P1"], me: new Do(says: "Red"));
        Hold(game, P1, Named("Plains"), Rock(), Named("Shock"), Body("Red", cost: "{R}{G}"), Named("Archive Trap"));
        var hand = game.P1().Hand;
        Spell(game, card, mana);
        Assert.Equal(("1-1 P0|P1", left, ""), (Offers(game), InHand(game, P1), Offers(game, P1)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.ToHashSet().SetEquals(hand));
    }

    [Fact]
    public void Tsabos_Decree_destroys_a_tribe_past_regeneration()
    {
        var game = Open(["P1"], me: new Do(says: "Skeleton"));
        var (mine, foe, bear) = (Mine(game, type: "Skeleton"), Put(game, "Drudge Skeletons", P1), Foe(game));
        Hold(game, P1, Body("Bones", type: "Elf Skeleton"), Body("Bear"), Thing("Rite", "{1}", "Kindred", "Instant") with { Subtypes = ["Skeleton"] });
        Use(game, foe, by: P1);
        Spell(game, "Tsabo's Decree", "{5}{B}");
        Assert.Equal(("Bear|Rite", "Battlefield,Graveyard,Battlefield"), (InHand(game, P1), Zones(game, mine, foe, bear)));
    }

    [Theory]
    [InlineData(3, "3-3 A|B|C|Plains|Plains|Plains", "C|Plains|Plains")]
    [InlineData(0, "", "")]
    public void Laquatuss_Creativity_doubles_a_hand_and_halves_it(int cards, string offered, string left)
    {
        var game = Open(["P1"], ["A|B|Plains"]);
        Hold(game, P1, [.. new[] { Rock("A"), Rock("B"), Rock("C") }.Take(cards)]);
        Spell(game, "Laquatus's Creativity", "{4}{U}");
        Assert.Equal((offered, left, 40 - cards), (Offers(game, P1), InHand(game, P1), Library(game, P1)));
    }

    [Fact]
    public void Last_Stand_counts_each_kind_of_your_lands()
    {
        var game = Open(me: new Do("P1|Foe|A|B"));
        var it = Hold(game, Named("Last Stand"));
        Hold(game, P0, Rock("A"), Rock("B"));
        Lands(game, P0, "Swamp", "Swamp", "Mountain", "Mountain", "Mountain", "Forest", "Plains", "Island", "Island");
        Lands(game, P1, "Swamp", "Mountain", "Forest", "Plains", "Island");
        var foe = Foe(game, toughness: 5);
        Spell(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal(("22:16", 3, "1/1 Green Creature Saproling", "Forest|Forest", "A|B|Last Stand"), (Lives(game), Damage(game, foe), Made(game), InHand(game), Graveyard(game)));
    }

    [Theory]
    [InlineData(3, "A|C|Relic", "B")]
    [InlineData(1, "Relic", "A")]
    public void Recall_returns_a_card_for_each_discarded(int cards, string hand, string graveyard)
    {
        var game = Open(cards == 3 ? ["A|B", "Relic", "A"] : null, me: new Do("Relic"));
        Bury(game, Rock("Relic"));
        var it = Hold(game, Named("Recall"));
        Hold(game, P0, [.. new[] { Rock("A"), Rock("B"), Rock("C") }.Take(cards)]);
        Spell(game, it, "{4}{U}", x: true);
        Assert.Equal((hand, graveyard, Zone.Exile), (InHand(game), Graveyard(game), In(game, it)));
        Assert.Equal(cards == 3 ? "2-2 A|B|C; 1-1 A|B|Relic; 1-1 A|B" : "1-1 A|Relic", Offers(game));
    }

    [Theory]
    [InlineData("Mine", 3)]
    [InlineData("Forest", 0)]
    public void Heed_the_Mists_draws_for_the_milled_cards_mana_value(string top, int drawn)
    {
        var game = Open();
        Top(game, top == "Mine" ? Body("Mine", cost: "{1}{G}{G}") : Named(top));
        Spell(game, "Heed the Mists", "{3}{U}{U}");
        Assert.Equal((drawn, top == "Mine"), (Hand(game), Graveyard(game).Contains("Mine")));
        Assert.Equal(2, game.P0().Graveyard.Count);
    }

    [Fact]
    public void Momentous_Fall_remembers_the_creatures_size()
    {
        var game = Open(["Mine"]);
        Foe(game);
        Assert.False(Can(game, "Momentous Fall", "{2}{G}{G}"));
        var mine = Mine(game, power: 1, toughness: 3);
        Mine(game, "Other");
        Count(game, mine, "+1/+1", 1);
        var hand = Hand(game);
        Spell(game, "Momentous Fall", "{2}{G}{G}");
        Assert.Equal(("1-1 Mine|Other", Zone.Graveyard, hand + 2, 24), (Offers(game), In(game, mine), Hand(game), Life(game)));
    }

    [Theory]
    [InlineData("Accumulated Knowledge", 1 + 3)]
    [InlineData("Frantic Inventory", 1 + 1)]
    public void Draws_for_its_namesakes_in_graveyards(string card, int drawn)
    {
        var game = Open();
        Bury(game, Named(card));
        Bury(game, Named(card), P1);
        Bury(game, Named(card), P1);
        Bury(game, Rock());
        Spell(game, card, "{1}{U}");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(2, "Forest|Forest", 38)]
    [InlineData(0, "", 40)]
    public void Ancient_Excavation_turns_over_the_hand(int cards, string hand, int library)
    {
        var game = Open(["A|B"]);
        var it = Hold(game, Named("Ancient Excavation"));
        Hold(game, P0, [.. new[] { Rock("A"), Rock("B") }.Take(cards)]);
        Spell(game, it, "{2}{U}{B}");
        Assert.Equal((hand, library, cards + 1), (InHand(game), Library(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Ancient_Excavation_cycles_for_a_basic_land()
    {
        var game = Open(["Island"]);
        Stack(game, P0, Rock(), Named("Island"), Named("Darksteel Citadel"));
        Pay(game, Hold(game, Named("Ancient Excavation")), "{2}");
        Assert.Equal(("Island", "Ancient Excavation"), (InHand(game), Graveyard(game)));
        Assert.DoesNotContain("Citadel", Offers(game));
    }

    [Theory]
    [InlineData(true, false, 7, 3, 36, 41)]
    [InlineData(false, true, 2, 7, 40, 38)]
    public void Turtles_in_Time_lets_each_player_start_over(bool mine, bool theirs, int myHand, int theirHand, int myLibrary, int theirLibrary)
    {
        var game = Open(me: new Do(no: mine ? null : "shuffle"), them: new Do(no: theirs ? null : "shuffle"));
        Mine(game);
        Foe(game);
        game.Emit(new ControlChanged(Foe(game, "Stolen"), P0));
        Put(game, Rock(), P0);
        var it = Hold(game, Named("Turtles in Time"));
        Hold(game, P0, Rock("A"));
        Hold(game, P1, Rock("B"));
        Bury(game, Rock("Relic"));
        Bury(game, Rock("Relic"), P1);
        Top(game, "Plains", P1);
        Spell(game, it, "{5}{U}{U}");
        Assert.Equal(("Rock", "", Zone.Exile), (Board(game), Board(game, P1), In(game, it)));
        Assert.Equal((myHand, theirHand, myLibrary, theirLibrary), (Hand(game), Hand(game, P1), Library(game), Library(game, P1)));
        Assert.Equal((mine ? "" : "Relic", theirs ? "" : "Relic"), (Graveyard(game), Graveyard(game, P1)));
        Assert.Equal(mine ? "B|Foe|Stolen" : "A|Mine", InHand(game, mine ? P1 : P0));
    }

    [Fact]
    public void Words_of_Wisdom_gives_the_other_player_a_card()
    {
        var game = Open();
        Spell(game, "Words of Wisdom", "{1}{U}");
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("A,B,P0", "0-1 A|B|C; 0-1 B; 1-1 P0|P1", "A|B", "22:20", 1, 0)]
    [InlineData("A,C,P1", "0-1 A|B|C; 0-1 B; 1-1 P0|P1", "A", "20:22", 0, 1)]
    [InlineData(",P0", "0-1 A|B|C; 1-1 P0|P1", "", "22:20", 1, 0)]
    public void Cease_exiles_cards_of_a_single_graveyard(string picks, string offered, string exiled, string lives, int mine, int theirs)
    {
        var game = Open(picks.Split(','));
        Bury(game, Rock("A"), P1);
        Bury(game, Rock("B"), P1);
        Bury(game, Rock("C"));
        Spell(game, "Cease // Desist", "{1}{B}");
        Assert.Equal((offered, exiled, "", lives, mine, theirs), (Offers(game), Exiled(game, P1), Exiled(game), Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{4}{G}{G}")]
    [InlineData("{4}{W}{W}")]
    public void Desist_destroys_artifacts_and_enchantments(string mana)
    {
        var game = Open();
        foreach (var player in new[] { P0, P1 })
            foreach (var card in new[] { Rock(), Aura(), Body("Beast"), Walker() }) Put(game, card, player);
        Spell(game, "Cease // Desist", mana, "back");
        Assert.Equal(("Beast|Walker", "Beast|Walker"), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("P0", "Mine", "Rock", 1, "Forest|Forest", 0)]
    [InlineData("P1", "Mine", "Forest", 0, "Rock", 1)]
    [InlineData("P0", "", null, 0, "Forest|Rock", 0)]
    public void Unstable_Experiment_gives_a_card_and_has_a_creature_of_yours_connive(string player, string creature, string discard, int counters, string hand, int theirs)
    {
        var game = Open([player, creature, discard]);
        var mine = Mine(game);
        Foe(game);
        var it = Hold(game, Named("Unstable Experiment"));
        Hold(game, P0, Rock());
        Spell(game, it, "{1}{U}");
        Assert.Equal((counters, hand, theirs), (Counters(game, mine), InHand(game), Hand(game, P1)));
        Assert.StartsWith("1-1 P0|P1; 0-1 Mine", Offers(game));
    }

    [Fact]
    public void Union_of_the_Third_Path_counts_the_card_drawn_too()
    {
        var game = Open();
        var it = Hold(game, Named("Union of the Third Path"));
        Hold(game, P0, Rock(), Rock());
        Hold(game, P1, Rock());
        Spell(game, it, "{2}{W}");
        Assert.Equal((3, "23:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Live_Fast_trades_life_for_cards_and_energy()
    {
        var game = Open();
        Spell(game, "Live Fast", "{2}{B}");
        Assert.Equal((2, "18:20", 2, 0), (Hand(game), Lives(game), game.P0().Energy, game.P1().Energy));
    }

    [Theory]
    [InlineData("{4}", "{1}", 4, 16)]
    [InlineData("{1}", "{1}", 2, 18)]
    [InlineData("{1}", "{4}", 2, 18)]
    public void Hoarders_Greed_goes_on_while_the_clash_is_won(string mine, string theirs, int drawn, int life)
    {
        var game = Open();
        Stack(game, P0, Rock("A"), Rock("B"), Rock("Mine", mine), Rock("C"), Rock("D"));
        Top(game, Rock("Theirs", theirs), P1);
        Spell(game, "Hoarder's Greed", "{3}{B}");
        Assert.Equal((drawn, life, 20), (Hand(game), Life(game), Life(game, P1)));
        Assert.Equal(("Mine", "Theirs"), (Name(game, game.P0().Library[drawn == 4 ? ^2 : ^1]), Name(game, game.P1().Library[drawn == 4 ? ^2 : ^1])));
    }

    [Theory]
    [InlineData("{3}{U}", 20)]
    [InlineData("{3}", 18)]
    public void Tezzerets_Gambit_can_be_paid_with_life(string mana, int life)
    {
        var game = Open(["Mine"]);
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        var it = Hold(game, Named("Tezzeret's Gambit"));
        Assert.Null(Way(game, it, "{2}"));
        Spell(game, it, mana, x: true);
        Assert.Equal((2, life, 2, 1), (Hand(game), Life(game), Counters(game, mine), Counters(game, foe)));
    }

    [Fact]
    public void Commence_the_Endgame_cant_be_countered_and_raises_an_Army_as_big_as_the_hand()
    {
        var game = Open(theirs: ["Commence the Endgame"]);
        var it = Hold(game, Named("Commence the Endgame"));
        Hold(game, P0, Rock());
        Spell(game, it, "{4}{U}{U}", settle: false);
        var counter = Cast(game, "Counterspell", P1);
        Assert.Equal(("3/3 Black Creature Army Zombie", 3, Zone.Graveyard), (Made(game), Hand(game), In(game, counter)));
    }

    [Theory]
    [InlineData(true, "C|D|E", "F")]
    [InlineData(false, "A|B|C", "D")]
    public void Ugins_Insight_scries_by_your_costliest_permanent(bool creature, string hand, string top)
    {
        var game = Open(["A|B"]);
        if (creature) Mine(game, cost: "{2}{G}");
        Foe(game, cost: "{6}{G}");
        Lands(game, P0, "Forest");
        Stack(game, P0, [.. "ABCDEF".Select(x => Rock(x.ToString()))]);
        Spell(game, "Ugin's Insight", "{3}{U}{U}");
        Assert.Equal((hand, top, creature ? "0-3 A|B|C" : ""), (InHand(game), OnTop(game, 1), Offers(game)));
    }

    [Fact]
    public void Case_the_Joint_shows_you_the_top_card_of_each_library()
    {
        var game = Open();
        Stack(game, P0, Rock("A"), Rock("B"), Rock("C"));
        var top = Top(game, Rock("D"), P1);
        Spell(game, "Case the Joint", "{3}{U}");
        Assert.Equal(("A|B", "C", "D"), (InHand(game), OnTop(game, 1), OnTop(game, 1, P1)));
        Assert.Equal("C|D", Sorted(game, game.Log.OfType<Revealed>().Where(x => x.To == P0).SelectMany(x => x.Objects)));
    }

    [Fact]
    public void Funeral_Rites_draws_two_loses_two_and_mills_two()
    {
        var game = Open();
        Stack(game, P0, [.. "ABCDE".Select(x => Rock(x.ToString()))]);
        Spell(game, "Funeral Rites", "{2}{B}");
        Assert.Equal(("A|B", "C|D|Funeral Rites", "E", "18:20"), (InHand(game), Graveyard(game), OnTop(game, 1), Lives(game)));
    }

    [Fact]
    public void Sokkas_Haiku_counters_draws_mills_and_untaps()
    {
        var game = Open(["Divination", "Forest"]);
        var lands = Lands(game, P0, "Forest", "Island");
        Stack(game, P0, [.. "ABCDE".Select(x => Rock(x.ToString()))]);
        var spell = Theirs(game, "Divination");
        Spell(game, "Sokka's Haiku", "{3}{U}{U}");
        Assert.Equal((Zone.Graveyard, 0, "A", "B|C|D|Sokka's Haiku", "1-1 Divination; 1-1 Forest|Island"), (In(game, spell), Hand(game, P1), InHand(game), Graveyard(game), Offers(game)));
        Assert.Equal((false, true), (Tapped(game, lands[0]), Tapped(game, lands[1])));
    }

    [Theory]
    [InlineData(true, "1-1 Forest|Mine|Rock", "Mine|Rock")]
    [InlineData(false, "", "")]
    public void Perilous_Research_takes_a_permanent_of_your_choice(bool permanents, string offered, string board)
    {
        var game = Open(["Forest"]);
        Foe(game);
        if (permanents)
        {
            Mine(game);
            Put(game, Rock(), P0);
            Lands(game, P0, "Forest");
        }
        Spell(game, "Perilous Research", "{1}{U}");
        Assert.Equal((2, offered, board, "Foe"), (Hand(game), Offers(game), Board(game), Board(game, P1)));
    }

    [Fact]
    public void See_Beyond_shuffles_any_card_of_the_hand_away()
    {
        var game = Open(["A"]);
        var it = Hold(game, Named("See Beyond"));
        var card = Hold(game, Rock("A"));
        Hold(game, Rock("B"));
        Spell(game, it, "{1}{U}");
        Assert.Equal(("1-1 A|B|Forest|Forest", "B|Forest|Forest", Zone.Library, 39), (Offers(game), InHand(game), In(game, card), Library(game)));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.Order.Contains(card) && x.Order.Count == 39);
    }

    [Theory]
    [InlineData("P1", "20:18")]
    [InlineData("P0", "18:20")]
    public void Atrocious_Experiment_mills_before_it_draws(string target, string lives)
    {
        var game = Open([target]);
        var who = target == "P0" ? P0 : P1;
        Stack(game, who, [.. "ABCDE".Select(x => Rock(x.ToString()))]);
        Spell(game, "Atrocious Experiment", "{2}{B}");
        Assert.Equal(("C|D", "E", lives), (InHand(game, who), OnTop(game, 1, who), Lives(game)));
        Assert.StartsWith("A|", Graveyard(game, who));
    }

    [Theory]
    [InlineData("Forest|Mine", 2, "Rock")]
    [InlineData("", 0, "Forest|Mine|Rock")]
    public void Pitiless_Carnage_draws_for_what_is_sacrificed(string given, int drawn, string left)
    {
        var game = Open([given]);
        Mine(game);
        Foe(game);
        Put(game, Rock(), P0);
        Lands(game, P0, "Forest");
        Spell(game, "Pitiless Carnage", "{3}{B}");
        Assert.Equal(("0-3 Forest|Mine|Rock", drawn, left), (Offers(game), Hand(game), Board(game)));
    }

    [Fact]
    public void Pitiless_Carnage_plotted_is_free_on_a_later_turn()
    {
        var game = Open(["Mine"]);
        Mine(game);
        var it = Hold(game, Named("Pitiless Carnage"));
        Begin(game, Step.Upkeep);
        Assert.Null(Way(game, it, "{1}{B}{B}", "plot"));
        Begin(game, Step.Main1);
        Spell(game, it, "{1}{B}{B}", "plot");
        Assert.Equal((Zone.Exile, 0), (In(game, it), Hand(game)));
        Assert.Null(Way(game, it, "", "plotted"));
        Next(game, P1);
        Next(game, P0);
        Spell(game, it, "", "plotted");
        Assert.Equal((1, "", Zone.Graveyard), (Hand(game), Board(game), In(game, it)));
    }

    [Theory]
    [InlineData("Damnable Pact", "{3}{B}{B}", "P1", 0, 3, "20:17")]
    [InlineData("Damnable Pact", "{2}{B}{B}", "P0", 2, 0, "18:20")]
    [InlineData("Sphinx's Revelation", "{3}{W}{U}{U}", null, 3, 0, "23:20")]
    [InlineData("Sphinx's Revelation", "{W}{U}{U}", null, 0, 0, "20:20")]
    public void Draws_as_many_as_was_paid_for(string card, string mana, string target, int mine, int theirs, string lives)
    {
        var game = Open([target]);
        Spell(game, card, mana, x: true);
        Assert.Equal((mine, theirs, lives), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Theory]
    [InlineData(null, "Small", 4, 16)]
    [InlineData("casualty", "Mine|Small", 2, 18)]
    public void Cut_of_the_Profits_is_copied_for_a_creature_of_power_three(string no, string board, int drawn, int life)
    {
        var game = Open(me: new Do(no: no));
        Mine(game, power: 3);
        Mine(game, "Small");
        Spell(game, "Cut of the Profits", "{2}{B}{B}", x: true);
        Assert.Equal((board, drawn, life), (Board(game), Hand(game), Life(game)));
    }

    static bool CanTurnUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    static void FaceUp(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana)) Assert.False(CanTurnUp(game, id, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, id, mana), "can't be turned up");
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Settle(game);
        Assert.Equal((false, 0), (game.State.Object(id).FaceDown, game.P0().Pool.Total));
    }

    /// <summary>Discards a card with madness, with this mana to cast it.</summary>
    static ObjectId Mad(Game game, string card, string mana)
    {
        var id = Hold(game, Named(card));
        Pool(game, mana);
        game.Discard(P0, id);
        Settle(game);
        return id;
    }

    [Fact]
    public void Ghastly_Conscription_manifests_the_creatures_of_a_graveyard()
    {
        var game = Open(["P1"]);
        var angel = Bury(game, Named("Serra Angel"), P1);
        var bear = Bury(game, Body("Bear"), P1);
        var shock = Bury(game, Named("Shock"), P1);
        var mine = Bury(game, Body("Own"));
        Spell(game, "Ghastly Conscription", "{5}{B}{B}");
        Assert.Equal(("1-1 P0|P1", "Battlefield,Battlefield,Graveyard,Graveyard"), (Offers(game), Zones(game, angel, bear, shock, mine)));
        Assert.All(new[] { angel, bear }, x => Assert.Equal((true, P0, "2/2 Colorless Creature"), (game.State.Object(x).FaceDown, Whose(game, x), Looks(game, x))));
        FaceUp(game, angel, "{3}{W}{W}");
        Assert.Equal(("4/4 White Creature Angel", P0, true), (Looks(game, angel), Whose(game, angel), Has(game, angel, "Flying")));
    }

    [Fact]
    public void Extract_Power_steals_the_top_card_of_each_library()
    {
        var game = Open();
        var (mine, theirs) = (Top(game, "Divination"), Top(game, "Serra Angel", P1));
        Spell(game, "Extract Power", "{5}{U}");
        Assert.Equal(("Exile,Exile", true, true), (Zones(game, mine, theirs), game.State.Object(mine).FaceDown, game.State.Object(theirs).FaceDown));
        Next(game, P1);
        Assert.Null(Way(game, theirs, "{4}{W}{W}{W}", by: P1) ?? Way(game, theirs, "", "free", P1));
        Next(game, P0);
        Spell(game, theirs, "", "free");
        Assert.Equal((P0, "4/4 White Creature Angel"), (Whose(game, theirs), Looks(game, theirs)));
        Spell(game, mine, "", "free");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, mine)));
    }

    [Fact]
    public void Extract_Power_lets_you_play_a_land_too()
    {
        var game = Open();
        var land = Top(game, "Plains", P1);
        Spell(game, "Extract Power", "{5}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Assert.Equal((Zone.Battlefield, P0), (In(game, land), Whose(game, land)));
    }

    [Theory]
    [InlineData("Bear", "Bear", "Forest|Rock|Shock|Split the Spoils")]
    [InlineData("Forest", "Forest|Rock", "Bear|Shock|Split the Spoils")]
    [InlineData("", "", "Bear|Forest|Rock|Shock|Split the Spoils")]
    public void Split_the_Spoils_gives_the_pile_an_opponent_picks(string picked, string hand, string graveyard)
    {
        var game = Open(["Bear|Forest|Rock", picked == "" ? "" : "Bear"], them: new Do(says: picked));
        Bury(game, Rock("Theirs"), P1);
        foreach (var card in new[] { Body("Bear"), Named("Forest"), Rock(), Named("Shock") }) Bury(game, card);
        Spell(game, "Split the Spoils", "{2}{G}");
        Assert.Equal(("0-3 Bear|Forest|Rock; 0-3 Bear|Forest|Rock", hand, graveyard), (Offers(game), InHand(game), Graveyard(game)));
        Assert.Single(Of(game, P1).Asked, x => x.StartsWith("Choose a pile"));
    }

    [Fact]
    public void Demonic_Bargain_exiles_thirteen_cards_before_it_searches()
    {
        var game = Open(["Relic"]);
        Stack(game, P0, [.. Enumerable.Repeat(Rock("Lost"), 13), Rock("Kept"), Rock("Relic")]);
        Spell(game, "Demonic Bargain", "{2}{B}");
        Assert.Equal(("Relic", string.Join("|", Enumerable.Repeat("Lost", 13)), 41), (InHand(game), Exiled(game), Library(game)));
        Assert.DoesNotContain("Lost", Offers(game));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.Order.Count == 41);
    }

    [Fact]
    public void Aether_Snap_undoes_counters_and_tokens()
    {
        var game = Open();
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 2);
        Count(game, foe, "-1/-1", 1);
        Count(game, foe, "charge", 1);
        var walker = Put(game, Named("Ajani Goldmane"), P1);
        game.Emit(new PoisonChanged(P1, 1));
        Centaur(game);
        Cast(game, "Raise the Alarm", P1);
        Spell(game, "Aether Snap", "{3}{B}{B}");
        Assert.Equal(("Foe 2/2, Mine 2/2", 0, 0, Zone.Graveyard, 1), (Sizes(game), Counters(game, mine), Counters(game, foe, "charge"), In(game, walker), game.P1().Poison));
        Assert.Empty(Tokens(game).Concat(Tokens(game, P1)));
    }

    [Theory]
    [InlineData("Foe", "Centaur", "1/1 Red Creature Goblin; 1/1 Red Creature Goblin; 3/3 Green Creature Centaur; 3/3 Green Creature Centaur", "Centaur|Goblin|Goblin")]
    [InlineData("Centaur", "Goblin", "1/1 Red Creature Goblin; 1/1 Red Creature Goblin; 1/1 Red Creature Goblin", "Goblin|Goblin")]
    public void Trostanis_Judgment_exiles_before_it_populates(string exiled, string copied, string made, string offered)
    {
        var game = Open([exiled, copied]);
        var foe = Foe(game);
        Centaur(game);
        Cast(game, "Dragon Fodder");
        Spell(game, "Trostani's Judgment", "{5}{W}");
        Assert.Equal((made, $"1-1 {offered}", exiled == "Foe" ? Zone.Exile : Zone.Battlefield), (Made(game), Of(game).Offers[^1], In(game, foe)));
    }

    [Fact]
    public void Contraband_Livestock_gives_the_controller_an_Ox_a_Boar_or_a_Goat()
    {
        var seen = new HashSet<string>();
        for (var before = 0; before < 200 && seen.Count < 3; before++)
        {
            var game = Open(["Mine"]);
            for (var i = 0; i < before; i++) game.Rng.Next(20);
            var mine = Mine(game);
            game.Emit(new ControlChanged(mine, P1));
            Spell(game, "Contraband Livestock", "{1}{W}");
            var rolled = Assert.Single(game.LastDice);
            var made = rolled switch { <= 9 => "4/4 Green Creature Ox", <= 19 => "2/2 Green Creature Boar", _ => "0/1 White Creature Goat" };
            Assert.Equal((Zone.Exile, made, ""), (In(game, mine), Made(game, P1), Made(game)));
            seen.Add(made);
        }
        Assert.Equal(3, seen.Count);
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Foe")]
    public void Morbid_Bloom_makes_a_Saproling_for_each_toughness(string target)
    {
        var game = Open([target]);
        Bury(game, Body("Mine", power: 1, toughness: 3));
        Bury(game, Body("Foe", power: 1, toughness: 3), P1);
        Bury(game, Rock());
        Spell(game, "Morbid Bloom", "{4}{B}{G}");
        Assert.Equal(("1-1 Foe|Mine", Zone.Exile, string.Join("; ", Enumerable.Repeat("1/1 Green Creature Saproling", 3))), (Offers(game), game.Find(target).Zone, Made(game)));
    }

    [Theory]
    [InlineData("{G}{G}{G}{R}", Zone.Battlefield)]
    [InlineData("{G}{G}{R}{R}", Zone.Graveyard)]
    public void Outmuscle_saves_the_creature_for_three_green_mana(string mana, Zone zone)
    {
        var game = Open(["Mine", "Foe"]);
        var (mine, foe) = (Mine(game), Foe(game, power: 3, toughness: 3));
        Assert.Null(Way(game, Hold(game, Named("Outmuscle")), "{R}{R}{R}{R}"));
        Spell(game, "Outmuscle", mana, x: true);
        Assert.Equal(("1-1 Mine; 1-1 Foe", zone, Zone.Graveyard), (Offers(game), In(game, mine), In(game, foe)));
        if (zone != Zone.Battlefield) return;
        Assert.Equal((1, 3, true), (Counters(game, mine), Damage(game, mine), Has(game, mine, "Indestructible")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Fact]
    public void Din_of_the_Fireherd_counts_its_own_Elemental_among_the_black_and_the_red()
    {
        var game = Open(them: new Do("A|B|Plains|Island"));
        Mine(game, "Dark", cost: "{B}");
        Mine(game);
        foreach (var name in "ABC") Foe(game, name.ToString(), cost: "{R}");
        Lands(game, P1, "Plains", "Island", "Swamp");
        Lands(game, P0, "Forest");
        Spell(game, "Din of the Fireherd", "{5}{B}{R}{B}");
        Assert.Equal(("5/5 Black Red Creature Elemental", "C|Island|Swamp", "Dark|Elemental|Forest|Mine"), (Made(game), Board(game, P1), Board(game)));
    }

    [Theory]
    [InlineData("A|B", "X|Z", "C", "Plains|Y")]
    [InlineData("", "X", "A|B|C", "Plains|X|Y|Z")]
    public void Last_Rites_takes_a_card_for_each_you_discard(string given, string taken, string mine, string theirs)
    {
        var game = Open(["P1", given, taken]);

        var it = Hold(game, Named("Last Rites"));
        Hold(game, P0, Rock("A"), Rock("B"), Rock("C"));
        Hold(game, P1, Named("Plains"), Rock("X"), Rock("Y"), Rock("Z"));
        Spell(game, it, "{2}{B}");
        Assert.Equal((mine, theirs, ""), (InHand(game), InHand(game, P1), Offers(game, P1)));
    }

    [Fact]
    public void Dig_Deep_grows_a_creature_and_Colossal_Badger_follows()
    {
        var game = Open(["Mine"]);
        var mine = Mine(game);
        Foe(game);
        Bury(game, Body("Old"));
        Stack(game, P0, Body("A"), Rock(), Body("B"), Named("Forest"), Body("C"));
        var badger = Spell(game, "Colossal Badger // Dig Deep", "{1}{G}", "back");
        Assert.Equal(("1-1 Foe|Mine", 2, "A|B|Forest|Old|Rock", Zone.Exile), (Offers(game), Counters(game, mine), Graveyard(game), In(game, badger)));
        Spell(game, badger, "{5}{G}");
        Assert.Equal((23, "6/5"), (Life(game), PT(game, badger)));
    }

    [Theory]
    [InlineData("P0", "36:20")]
    [InlineData("P1", "20:36")]
    public void Life_Burst_counts_its_namesakes_in_each_graveyard(string target, string lives)
    {
        var game = Open([target]);
        Bury(game, Named("Life Burst"));
        Bury(game, Named("Life Burst"), P1);
        Bury(game, Named("Life Burst"), P1);
        Spell(game, "Life Burst", "{1}{W}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Grave_Strength_counts_every_creature_card_in_your_graveyard()
    {
        var game = Open(["Mine"]);
        var mine = Mine(game);
        Foe(game);
        Bury(game, Body("Old"));
        Bury(game, Body("Theirs"), P1);
        Stack(game, P0, Body("A"), Rock(), Body("B"), Body("C"));
        Spell(game, "Grave Strength", "{1}{B}");
        Assert.Equal(("1-1 Foe|Mine", 3, "C"), (Offers(game), Counters(game, mine), OnTop(game, 1)));
    }

    [Fact]
    public void Insurrection_takes_every_creature_for_a_turn()
    {
        var game = Open();
        var mine = Mine(game);
        var (foe, other) = (Fresh(game, Body("Foe"), P1), Fresh(game, Body("Other"), P1));
        foreach (var id in new[] { mine, foe }) game.Emit(new Tapped(id));
        Spell(game, "Insurrection", "{5}{R}{R}{R}");
        Assert.Equal(("Foe|Mine|Other", "Foe|Mine|Other"), (Sorted(game, game.State.Battlefield.Where(x => x.Controller == P0 && !x.Tapped).Select(x => x.Id)), With(game, "Haste")));
        Fight(game, [mine, foe, other]);
        Assert.Equal("20:14", Lives(game));
        Next(game, P1);
        Assert.Equal(("Mine", "Foe|Other", ""), (Board(game), Board(game, P1), With(game, "Haste")));
    }

    [Theory]
    [InlineData("Blind with Anger", 0, "1-1 Foe|Mine|Strong")]
    [InlineData("Temporary Insanity", 3, "1-1 Chief|Foe|Mine")]
    public void Steals_a_creature_for_an_attack(string card, int buried, string offered)
    {
        var game = Open(["Foe"]);
        Mine(game);
        Put(game, Body("Chief") with { Supertypes = ["Legendary"] }, P1);
        Foe(game, "Strong", power: 3);
        for (var i = 0; i < buried; i++) Bury(game, Rock());
        for (var i = 0; i < 9; i++) Bury(game, Rock(), P1);
        var foe = Fresh(game, Body("Foe"), P1);
        game.Emit(new Tapped(foe));
        Spell(game, card, "{3}{R}");
        Assert.Equal((offered, P0, false, true), (Offers(game), Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Fight(game, [foe]);
        Assert.Equal("20:18", Lives(game));
        Next(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData("", Zone.Graveyard)]
    [InlineData("Indestructible", Zone.Battlefield)]
    public void Certain_Death_drains_the_controller_either_way(string keywords, Zone zone)
    {
        var game = Open(["Mine"]);
        var mine = Mine(game, keywords: keywords);
        game.Emit(new ControlChanged(mine, P1));
        Spell(game, "Certain Death", "{5}{B}");
        Assert.Equal((zone, "22:18"), (In(game, mine), Lives(game)));
    }

    [Fact]
    public void Alms_of_the_Vein_is_cheaper_in_madness()
    {
        var game = Open();
        Spell(game, "Alms of the Vein", "{2}{B}");
        Assert.Equal("23:17", Lives(game));
        var it = Mad(game, "Alms of the Vein", "{B}");
        Assert.Equal(("26:14", Zone.Graveyard, 0), (Lives(game), In(game, it), game.P0().Pool.Total));
        it = Mad(game, "Alms of the Vein", "{R}");
        Assert.Equal(("26:14", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Archangels_Light_turns_the_graveyard_into_life_and_library()
    {
        var game = Open();
        for (var i = 0; i < 3; i++) Bury(game, Rock());
        Bury(game, Rock(), P1);
        Spell(game, "Archangel's Light", "{7}{W}");
        Assert.Equal(("26:20", "Archangel's Light", "Rock", 43), (Lives(game), Graveyard(game), Graveyard(game, P1), Library(game)));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0 && x.Order.Count == 43);
    }

    [Theory]
    [InlineData("P1", 40, 37)]
    [InlineData("P0", 37, 40)]
    public void Psychic_Drain_mills_and_heals_by_X(string target, int mine, int theirs)
    {
        var game = Open([target]);
        Spell(game, "Psychic Drain", "{3}{U}{B}", x: true);
        Assert.Equal((mine, theirs, "23:20"), (Library(game), Library(game, P1), Lives(game)));
    }

    [Theory]
    [InlineData("A|B", null, "C", true)]
    [InlineData("A|B", "reveal", "", false)]
    [InlineData("A|C", null, "", true)]
    public void Elven_Farsight_draws_for_a_creature_shown(string bottom, string no, string hand, bool shown)
    {
        var game = Open([bottom], me: new Do(no: no));
        Stack(game, P0, Rock("A"), Rock("B"), Body("C"), Body("D"));
        Spell(game, "Elven Farsight", "{G}");
        Assert.Equal(("0-3 A|B|C", hand, shown), (Offers(game), InHand(game), game.Log.OfType<Revealed>().Any(x => x.To is null)));
    }

    [Fact]
    public void Scale_Blessing_bolsters_the_weakest_first()
    {
        var game = Open();
        var (mine, big, other, foe) = (Mine(game), Mine(game, "Big", 4, 4), Mine(game, "Other", 1, 3), Foe(game, toughness: 1));
        Count(game, big, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Spell(game, "Scale Blessing", "{3}{W}");
        Assert.Equal((2, 2, 0, 1), (Counters(game, mine), Counters(game, big), Counters(game, other), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Island", "3/3 Colorless Creature Land Forest", "3/3 Colorless Creature Land Island")]
    [InlineData("Forest", "6/6 Colorless Creature Land Forest", "Colorless Land Island")]
    public void Cracked_Earth_Technique_bends_two_lands_or_one_twice(string second, string forest, string island)
    {
        var game = Open(["Forest", second]);
        var lands = Lands(game, P0, "Forest", "Island");
        Lands(game, P1, "Plains");
        Spell(game, "Cracked Earth Technique", "{4}{G}");
        Assert.Equal(("1-1 Forest|Island; 1-1 Forest|Island", forest, island, 23), (Offers(game), Looks(game, lands[0]), Looks(game, lands[1]), Life(game)));
        Assert.True(Has(game, lands[0], "Haste"));
        game.Emit(new Untapped(lands[0]));
        Dies(game, lands[0]);
        var back = game.Find("Forest", Zone.Battlefield);
        Assert.Equal((true, "Colorless Land Forest"), (back.Tapped, Looks(game, back.Id)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Assault_on_Osgiliath_speeds_Goblins_and_Orcs(bool army)
    {
        var game = Open();
        if (army) Mine(game, "Host", type: "Zombie Army", cost: "{B}");
        Mine(game);
        Mine(game, "Goblin", type: "Goblin");
        Foe(game, "Enemy", type: "Goblin");
        Spell(game, "Assault on Osgiliath", "{2}{R}{R}{R}", x: true);
        var host = game.State.Battlefield.Single(x => Now(game, x.Id).Subtypes.Contains("Army"));
        Mine(game, "Late", type: "Goblin");
        Assert.Equal((army ? "4/4 Black Creature Army Orc Zombie" : "2/2 Black Creature Army Orc", army ? 0 : 1), (Looks(game, host.Id), Tokens(game).Count));
        var named = string.Join("|", new[] { "Goblin", host.Card.Name }.Order(StringComparer.Ordinal));
        Assert.Equal((named, named), (With(game, "Haste"), With(game, "DoubleStrike")));
        Next(game, P1);
        Assert.Equal(("", ""), (With(game, "Haste"), With(game, "DoubleStrike")));
    }

    [Fact]
    public void Courage_in_Crisis_proliferates_the_counter_it_put()
    {
        var game = Open(["Mine", "Mine"]);
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Foe(game);
        Count(game, other, "+1/+1", 1);
        Spell(game, "Courage in Crisis", "{2}{G}");
        Assert.Equal(("1-1 Foe|Mine|Other; 0-2 Mine|Other", 2, 1), (Offers(game), Counters(game, mine), Counters(game, other)));
    }

    [Theory]
    [InlineData("Fierce Invocation", "{4}{R}", 2)]
    [InlineData("Wildcall", "{3}{G}{G}", 3)]
    [InlineData("Wildcall", "{G}{G}", 0)]
    public void Manifests_the_top_card_with_counters(string card, string mana, int counters)
    {
        var game = Open();
        var angel = Top(game, "Serra Angel");
        Spell(game, card, mana, x: true);
        Assert.Equal((Zone.Battlefield, true, counters, $"{2 + counters}/{2 + counters} Colorless Creature"), (In(game, angel), game.State.Object(angel).FaceDown, Counters(game, angel), Looks(game, angel)));
        FaceUp(game, angel, "{3}{W}{W}");
        Assert.Equal($"{4 + counters}/{4 + counters} White Creature Angel", Looks(game, angel));
    }

    [Theory]
    [InlineData("face-down", "A|D", "B|C|Fortune's Favor")]
    [InlineData("B, C", "B|C", "A|D|Fortune's Favor")]
    public void Fortunes_Favor_lets_you_choose_a_pile_seen_or_unseen(string says, string hand, string graveyard)
    {
        var game = Open(theirs: ["A|D"], me: new Do(says: says));
        Stack(game, P0, [.. "ABCDE".Select(x => Rock(x.ToString()))]);
        Spell(game, "Fortune's Favor", "{3}{U}");
        Assert.Equal(("0-4 A|B|C|D", hand, graveyard, "E"), (Offers(game, P1), InHand(game), Graveyard(game), OnTop(game, 1)));
        Assert.Equal("Choose a pile: (the face-down pile, 2 cards)|B, C", Of(game).Asked[^1]);
    }

    [Theory]
    [InlineData(2, "A", "B")]
    [InlineData(0, "", "Plains")]
    public void Prying_Questions_puts_a_card_of_their_choice_back(int cards, string hand, string top)
    {
        var game = Open(theirs: ["B"]);
        Hold(game, P0, Rock());
        Hold(game, P1, [.. new[] { Rock("A"), Rock("B") }.Take(cards)]);
        Spell(game, "Prying Questions", "{2}{B}");
        Assert.Equal((hand, top, "20:17", "Rock"), (InHand(game, P1), OnTop(game, 1, P1), Lives(game), InHand(game)));
    }

    [Theory]
    [InlineData(3, "C", "A|B")]
    [InlineData(1, "", "A")]
    [InlineData(0, "", "")]
    public void Witness_the_End_exiles_two_cards_of_their_choice(int cards, string hand, string exiled)
    {
        var game = Open(theirs: ["A|B"]);
        Hold(game, P0, Rock());
        Hold(game, P1, [.. new[] { Rock("A"), Rock("B"), Rock("C") }.Take(cards)]);
        var it = Spell(game, "Witness the End", "{3}{B}", settle: false);
        Assert.Empty(Now(game, it).Colors);
        Settle(game);
        Assert.Equal((hand, exiled, "20:18", "Rock"), (InHand(game, P1), Exiled(game, P1), Lives(game), InHand(game)));
    }

    [Theory]
    [InlineData(true, "Foe|Rock")]
    [InlineData(false, "Rock")]
    public void Geths_Verdict_takes_a_creature_of_their_choice_and_a_life(bool creatures, string left)
    {
        var game = Open(["P1"], ["Other"]);
        Mine(game);
        Put(game, Rock(), P1);
        if (creatures)
        {
            Foe(game);
            Foe(game, "Other");
        }
        Spell(game, "Geth's Verdict", "{B}{B}");
        Assert.Equal(("1-1 P0|P1", creatures ? "1-1 Foe|Other" : "", left, "Mine", "20:19"), (Offers(game), Offers(game, P1), Board(game, P1), Board(game), Lives(game)));
    }

    [Theory]
    [InlineData("Corpse Churn", "{1}{B}", "Old", "Bear|Old", "Old", "Bear|Corpse Churn|Forest|Rock")]
    [InlineData("Corpse Churn", "{1}{B}", "", "", "", "Bear|Corpse Churn|Forest|Old|Rock")]
    [InlineData("Grapple with the Past", "{1}{G}", "Forest", "Bear|Forest|Old", "Forest", "Bear|Grapple with the Past|Old|Rock")]
    [InlineData("Grapple with the Past", "{1}{G}", "Bear", "Bear|Forest|Old", "Bear", "Forest|Grapple with the Past|Old|Rock")]
    public void Mills_three_and_may_bring_one_back(string card, string mana, string chosen, string offered, string hand, string graveyard)
    {
        var game = Open([chosen], me: new Do(no: chosen == "" ? "return" : null));
        Bury(game, Body("Old"));
        Bury(game, Body("Theirs"), P1);
        Stack(game, P0, Body("Bear"), Rock(), Named("Forest"), Rock("Deep"));
        Spell(game, card, mana);
        Assert.Equal((offered, hand, graveyard, "Deep"), (Offers(game).Replace("1-1 ", ""), InHand(game), Graveyard(game), OnTop(game, 1)));
    }

    [Fact]
    public void Drown_in_Filth_counts_the_lands_in_your_graveyard()
    {
        var game = Open(["Foe"]);
        var foe = Foe(game, power: 5, toughness: 5);
        Mine(game);
        Bury(game, Named("Forest"));
        Bury(game, Named("Plains"), P1);
        Stack(game, P0, Named("Forest"), Rock(), Named("Island"), Rock(), Rock("Deep"));
        Spell(game, "Drown in Filth", "{B}{G}");
        Assert.Equal(("1-1 Foe|Mine", "2/2", "Deep"), (Offers(game), PT(game, foe), OnTop(game, 1)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Joraga_Invocation_has_each_creature_blocked_if_able()
    {
        var game = Open();
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var (foe, guard) = (Foe(game), Foe(game, "Guard"));
        Spell(game, "Joraga Invocation", "{4}{G}{G}");
        Assert.Equal("Foe 2/2, Guard 2/2, Mine 5/5, Other 5/5", Sizes(game));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [mine, other]);
        Assert.Equal(2, new[] { mine, other }.Count(x => new[] { foe, guard }.Count(y => game.State.Object(y).Blocks(x)) == 1));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("Foe 2/2, Guard 2/2, Mine 2/2, Other 2/2", Sizes(game));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [mine, other]);
        Assert.DoesNotContain(new[] { foe, guard }, x => game.State.Object(x).Blocks(mine) || game.State.Object(x).Blocks(other));
    }

    [Fact]
    public void Deadly_Allure_lures_a_blocker_to_its_death()
    {
        var game = Open(["Mine", "Other"]);
        var (mine, other) = (Mine(game, power: 1), Mine(game, "Other", power: 1));
        var (foe, guard) = (Foe(game, toughness: 9), Foe(game, "Guard", toughness: 9));
        game.Emit(new Tapped(guard));
        var it = Spell(game, "Deadly Allure", "{B}");
        Assert.Equal("Mine", With(game, "Deathtouch"));
        Fight(game, [mine, other]);
        Assert.Equal(("Graveyard,Battlefield", "20:19"), (Zones(game, foe, other), Lives(game)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("", With(game, "Deathtouch"));
        Spell(game, it, "{G}", "with flashback");
        Assert.Equal(("Other", Zone.Exile), (With(game, "Deathtouch"), In(game, it)));
        game.Emit(new Untapped(guard));
        game.Emit(new Untapped(other));
        Fight(game, [other]);
        Assert.Equal((Zone.Graveyard, "20:19"), (In(game, guard), Lives(game)));
    }

    [Theory]
    [InlineData(null, "{U}{R}", "1-1 Foe|Other", "Foe 1/3, Mine 3/3, Other 3/3", 19)]
    [InlineData("with overload", "{3}{U}{R}", "", "Foe 1/3, Mine 3/3, Other 1/3", 18)]
    public void Chemisters_Trick_sends_them_to_attack_weakened(string way, string mana, string offered, string sizes, int life)
    {
        var game = Open(["Foe"]);
        Mine(game, power: 3, toughness: 3);
        var (foe, other) = (Foe(game, power: 3, toughness: 3), Foe(game, "Other", power: 3, toughness: 3));
        Next(game, P1);
        Spell(game, "Chemister's Trick", mana, way);
        Assert.Equal((offered, sizes), (Offers(game), Sizes(game)));
        Fight(game, []);
        Assert.Equal((true, way is not null, life), (Tapped(game, foe), Tapped(game, other), Life(game)));
        Next(game, P0);
        Assert.Equal("Foe 3/3, Mine 3/3, Other 3/3", Sizes(game));
    }

    [Theory]
    [InlineData("Serra Angel")]
    [InlineData("Shock")]
    public void Covetous_Urge_takes_a_card_to_cast_with_any_mana(string card)
    {
        var game = Open(["P1", card, "P1"]);

        var (angel, shock) = (Hold(game, Named("Serra Angel"), P1), Bury(game, Named("Shock"), P1));
        Hold(game, Named("Plains"), P1);
        Bury(game, Named("Plains"), P1);
        Spell(game, "Covetous Urge", "{U}{B}{U}{B}");
        var taken = card == "Shock" ? shock : angel;
        Assert.Equal((Zone.Exile, "1-1 Serra Angel|Shock"), (In(game, taken), Of(game).Offers[^1]));
        Next(game, P1);
        Assert.Null(Way(game, taken, "{3}{W}{W}{R}", by: P1));
        Next(game, P0);
        Assert.Null(Way(game, taken, ""));
        Spell(game, taken, card == "Shock" ? "{G}" : "{G}{G}{G}{G}{G}", x: true);
        if (card == "Shock") Assert.Equal(("20:18", Zone.Graveyard), (Lives(game), In(game, shock)));
        else Assert.Equal((P0, Zone.Battlefield), (Whose(game, angel), In(game, angel)));
    }

    [Theory]
    [InlineData(null, "untap", "")]
    [InlineData(null, "tap", "Foe|Rock")]
    [InlineData("tap or untap", "tap", "Rock")]
    public void Hidden_Strings_pulls_two_different_permanents(string no, string says, string tapped)
    {
        var game = Open(["Foe", "Rock"], me: new Do(no: no ?? "cipher", says: says == "untap" ? "untap" : null));
        var foe = Foe(game);
        var rock = Put(game, Rock(), P0);
        game.Emit(new Tapped(rock));
        if (says == "untap") game.Emit(new Tapped(foe));
        Spell(game, "Hidden Strings", "{1}{U}");
        Assert.Equal(("1-1 Foe|Rock; 1-1 Rock", tapped), (Offers(game), Sorted(game, game.State.Battlefield.Where(x => x.Tapped).Select(x => x.Id))));
    }

    [Fact]
    public void Hidden_Strings_encoded_pulls_again_when_the_creature_hits()
    {
        var game = Open(["Foe", "Rock", "Mine", "Other", "Mine"], me: new Do(says: "untap"));
        var (mine, foe) = (Mine(game), Foe(game));
        var (rock, other) = (Put(game, Rock(), P0), Foe(game, "Other"));
        foreach (var id in new[] { foe, rock, other }) game.Emit(new Tapped(id));
        var it = Spell(game, "Hidden Strings", "{1}{U}");
        Assert.Equal((Zone.Exile, false, false, true), (In(game, it), Tapped(game, foe), Tapped(game, rock), Tapped(game, other)));
        Fight(game, [mine]);
        Assert.Equal((Zone.Exile, false, false, "20:18"), (In(game, it), Tapped(game, other), Tapped(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData("Plains", "A|B|Island|Plains")]
    [InlineData("Darksteel Citadel", "A|B|Island")]
    public void Destroy_the_Evidence_digs_to_the_next_land(string target, string graveyard)
    {
        var game = Open([target]);
        Lands(game, P1, "Plains", "Darksteel Citadel");
        Stack(game, P1, Rock("A"), Rock("B"), Named("Island"), Rock("C"));
        Spell(game, "Destroy the Evidence", "{4}{B}");
        Assert.Equal((graveyard, "C", 41), (Graveyard(game, P1), OnTop(game, 1, P1), Library(game, P1)));
    }

    [Fact]
    public void Promise_of_Loyalty_leaves_each_player_a_creature_that_wont_attack_you()
    {
        var game = Open(["Mine"], ["Foe"]);
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var (foe, ally) = (Foe(game), Foe(game, "Ally"));
        var walker = Put(game, Named("Ajani Goldmane"), P0);
        Spell(game, "Promise of Loyalty", "{4}{W}");
        Assert.Equal(("1-1 Mine|Other", "1-1 Ally|Foe"), (Offers(game), Offers(game, P1)));
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Graveyard", 1, 1), (Zones(game, mine, other, foe, ally), Counters(game, mine, "vow"), Counters(game, foe, "vow")));
        Next(game, P1);
        Foe(game, "Late");
        Assert.Equal("", Attacks(game, foe, TargetRef.Of(P0)) + Attacks(game, foe, TargetRef.Of(walker)));
        Count(game, foe, "vow", -1);
        Assert.Equal("yes yes", $"{Attacks(game, foe, TargetRef.Of(P0))} {Attacks(game, foe, TargetRef.Of(walker))}");
        Next(game, P0);
        Assert.Equal("yes", Attacks(game, mine, TargetRef.Of(P1)));
    }

    /// <summary>"yes" if the engine offers this creature to attack that player or planeswalker.</summary>
    static string Attacks(Game game, ObjectId creature, TargetRef defender)
    {
        var who = Of(game, Whose(game, creature));
        who.LastAttack = null;
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) Combat(game, step, []);
        game.Emit(new CombatEnded());
        return who.LastAttack?.LegalAttacks?.Contains((creature, defender)) == true ? "yes" : "";
    }

    [Theory]
    [InlineData("Deathtouch")]
    [InlineData("Lifelink")]
    public void Alchemists_Gift_gives_the_keyword_you_choose(string keyword)
    {
        var game = Open(["Mine"], me: new Do(says: keyword));
        var mine = Mine(game);
        Foe(game);
        Spell(game, "Alchemist's Gift", "{B}");
        Assert.Equal(("1-1 Foe|Mine", "3/3", keyword == "Deathtouch", keyword == "Lifelink"), (Offers(game), PT(game, mine), Has(game, mine, "Deathtouch"), Has(game, mine, "Lifelink")));
        Next(game, P1);
        Assert.Equal(("2/2", false, false), (PT(game, mine), Has(game, mine, "Deathtouch"), Has(game, mine, "Lifelink")));
    }

    [Fact]
    public void Windborne_Charge_needs_two_creatures()
    {
        var game = Open(["Mine|Other"]);
        Mine(game);
        Foe(game);
        Assert.False(Can(game, "Windborne Charge", "{2}{W}{W}"));
        Mine(game, "Other");
        Mine(game, "Third");
        Spell(game, "Windborne Charge", "{2}{W}{W}");
        Assert.Equal(("2-2 Mine|Other|Third", "Foe 2/2, Mine 4/4, Other 4/4, Third 2/2", "Mine|Other"), (Offers(game), Sizes(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal(("Foe 2/2, Mine 2/2, Other 2/2, Third 2/2", ""), (Sizes(game), With(game, "Flying")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Abandon_Reason_strikes_first_with_up_to_two(bool mad)
    {
        var game = Open(["Mine|Other"]);
        foreach (var name in new[] { "Mine", "Other", "Third" }) Mine(game, name);
        var it = mad ? Mad(game, "Abandon Reason", "{1}{R}") : Spell(game, "Abandon Reason", "{2}{R}");
        Assert.Equal(("0-2 Mine|Other|Third", "Mine 3/2, Other 3/2, Third 2/2", "Mine|Other", Zone.Graveyard, 0), (Offers(game), Sizes(game), With(game, "FirstStrike"), In(game, it), game.P0().Pool.Total));
        Next(game, P1);
        Assert.Equal(("Mine 2/2, Other 2/2, Third 2/2", ""), (Sizes(game), With(game, "FirstStrike")));
    }

    [Theory]
    [InlineData("Vampiric Fury", "{1}{R}", "4/2", "FirstStrike")]
    [InlineData("And They Shall Know No Fear", "{1}{W}", "3/2", "Indestructible")]
    public void Strengthens_your_Vampires(string card, string mana, string size, string keyword)
    {
        var game = Open(me: new Do(says: "Vampire"));
        Mine(game, "Dracula", type: "Vampire Noble");
        Mine(game);
        Foe(game, type: "Vampire");
        Spell(game, card, mana);
        Mine(game, "Late", type: "Vampire");
        Assert.Equal(($"Dracula {size}, Foe 2/2, Late 2/2, Mine 2/2", "Dracula"), (Sizes(game), With(game, keyword)));
        Next(game, P1);
        Assert.Equal(("Dracula 2/2, Foe 2/2, Late 2/2, Mine 2/2", ""), (Sizes(game), With(game, keyword)));
    }

    [Theory]
    [InlineData("Other", "Foe 2/2, Mine 4/2, Other 2/4", "Other")]
    [InlineData("", "Foe 2/2, Mine 4/2, Other 2/2", "")]
    public void Rally_Maneuver_helps_one_to_strike_and_another_to_stand(string second, string sizes, string lifelink)
    {
        var game = Open(["Mine", second]);
        Mine(game);
        Mine(game, "Other");
        Foe(game);
        Spell(game, "Rally Maneuver", "{2}{W}");
        Assert.Equal(("1-1 Foe|Mine|Other; 0-1 Foe|Other", sizes, "Mine", lifelink), (Offers(game), Sizes(game), With(game, "FirstStrike"), With(game, "Lifelink")));
        Next(game, P1);
        Assert.Equal(("Foe 2/2, Mine 2/2, Other 2/2", "", ""), (Sizes(game), With(game, "FirstStrike"), With(game, "Lifelink")));
    }

    [Fact]
    public void Rally_the_Forces_helps_attackers_even_when_the_fight_is_over()
    {
        var game = Open();
        var mine = Mine(game);
        Mine(game, "Idler");
        Foe(game);
        Attack(game, mine);
        Spell(game, "Rally the Forces", "{2}{R}");
        Assert.Equal(("Foe 2/2, Idler 2/2, Mine 3/2", "Mine"), (Sizes(game), With(game, "FirstStrike")));
        game.Emit(new CombatEnded());
        Assert.Equal(("3/2", "Mine"), (PT(game, mine), With(game, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("2/2", ""), (PT(game, mine), With(game, "FirstStrike")));
    }

    [Fact]
    public void Furious_Resistance_helps_a_blocker()
    {
        var game = Open(["Foe"]);
        var (mine, foe) = (Mine(game), Foe(game));
        Foe(game, "Idler");
        Assert.False(Can(game, "Furious Resistance", "{R}"));
        Attack(game, mine);
        Block(game, (foe, mine));
        Spell(game, "Furious Resistance", "{R}");
        Assert.Equal(("1-1 Foe", "Foe 5/2, Idler 2/2, Mine 2/2", "Foe"), (Offers(game), Sizes(game), With(game, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("2/2", ""), (PT(game, foe), With(game, "FirstStrike")));
    }

    [Fact]
    public void Wind_Shear_brings_flying_attackers_down()
    {
        var game = Open();
        var (mine, other) = (Mine(game, power: 4, toughness: 4, keywords: "Flying"), Mine(game, "Other"));
        Mine(game, "Idler", keywords: "Flying");
        Attack(game, mine, other);
        Spell(game, "Wind Shear", "{2}{G}");
        Assert.Equal(("Idler 2/2, Mine 2/2, Other 2/2", "Idler"), (Sizes(game), With(game, "Flying")));
        Next(game, P1);
        Assert.Equal(("4/4", "Idler|Mine"), (PT(game, mine), With(game, "Flying")));
    }

    [Fact]
    public void Mind_Drain_mills_the_opponent_as_well()
    {
        var game = Open(theirs: ["A|B"]);
        Hold(game, P1, Rock("A"), Rock("B"), Rock("C"));
        Top(game, Rock("Relic"), P1);
        Spell(game, "Mind Drain", "{2}{B}");
        Assert.Equal(("C", "A|B|Relic", "Mind Drain", "21:19"), (InHand(game, P1), Graveyard(game, P1), Graveyard(game), Lives(game)));
    }

    [Fact]
    public void Nicol_Bolas_Planeswalker_strips_the_opponent_of_hand_and_board()
    {
        var game = Open(["P1"]);
        var bolas = Put(game, "Nicol Bolas, Planeswalker");
        Count(game, bolas, "loyalty", 9 - game.State.Object(bolas).CountersOf("loyalty"));
        Mine(game);
        for (var i = 0; i < 8; i++) Foe(game);
        Hold(game, P1, [.. Enumerable.Repeat(Rock(), 8)]);
        game.Take(Abilities(game, bolas).First(x => x.Text.Contains('9')), P0);
        Settle(game);
        Assert.Equal(("Rock", "Foe", "Mine", "20:13"), (InHand(game, P1), Board(game, P1), Board(game), Lives(game)));
    }
}
