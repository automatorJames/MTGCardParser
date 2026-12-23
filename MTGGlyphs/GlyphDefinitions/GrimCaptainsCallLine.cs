namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grim Captain's Call, held whole with what it means.</summary>
/// <exampledoc>Grim Captain's Call</exampledoc>
[WholeLine]
public class GrimCaptainsCallLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return a pirate card from your graveyard to your hand, then do the same for vampire, dinosaur, and merfolk"];

    // A pirate, a vampire, a dinosaur and a merfolk card back from your graveyard, one of each.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], [CreatureType.Pirate], Zone: new("Graveyard", You))),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], [CreatureType.Vampire], Zone: new("Graveyard", You))),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], [CreatureType.Dinosaur], Zone: new("Graveyard", You))),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], [CreatureType.Merfolk], Zone: new("Graveyard", You))),
                new("Hand", You))));
}
