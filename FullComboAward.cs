namespace PacDancegameDemo;

internal enum FullComboTier { None, Good, Great, Perfect, Marvelous }

internal static class FullComboAward
{
    public static FullComboTier Classify(Round run, bool failed)
    {
        if (failed || !run.CompletedFullCombo) return FullComboTier.None;
        return run.Counts[(int)Judge.Good] > 0 ? FullComboTier.Good :
            run.Counts[(int)Judge.Great] > 0 ? FullComboTier.Great :
            run.Counts[(int)Judge.Perfect] > 0 ? FullComboTier.Perfect : FullComboTier.Marvelous;
    }

    public static string Label(FullComboTier tier) => tier switch
    {
        FullComboTier.Good => "GOOD FULL COMBO",
        FullComboTier.Great => "GREAT FULL COMBO",
        FullComboTier.Perfect => "PERFECT FULL COMBO",
        FullComboTier.Marvelous => "MARVELOUS FULL COMBO",
        _ => ""
    };

    public static string Callout(FullComboTier tier) => tier switch
    {
        FullComboTier.Good => "full-combo",
        FullComboTier.Great => "great-full-combo",
        FullComboTier.Perfect => "perfect-full-combo",
        FullComboTier.Marvelous => "marvelous-full-combo",
        _ => ""
    };

}
