namespace ConstructionProjectManagement.Helpers;

public static class QualityTime
{
    public static DateTime ToUtc(DateTime value) => value.Kind == DateTimeKind.Unspecified
        ? new DateTimeOffset(value, TimeSpan.FromHours(7)).UtcDateTime : value.ToUniversalTime();

    public static string Display(DateTime? value) => value.HasValue
        ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc).AddHours(7).ToString("dd/MM/yyyy HH:mm") + " (UTC+07)"
        : "-";

    public static string Input(DateTime? value) => value.HasValue
        ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc).AddHours(7).ToString("yyyy-MM-ddTHH:mm") : "";
}
