using System.Text.Encodings.Web;
using System.Text.Json;

namespace ConstructionProjectManagement.ViewModels;

public static class MaterialAuditPresentation
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string ActorName(string? fullName, string? userName, string? email, string fallback) =>
        new[] { fullName, userName, email }.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? fallback;

    public static string EntityLabel(string value) => value switch
    {
        "Material" => "Vật tư",
        "MaterialRequest" => "Phiếu yêu cầu vật tư",
        _ => Helpers.UiDisplay.Field(value)
    };

    public static string ActionLabel(string value) => value switch
    {
        "CreateMaterial" => "Tạo vật tư",
        "UpdateMaterial" => "Cập nhật vật tư",
        "ToggleMaterialActive" => "Thay đổi trạng thái vật tư",
        "OpeningReceipt" => "Nhập tồn đầu kỳ",
        "AdjustStock" => "Nhập bổ sung / điều chỉnh tồn",
        "CreateRequest" => "Tạo phiếu",
        "UpdateRequest" => "Sửa phiếu",
        "ApproveRequest" => "Duyệt phiếu",
        "RejectRequest" => "Từ chối phiếu",
        "IssueRequest" => "Xuất vật tư",
        _ => Helpers.UiDisplay.Action(value)
    };

    public static string JoinSentences(IEnumerable<string> parts) =>
        string.Join(" ", parts.Select(part =>
        {
            var sentence = part.TrimEnd();
            return sentence.EndsWith('.') || sentence.EndsWith('!') || sentence.EndsWith('?') || sentence.EndsWith('…')
                ? sentence : sentence + ".";
        }));

    public static IReadOnlyList<int> ReferencedMaterialIds(string action, string? detail)
    {
        var linesName = action switch
        {
            "CreateRequest" or "UpdateRequest" => "Items",
            "IssueRequest" => "Lines",
            _ => null
        };
        if (linesName is null || string.IsNullOrWhiteSpace(detail)) return [];
        try
        {
            using var document = JsonDocument.Parse(detail);
            var lines = Property(Property(document.RootElement, "NewValue"), linesName);
            if (lines.ValueKind != JsonValueKind.Array) return [];
            var ids = new List<int>();
            foreach (var line in lines.EnumerateArray())
            {
                var id = Property(line, "MaterialId");
                if (id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var value) && value > 0)
                    ids.Add(value);
            }
            return ids.Distinct().ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string Summarize(string action, string detail)
    {
        try
        {
            using var document = JsonDocument.Parse(detail);
            var oldValue = Property(document.RootElement, "OldValue");
            var newValue = Property(document.RootElement, "NewValue");
            if (newValue.ValueKind != JsonValueKind.Object)
                return "Không có thông tin tóm tắt; xem nội dung gốc.";

            var parts = new List<string>();
            switch (action)
            {
                case "CreateMaterial":
                    Add(parts, "Vật tư", JoinNonEmpty(Text(newValue, "MaterialCode"), Text(newValue, "Name"), " - "));
                    Add(parts, "Tồn kho", Number(newValue, "CurrentStock"));
                    break;
                case "UpdateMaterial":
                    AddChange(parts, "Mã", Text(oldValue, "MaterialCode"), Text(newValue, "MaterialCode"));
                    AddChange(parts, "Tên", Text(oldValue, "Name"), Text(newValue, "Name"));
                    AddChange(parts, "Nhóm", Text(oldValue, "Category"), Text(newValue, "Category"));
                    AddChange(parts, "Đơn vị", Text(oldValue, "Unit"), Text(newValue, "Unit"));
                    AddChange(parts, "Trạng thái", ActiveStatus(oldValue), ActiveStatus(newValue));
                    break;
                case "ToggleMaterialActive":
                    AddChange(parts, "Trạng thái", ActiveStatus(oldValue), ActiveStatus(newValue));
                    break;
                case "OpeningReceipt":
                    var before = Number(oldValue, "Stock");
                    var after = Number(newValue, "Stock");
                    if (before is not null && after is not null)
                        parts.Add($"Tồn kho: {before} → {after}");
                    var oldStock = Property(oldValue, "Stock");
                    var newStock = Property(newValue, "Stock");
                    if (oldStock.ValueKind == JsonValueKind.Number && oldStock.TryGetDecimal(out var oldQuantity) &&
                        newStock.ValueKind == JsonValueKind.Number && newStock.TryGetDecimal(out var newQuantity) &&
                        oldQuantity >= 0 && newQuantity > oldQuantity)
                        parts.Add($"Nhập: {(newQuantity - oldQuantity).ToString(System.Globalization.CultureInfo.InvariantCulture)}");
                    break;
                case "AdjustStock":
                    AddChange(parts, "Tồn kho", Number(oldValue, "Stock"), Number(newValue, "Stock"));
                    Add(parts, "Biến động", Number(newValue, "Quantity"));
                    Add(parts, "Lý do", Text(newValue, "Reason"));
                    break;
                case "CreateRequest":
                case "UpdateRequest":
                    Add(parts, "Vật tư yêu cầu", Lines(newValue, "Items", "QuantityRequested"));
                    Add(parts, "Ghi chú", Text(newValue, "Notes"));
                    break;
                case "ApproveRequest":
                case "RejectRequest":
                case "IssueRequest":
                    var oldStatus = RequestStatus(oldValue);
                    var newStatus = RequestStatus(newValue);
                    if (oldStatus is not null && newStatus is not null)
                        parts.Add($"Trạng thái: {oldStatus} → {newStatus}");
                    if (action == "RejectRequest") Add(parts, "Lý do", Text(newValue, "RejectionReason"));
                    if (action == "IssueRequest")
                    {
                        Add(parts, "Vật tư đã xuất", Lines(newValue, "Lines", "QuantityIssued"));
                        Add(parts, "Người nhận", Text(newValue, "ReceiverName"));
                        Add(parts, "Ghi chú", Text(newValue, "HandoverNote"));
                        Add(parts, "Chứng từ", Text(newValue, "DocumentReference"));
                    }
                    break;
            }
            return parts.Count == 0 ? "Không có thông tin tóm tắt; xem nội dung gốc." : JoinSentences(parts);
        }
        catch (JsonException)
        {
            return "Nội dung cũ không phải JSON; xem nội dung gốc.";
        }
    }

    private static JsonElement Property(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property) ? property : default;

    private static string? Text(JsonElement value, string name)
    {
        var property = Property(value, name);
        return property.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.GetString())
            ? property.GetString() : null;
    }

    private static string? Number(JsonElement value, string name)
    {
        var property = Property(value, name);
        return property.ValueKind == JsonValueKind.Number && property.TryGetDecimal(out var number)
            ? number.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    private static string? RequestStatus(JsonElement value)
    {
        var status = Property(value, "Status");
        var raw = status.ValueKind == JsonValueKind.String ? status.GetString() :
            status.ValueKind == JsonValueKind.Number ? status.GetRawText() : null;
        return raw switch
        {
            "0" or "Pending" => "Chờ duyệt",
            "1" or "Approved" => "Đã duyệt",
            "2" or "Rejected" => "Bị từ chối",
            "3" or "Issued" => "Đã xuất",
            _ => null
        };
    }

    private static string? ActiveStatus(JsonElement value) => Property(value, "IsActive").ValueKind switch
    {
        JsonValueKind.True => "Đang hoạt động",
        JsonValueKind.False => "Ngừng hoạt động",
        _ => null
    };

    private static string? Lines(JsonElement value, string propertyName, string quantityName)
    {
        var lines = Property(value, propertyName);
        if (lines.ValueKind != JsonValueKind.Array) return null;
        var descriptions = new List<string>();
        foreach (var line in lines.EnumerateArray())
        {
            var id = Number(line, "MaterialId");
            var quantity = Number(line, quantityName);
            if (id is not null && quantity is not null)
                descriptions.Add($"#{id}: {quantity}");
        }
        var unknown = lines.GetArrayLength() - descriptions.Count;
        if (descriptions.Count == 0) return unknown > 0 ? "không đủ dữ liệu để tóm tắt" : null;
        var result = string.Join(", ", descriptions.Take(2));
        if (descriptions.Count > 2) result += $" và {descriptions.Count - 2} dòng khác";
        if (unknown > 0) result += $"; {unknown} dòng không đủ dữ liệu";
        return result;
    }

    private static void Add(List<string> parts, string label, string? value)
    {
        if (value is not null) parts.Add($"{label}: {value}");
    }

    private static void AddChange(List<string> parts, string label, string? before, string? after)
    {
        if (before is not null && after is not null && before != after)
            parts.Add($"{label}: {before} → {after}");
    }

    private static string? JoinNonEmpty(string? first, string? second, string separator) =>
        first is null ? second : second is null ? first : first + separator + second;

    public static string FormatDetail(string detail, out bool isJson)
    {
        try
        {
            using var document = JsonDocument.Parse(detail);
            isJson = true;
            return JsonSerializer.Serialize(document.RootElement, JsonOptions);
        }
        catch (JsonException)
        {
            isJson = false;
            return detail;
        }
    }
}
