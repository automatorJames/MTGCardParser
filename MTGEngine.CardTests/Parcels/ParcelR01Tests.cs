namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of report 20261231-163612: who is asked by "unless you pay …", with both players able to and the opponent willing.</summary>
public sealed class ParcelR01Tests : CardPlay
{
    /// <summary>Answers as another does, and keeps the yes-or-no questions it was asked.</summary>
    sealed class Heard(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Questions { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo)
                Questions.Add(decision.Prompt);
            return by.Decide(state, decision);
        }
    }

    sealed record Table(Game Game, Heard[] Asked);

    /// <summary>Both players have a creature, two tapped Islands, a creature card in hand, one in the graveyard, and 20 mana; <paramref name="payer"/> pays or not, the other always would.</summary>
    static Table Set(bool pays, PlayerId? payer = null)
    {
        Do[] players = [.. new[] { P0, P1 }.Select(x => new Do("Spare|Island|Held", yes: pays || x != (payer ?? P0)))];
        Heard[] asked = [.. players.Select(x => new Heard(x))];
        var game = Start(asked[0], asked[1]);
        // (Who attacks and blocks is told to these: CardPlay.Combat.)
        _agents.AddOrUpdate(game, players);
        foreach (var player in new[] { P0, P1 })
        {
            Put(game, Creature("Spare"), player);
            foreach (var _ in new[] { 1, 2 })
                game.Emit(new Tapped(Put(game, "Island", player)));
            Put(game, Creature("Held"), player, Zone.Hand);
            Put(game, Creature("Buried"), player, Zone.Graveyard);
            Mana(game, 4, player);
        }
        return new(game, asked);
    }

    /// <summary>What a player has less of than at the start, and what became of the permanent: "3 life, tapped".</summary>
    static string Lost(Game game, PlayerId who, ObjectId? about = null)
    {
        var lost = new List<string>();
        void Less(int by, string what) { if (by != 0) lost.Add($"{by} {what}"); }
        Less(20 - game.State.Player(who).Pool.Total, "mana");
        Less(20 - Life(game, who), "life");
        Less(1 - On(game, "Spare", who), "Spare");
        Less(2 - On(game, "Island", who), "Island");
        Less(1 - game.State.Player(who).Hand.Count(x => game.State.Object(x).Card.Name == "Held"), "card");
        if (about is { } id)
        {
            var it = game.State.Object(id);
            if (it.Zone != Zone.Battlefield)
                lost.Add(it.Zone.ToString());
            else if (it.PhasedOut)
                lost.Add("phased out");
            else if (it.Tapped)
                lost.Add("tapped");
        }
        return string.Join(", ", lost);
    }

    static ObjectId Spare(Game game, PlayerId of) => game.State.Battlefield.Single(x => x.Card.Name == "Spare" && x.Controller == of).Id;

    static void Only(Table table, PlayerId asked, int times = 1)
    {
        Assert.Equal(times, table.Asked[asked.Value].Questions.Count);
        Assert.Empty(table.Asked[1 - asked.Value].Questions);
    }

    [Theory]
    [InlineData(true, "2 mana")]
    [InlineData(false, "3 life")]
    public void Hasran_Ogress_asks_the_one_who_attacks_with_it_for_two_mana(bool pays, string lost)
    {
        var (game, asked) = Set(pays);
        var ogress = Play(game, "Hasran Ogress", "{B}{B}");
        Mana(game);
        Attack(game, ogress);
        Assert.Equal(lost, Lost(game, P0));
        Assert.Equal("", Lost(game, P1));
        Only(new(game, asked), P0);
    }

    [Theory]
    [InlineData("Force of Nature", "4 mana", "8 life")]
    [InlineData("Minion of Tevesh Szat", "2 mana", "2 life")]
    [InlineData("Mishra's War Machine", "1 card", "3 life, tapped")]
    [InlineData("Minion of Leshrac", "1 Spare", "5 life, tapped")]
    [InlineData("Cosmic Horror", "6 mana", "7 life, Graveyard")]
    [InlineData("Psychic Allergy", "2 Island", "Graveyard")]
    [InlineData("Demonic Hordes", "3 mana", "1 Island, tapped")]
    [InlineData("Elder Spawn", "1 Island", "6 life, Graveyard")]
    [InlineData("Apocalypse Demon", "1 Spare", "tapped")]
    [InlineData("Carnophage", "1 life", "tapped")]
    [InlineData("Sangrophage", "2 life", "tapped")]
    [InlineData("Heavyweight Demolisher", "3 mana", "tapped")]
    [InlineData("Vaporous Djinn", "2 mana", "phased out")]
    [InlineData("Warping Wurm", "4 mana", "phased out")]
    [InlineData("Arcades Sabboth", "3 mana", "Graveyard")]
    public void Unless_you_at_your_upkeep_asks_you(string name, string paid, string unpaid)
    {
        foreach (var pays in new[] { true, false })
        {
            var table = Set(pays);
            var game = table.Game;
            var it = Put(game, name);
            Begin(game, Step.Upkeep);
            Assert.Equal(pays ? paid : unpaid, Lost(game, P0, it));
            Assert.Equal("", Lost(game, P1));
            Only(table, P0);
        }
    }

    [Theory]
    [InlineData("The Tabernacle at Pendrell Vale", "1 mana", "1 Spare, Graveyard")]
    [InlineData("Morgul-Knife Wound", "2 life", "1 Spare, Exile")]
    [InlineData("Withercrown", "1 Spare, Graveyard", "1 life")]
    [InlineData("Custody Battle", "1 Island", "1 Spare")]
    public void Unless_you_in_an_ability_their_creature_was_given_asks_them(string name, string paid, string unpaid)
    {
        foreach (var pays in new[] { true, false })
        {
            var table = Set(pays, P1);
            var game = table.Game;
            var spare = Spare(game, P1);
            var source = Put(game, name);
            if (game.State.Object(source).Card.IsAura)
                game.Emit(new Attached(source, spare));
            Begin(game, Step.Upkeep, P1);
            Assert.Equal(pays ? paid : unpaid, Lost(game, P1, spare));
            Assert.Equal(name == "Custody Battle" && !pays ? "-1 Spare" : "", Lost(game, P0));
            Only(table, P1);
        }
    }

    [Theory]
    [InlineData(true, "2 mana")]
    [InlineData(false, "1 Spare, Graveyard")]
    public void Musician_has_the_creatures_controller_pay_for_each_music_counter(bool pays, string lost)
    {
        var table = Set(pays, P1);
        var game = table.Game;
        var musician = Put(game, "Musician");
        game.MoveToZone(Spare(game, P0), Zone.Exile);
        var spare = Spare(game, P1);
        foreach (var _ in new[] { 1, 2 })
        {
            game.Emit(new Untapped(musician));
            game.Take(Abilities(game, musician).First(), P0);
            Settle(game);
        }
        Assert.Equal(2, Counters(game, spare, "music"));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(lost, Lost(game, P1, spare));
        Assert.Equal("1 Spare", Lost(game, P0));
        Only(table, P1);
    }

    [Theory]
    [InlineData("Body Snatcher", "{2}{B}{B}", "1 card", "Exile")]
    [InlineData("Demonlord of Ashmouth", "{2}{B}{B}", "1 Spare", "Exile")]
    [InlineData("Balduvian Horde", "{2}{R}{R}", "1 card", "Graveyard")]
    public void Unless_you_as_it_enters_asks_you(string name, string cost, string paid, string unpaid)
    {
        foreach (var pays in new[] { true, false })
        {
            var table = Set(pays);
            var game = table.Game;
            var it = Play(game, name, cost);
            Mana(game, 4);
            Assert.Equal(pays ? paid : unpaid, Lost(game, P0, it));
            Assert.Equal("", Lost(game, P1));
            Only(table, P0);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mana_Vortex_and_a_spell_under_Blood_Funnel_are_countered_unless_their_caster_sacrifices(bool pays)
    {
        foreach (var (funnel, cost, paid) in new[] { (false, "{1}{U}{U}", "1 Island"), (true, "{U}{U}", "1 Spare") })
        {
            var table = Set(pays);
            var game = table.Game;
            if (funnel)
                Put(game, "Blood Funnel");
            var spell = Play(game, funnel ? "Counsel of the Soratami" : "Mana Vortex", funnel ? "{U}" : cost);
            Mana(game, 4);
            Assert.Equal(pays ? paid : "", Lost(game, P0));
            Assert.Equal(pays && !funnel ? Zone.Battlefield : Zone.Graveyard, In(game, spell));
            if (funnel)
                Assert.Equal(pays ? 3 : 1, Hand(game));
            Assert.Equal("", Lost(game, P1));
            Only(table, P0);
        }
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    public void Goblin_Flotilla_asks_its_controller_in_each_combat_or_its_blocker_gains_first_strike(bool pays, int turn)
    {
        var table = Set(pays);
        var game = table.Game;
        var flotilla = Put(game, "Goblin Flotilla");
        var foe = Put(game, Creature("Foe"), P1);
        foreach (var id in game.State.Battlefield.Where(x => x.Card.Name == "Island").Select(x => x.Id).ToList())
            game.MoveToZone(id, Zone.Exile);
        if (turn == 1)
            Next(game, P1);
        foreach (var player in new[] { P0, P1 })
        {
            game.Emit(new PoolEmptied(player));
            Mana(game, 4, player);
        }
        Begin(game, Step.BeginCombat, game.State.ActivePlayer);
        Assert.Equal(pays ? 19 : 20, game.State.Player(P0).Pool.Total);
        Assert.Equal(20, game.State.Player(P1).Pool.Total);
        Only(table, P0);
        Combat(game, Step.DeclareAttackers, [turn == 0 ? flotilla : foe]);
        Combat(game, Step.DeclareBlockers, [], turn == 0 ? (foe, flotilla) : (flotilla, foe));
        Assert.NotNull(game.State.Object(turn == 0 ? foe : flotilla).Blocking);
        Assert.Equal((!pays, false), (Has(game, foe, "FirstStrike"), Has(game, flotilla, "FirstStrike")));
    }

    [Fact]
    public void Goblin_Flotilla_gives_each_blocker_first_strike_in_the_combat_it_was_not_paid_for_alone()
    {
        var (game, _) = Set(true);
        var flotilla = Put(game, "Goblin Flotilla");
        ObjectId[] foes = [.. new[] { "First", "Second", "Third" }.Select(x => Put(game, Creature(x, 0, 9), P1))];
        foreach (var id in game.State.Battlefield.Where(x => x.Card.Name == "Island").Select(x => x.Id).ToList())
            game.MoveToZone(id, Zone.Exile);
        game.Emit(new PoolEmptied(P0));
        Fight(game, [flotilla], (foes[0], flotilla), (foes[1], flotilla));
        Assert.Equal([true, true, false], foes.Select(x => Has(game, x, "FirstStrike")));
        game.Emit(new Untapped(flotilla));
        Mana(game);
        Fight(game, [flotilla], (foes[2], flotilla));
        Assert.Contains((foes[2], flotilla), game.Log.OfType<BlockersDeclared>().Last().Blocks);
        Assert.False(Has(game, foes[2], "FirstStrike"));
    }

    [Theory]
    [InlineData(2, true, Zone.Battlefield, 0)]
    [InlineData(2, false, Zone.Hand, null)]
    [InlineData(1, true, Zone.Hand, null)]
    public void Magmatic_Sprinter_stays_if_its_controller_removes_two_oil_counters(int oil, bool pays, Zone zone, int? left)
    {
        var table = Set(pays);
        var game = table.Game;
        var sprinter = Put(game, "Magmatic Sprinter");
        Count(game, sprinter, "oil", oil);
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, sprinter));
        if (left is { } oils)
            Assert.Equal(oils, Counters(game, sprinter, "oil"));
        Assert.Empty(table.Asked[1].Questions);
    }

    [Theory]
    [InlineData(true, "4 mana")]
    [InlineData(false, "2 life")]
    public void Delaying_Shield_asks_its_controller_for_each_counter(bool pays, string lost)
    {
        var table = Set(pays);
        var game = table.Game;
        Count(game, Put(game, "Delaying Shield"), "delay", 2);
        Begin(game, Step.Upkeep);
        Assert.Equal(lost, Lost(game, P0));
        Assert.Equal("", Lost(game, P1));
        Only(table, P0, 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Electrozoas_controller_pays_its_energy_or_it_is_tapped(bool pays)
    {
        var table = Set(pays);
        var game = table.Game;
        var zoa = Put(game, "Electrozoa");
        game.Emit(new EnergyChanged(P1, 2));
        Begin(game, Step.Main1);
        Assert.Equal(!pays, Tapped(game, zoa));
        Assert.Equal((pays ? 1 : 2, 2), (game.State.Player(P0).Energy, game.State.Player(P1).Energy));
        Only(table, P0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Qal_Sisma_Behemoth_attacks_only_if_its_controller_pays(bool pays)
    {
        var table = Set(pays);
        var game = table.Game;
        var behemoth = Put(game, "Qal Sisma Behemoth");
        foreach (var player in new[] { P0, P1 })
            game.Emit(new PoolEmptied(player));
        foreach (var island in game.State.Battlefield.Where(x => x.Card.Name == "Island").ToList())
            game.Emit(new Untapped(island.Id));
        Combat(game, Step.DeclareAttackers, [behemoth]);
        Assert.Equal(pays, game.State.Object(behemoth).Attacking);
        int Spent(PlayerId who) => game.State.Battlefield.Count(x => x.Card.Name == "Island" && x.Controller == who && x.Tapped);
        Assert.Equal((pays ? 2 : 0, 0), (Spent(P0), Spent(P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rhystic_Lightning_and_Mana_Leak_still_ask_their_controller(bool pays)
    {
        var table = Set(pays, P1);
        var game = table.Game;
        game.MoveToZone(Spare(game, P0), Zone.Exile);
        Cast(game, "Rhystic Lightning");
        Assert.Equal(pays ? "2 mana, 1 Spare" : "1 Spare", Lost(game, P1));
        Only(table, P1);

        table = Set(pays, P1);
        game = table.Game;
        var spell = Cast(game, "Inspiration", P1, settle: false);
        Cast(game, "Mana Leak");
        Assert.Equal(pays ? 4 : 2, Hand(game, P0) + Hand(game, P1));
        Assert.Equal(Zone.Graveyard, In(game, spell));
        Only(table, P1);
    }
}
