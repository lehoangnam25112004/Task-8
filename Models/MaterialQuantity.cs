namespace ConstructionProjectManagement.Models;

public static class MaterialQuantity
{
    public const decimal Maximum = 999999999999999.999m;

    public static bool IsValid(decimal quantity, bool zeroAllowed) =>
        quantity >= (zeroAllowed ? 0 : 0.001m) && quantity <= Maximum &&
        decimal.Round(quantity, 3) == quantity;
}
