namespace Splendor.Game.Engine;

public static class PaymentCalculator
{
    public static int[]? Calculate(CardDefinition card, IReadOnlyList<int> gems, IReadOnlyList<int> bonuses)
    {
        var payment = new int[GameCatalog.AllGemColorCount];
        for (int i = 0; i < GameCatalog.StandardColorCount; i++)
        {
            int price = Math.Max(0, card.Cost[i] - bonuses[i]);
            payment[i] = Math.Min(gems[i], price);
            payment[(int)GemColor.Gold] += price - payment[i];
        }

        return payment[(int)GemColor.Gold] <= gems[(int)GemColor.Gold] ? payment : null;
    }

    public static bool IsValid(CardDefinition card, IReadOnlyList<int> gems, IReadOnlyList<int> bonuses,
        IReadOnlyList<int> payment)
    {
        if (payment.Count != GameCatalog.AllGemColorCount)
            return false;

        int goldNeeded = 0;
        for (int i = 0; i < GameCatalog.StandardColorCount; i++)
        {
            int price = Math.Max(0, card.Cost[i] - bonuses[i]);
            if (payment[i] < 0 || payment[i] > gems[i] || payment[i] > price)
                return false;

            goldNeeded += price - payment[i];
        }

        return payment[(int)GemColor.Gold] == goldNeeded && goldNeeded <= gems[(int)GemColor.Gold];
    }
}
