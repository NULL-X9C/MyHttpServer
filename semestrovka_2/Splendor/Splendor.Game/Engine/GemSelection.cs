namespace Splendor.Game.Engine;

/// <summary>Общие условия выбора жетонов для подсказок клиента и проверки хода сервером</summary>
public static class GemSelection
{
    public static int DistinctRequired(IReadOnlyList<int> bank) =>
        Math.Min(3, bank.Take(GameCatalog.StandardColorCount).Count(count => count > 0));

    public static bool CanTake(IReadOnlyList<int> bank, IReadOnlyList<GemColor> gems)
    {
        if (gems.Count is < 1 or > 3 || gems.Any(g => g >= GemColor.Gold || bank[(int)g] == 0))
            return false;

        if (gems.Count == 2 && gems[0] == gems[1])
            return bank[(int)gems[0]] >= 4;

        return gems.Count == DistinctRequired(bank) && gems.Distinct().Count() == gems.Count;
    }
}
