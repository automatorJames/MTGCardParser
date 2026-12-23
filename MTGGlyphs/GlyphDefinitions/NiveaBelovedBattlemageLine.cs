namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nivea, Beloved Battlemage, held whole with what it means.</summary>
/// <exampledoc>Nivea, Beloved Battlemage</exampledoc>
[WholeLine]
public class NiveaBelovedBattlemageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{5}{w}{w}{w}, sacrifice nivea: create an akroma, angel of wrath token. (she's a {5}{w}{w}{w} legendary 6/6 angel creature with flying, first strike, vigilance, trample, haste, and protection from black and from red"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{5}", "{w}", "{w}", "{w}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Angel"],
                ["White"],
                6,
                6,
                "Akroma, Angel of Wrath",
                [
                    new("Flying"),
                    new("FirstStrike"),
                    new("Vigilance"),
                    new("Trample"),
                    new("Haste"),
                    new("Protection", Parameter: "black"),
                    new("Protection", Parameter: "red")],
                Legendary: true,
                ManaCost: "{5}{W}{W}{W}"),
            1));
}
