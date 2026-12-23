namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Magnigoth Treefolk, held whole with what it means.</summary>
/// <exampledoc>Magnigoth Treefolk</exampledoc>
[WholeLine]
public class MagnigothTreefolkLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["domain — for each basic land type among lands you control, this creature has landwalk of that type. (it can't be blocked as long as defending player controls a land of that type"];

    // Domain: a landwalk for each basic land type among lands you control, one static for each type.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.LabeledAbility(
                "Domain",
                new Ir.StaticAbility(
                    new Ir.Pump(ThisCard, Keywords: [new("Plainswalk")]),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Plains]))))),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("Islandwalk")]),
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Island])))),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("Swampwalk")]),
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Swamp])))),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("Mountainwalk")]),
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Mountain])))),
            new Ir.StaticAbility(
                new Ir.Pump(ThisCard, Keywords: [new("Forestwalk")]),
                new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Forest]))))]);
}
