namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Seeds of Innocence, held whole with what it means.</summary>
/// <exampledoc>Seeds of Innocence</exampledoc>
[WholeLine]
public class SeedsOfInnocenceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all artifacts. they can't be regenerated. the controller of each of those artifacts gains life equal to its mana value"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact]), Binding: "#1")),
            new Ir.CantBeRegenerated(new Ir.Reference("#1", "they")),
            new Ir.ForEachOf(
                new Ir.GainLife(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "each of those artifacts")),
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "ManaValue")),
                new Ir.CountOf(new Ir.Reference("#1", "those artifacts")))));
}
