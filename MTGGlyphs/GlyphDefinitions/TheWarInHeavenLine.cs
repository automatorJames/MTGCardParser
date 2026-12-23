namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The War in Heaven, held whole with what it means.</summary>
/// <exampledoc>The War in Heaven</exampledoc>
[WholeLine]
public class TheWarInHeavenLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — choose up to three target creature cards with total mana value 8 or less in your graveyard. return each of them to the battlefield with a necrodermis counter on it. they're artifacts in addition to their other types"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.CharacteristicBound(["ManaValue"], 8, Ir.Comparison.LessOrEqual, true)],
                        Zone: new("Graveyard", You)),
                    3,
                    true,
                    Binding: "#1"),
                new("Battlefield"),
                With: [new Ir.PutCounters(null, new("necrodermis", 1))]),
            new Ir.Animate(new Ir.Reference("#1", "they"), Types: ["Artifact"], InAddition: true)));
}
