using System.Globalization;

namespace ConstructionProjectManagement.Services;

internal static class Task12ExcelPrecision
{
    public const string Error = "Không thể xuất XLSX: có giá trị số vượt 15 chữ số có nghĩa mà Excel lưu chính xác.";

    public static bool CanRepresent(decimal value)
    {
        var text = decimal.Abs(value).ToString("0.############################", CultureInfo.InvariantCulture);
        var digits = text.Replace(".", "").TrimStart('0').TrimEnd('0');
        return digits.Length <= 15;
    }
}
