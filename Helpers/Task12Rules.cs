using System.Globalization;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.Helpers;

public static class Task12Rules
{
    public const decimal MaximumAmount = 9999999999999999.99m;
    public const string Conflict = "Dữ liệu vừa được cập nhật ở phiên khác. Vui lòng tải lại trước khi lưu.";
    public static readonly string[] DocumentRoles =
        ["TransferMinute", "AsBuiltDrawing", "OperationManual", "MaintenanceManual", "AcceptanceMinute", "ScopeCancellationMinute", "MaterialHandover", "Other"];

    public static bool ValidAmount(decimal value, bool allowZero = false) =>
        value >= (allowZero ? 0 : 0.01m) && value <= MaximumAmount && decimal.Round(value, 2) == value;

    public static bool ValidAmountText(string value, bool allowZero = false) =>
        decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var amount) && ValidAmount(amount, allowZero);

    public static DateTime LocalDate(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).AddHours(7).Date;

    public static DateTime DateToUtc(DateTime date) =>
        new DateTimeOffset(DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified), TimeSpan.FromHours(7)).UtcDateTime;

    public static DateTime ExpenseLocalDate(ProjectExpense expense) =>
        expense.Status is null ? expense.ExpenseDate.Date : LocalDate(expense.ExpenseDate);

    public static decimal SignedAmount(ProjectExpense expense) =>
        expense.CorrectionDirection == Models.CorrectionDirection.Decrease ? -expense.Amount : expense.Amount;

    public static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
