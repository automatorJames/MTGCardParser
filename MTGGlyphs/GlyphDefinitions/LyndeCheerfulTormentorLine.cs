namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lynde, Cheerful Tormentor, held whole with what it means.</summary>
/// <exampledoc>Lynde, Cheerful Tormentor</exampledoc>
[WholeLine]
public class LyndeCheerfulTormentorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, you may attach a curse attached to you to one of your opponents. if you do, draw two cards"];

    // The one opponent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Optional(
                new Ir.Attach(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CreatureType.Curse], With: [new Ir.Related(Ir.Relation.AttachedTo, You)])),
                    Player(Ir.PlayerKind.EachOpponent)),
                You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Draw(You, 2))));
}
