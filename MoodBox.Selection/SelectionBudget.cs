namespace MoodBox.Selection;

public enum SelectionStatus { InvalidBudget, Empty, InvalidProducts, OverBudget, Valid }

public sealed record SelectionResult(SelectionStatus Status, decimal Total, decimal Remaining);

public static class SelectionBudget
{
    public static SelectionResult Evaluate(decimal budget, IReadOnlyList<int> ids,
        IReadOnlyDictionary<int, decimal> availablePrices)
    {
        if (budget <= 0 || budget > 100000)
            return new(SelectionStatus.InvalidBudget, 0, 0);
        if (ids.Count == 0)
            return new(SelectionStatus.Empty, 0, budget);
        if (ids.Count > availablePrices.Count || ids.Distinct().Count() != ids.Count ||
            ids.Any(id => !availablePrices.TryGetValue(id, out var price) || price < 0))
            return new(SelectionStatus.InvalidProducts, 0, budget);

        var total = ids.Sum(id => availablePrices[id]);
        return new(total > budget ? SelectionStatus.OverBudget : SelectionStatus.Valid, total, budget - total);
    }
}
