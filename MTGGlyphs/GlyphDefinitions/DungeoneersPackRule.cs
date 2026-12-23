namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dungeoneer's Pack, held whole with what it means.</summary>
/// <exampledoc>Dungeoneer's Pack</exampledoc>
[Fallback]
public class DungeoneersPackRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, sacrifice this artifact: you take the initiative, gain 3 life, draw a card, and create a treasure token"];

    // Take the initiative, gain 3 life, draw a card, create a treasure.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.KeywordAction([new("TakeTheInitiative")]),
            new Ir.GainLife(You, 3),
            new Ir.Draw(You, 1),
            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), 1)));
}
