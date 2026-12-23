namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aetherflux Conduit, held whole with what it means.</summary>
/// <exampledoc>Aetherflux Conduit</exampledoc>
[WholeLine]
public class AetherfluxConduitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, pay fifty {e}: draw seven cards. you may cast any number of spells from your hand without paying their mana costs"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.TapSelf(),
            new Ir.ActionCost(
                new Ir.PayCost(
                    new Ir.PayMana(
                        [
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}",
                            "{e}"])))],
        Steps(
            new Ir.Draw(You, 7),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Spell], [CastFrom.Hand]),
                        new Ir.Special("AnyNumber")),
                    Free: true),
                You)));
}
