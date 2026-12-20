using NUnit.Framework;
using MoodBox.Selection;

namespace MoodBox.Selection.Tests;

public class SelectionBudgetTests
{
    private static Dictionary<int, decimal> Prices() => new() { [1] = 9m, [2] = 10m, [3] = 6m };

    [Test] public void EmptySelectionHasNoMerchandise() =>
        Assert.That(SelectionBudget.Evaluate(25, [], Prices()), Is.EqualTo(new SelectionResult(SelectionStatus.Empty, 0, 25)));
    [Test] public void SingleProductCostsNine() =>
        Assert.That(SelectionBudget.Evaluate(15, [1], Prices()), Is.EqualTo(new SelectionResult(SelectionStatus.Valid, 9, 6)));
    [Test] public void TwoProductsCostNineteen() =>
        Assert.That(SelectionBudget.Evaluate(25, [1, 2], Prices()), Is.EqualTo(new SelectionResult(SelectionStatus.Valid, 19, 6)));
    [Test] public void RemovingItemRecalculates() =>
        Assert.That(SelectionBudget.Evaluate(25, [2], Prices()), Is.EqualTo(new SelectionResult(SelectionStatus.Valid, 10, 15)));
    [Test] public void ChangingBudgetRecalculates() =>
        Assert.That(SelectionBudget.Evaluate(20, [1, 2], Prices()), Is.EqualTo(new SelectionResult(SelectionStatus.Valid, 19, 1)));
    [Test] public void ExactBudgetIsAllowed() =>
        Assert.That(SelectionBudget.Evaluate(19, [1, 2], Prices()), Is.EqualTo(new SelectionResult(SelectionStatus.Valid, 19, 0)));
    [Test] public void OverBudgetReportsExactDifference() =>
        Assert.That(SelectionBudget.Evaluate(18, [1, 2], Prices()), Is.EqualTo(new SelectionResult(SelectionStatus.OverBudget, 19, -1)));
    [Test] public void ClearingSuggestionsRemovesTheirCost()
    {
        var selected = new List<int> { 3 };
        selected.Clear();
        selected.AddRange([1, 2]);
        Assert.That(SelectionBudget.Evaluate(25, selected, Prices()).Total, Is.EqualTo(19));
    }
    [TestCase(1, 1)] [TestCase(1, 999)] [TestCase(-1, 2)]
    public void DuplicateAndInvalidIdsAreRejected(int a, int b) =>
        Assert.That(SelectionBudget.Evaluate(50, [a, b], Prices()).Status, Is.EqualTo(SelectionStatus.InvalidProducts));
    [Test] public void UnavailableProductsAreRejected()
    {
        var available = Prices();
        available.Remove(3);
        Assert.That(SelectionBudget.Evaluate(50, [3], available).Status, Is.EqualTo(SelectionStatus.InvalidProducts));
    }
    [Test] public void CurrentPriceIsUsed()
    {
        var available = Prices();
        available[1] = 11;
        Assert.That(SelectionBudget.Evaluate(20, [1], available).Total, Is.EqualTo(11));
    }
    [TestCase(0)] [TestCase(-1)] [TestCase(100001)]
    public void InvalidBudgetIsRejected(int budget) =>
        Assert.That(SelectionBudget.Evaluate(budget, [1], Prices()).Status, Is.EqualTo(SelectionStatus.InvalidBudget));
}
