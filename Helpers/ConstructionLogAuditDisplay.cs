using System.Text.Json;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.Helpers;

public static class ConstructionLogAuditDisplay
{
    public static string DescribeSnapshot(ConstructionLogHistory history)
    {
        const string unavailable = "Không có thông tin bổ sung.";
        if (string.IsNullOrWhiteSpace(history.SnapshotJson)) return unavailable;

        try
        {
            using var document = JsonDocument.Parse(history.SnapshotJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return unavailable;

            if (history.Action == "AttachmentUnlinked")
            {
                var count = 0;
                if (root.TryGetProperty("Attachments", out var attachments))
                {
                    if (attachments.ValueKind != JsonValueKind.Array ||
                        attachments.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.Object))
                        return unavailable;
                    count = attachments.GetArrayLength();
                }
                if (root.TryGetProperty("LegacyStorageName", out var legacy))
                {
                    if (legacy.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
                        return unavailable;
                    if (legacy.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(legacy.GetString()))
                        count++;
                }
                return count == 0 ? unavailable :
                    $"Tệp minh chứng: Đã gỡ liên kết {count} tệp đính kèm; tệp gốc vẫn được giữ lại.";
            }

            if (!TryReadStatus(root, "After", out var after)) return unavailable;
            return TryReadStatus(root, "Before", out var before) && before != after
                ? $"Trạng thái chuyển từ {before.DisplayName()} sang {after.DisplayName()}."
                : $"Trạng thái sau thao tác: {after.DisplayName()}.";
        }
        catch (JsonException)
        {
            return unavailable;
        }
    }

    private static bool TryReadStatus(JsonElement root, string property, out ConstructionLogStatus status)
    {
        status = default;
        if (!root.TryGetProperty(property, out var snapshot) || snapshot.ValueKind != JsonValueKind.Object ||
            !snapshot.TryGetProperty("Status", out var value)) return false;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
            status = (ConstructionLogStatus)number;
        else if (value.ValueKind != JsonValueKind.String ||
                 !Enum.TryParse(value.GetString(), true, out status))
            return false;
        return Enum.IsDefined(status);
    }
}
