using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace ConstructionProjectManagement.Tests;

public sealed class UiDisplayTests
{
    [Theory]
    [InlineData("ProgressUpdated", "Cập nhật tiến độ")]
    [InlineData("UnexpectedAction", "Thao tác khác")]
    [InlineData("Review – Other", "Thao tác khác")]
    [InlineData("Thao tác cũ", "Thao tác cũ")]
    public void AuditActionsTranslateKeysWithoutLeakingUnknownEnglish(string raw, string expected) =>
        Assert.Equal(expected, UiDisplay.Action(raw));

    [Theory]
    [InlineData("0", "45", "Tiến độ hoàn thành: 0% → 45%")]
    [InlineData("12.5", "13,25", "Tiến độ hoàn thành: 12,5% → 13,25%")]
    public void ProgressChangesUsePercentagesWithoutTreatingCommaAsThousands(string before, string after, string expected) =>
        Assert.Equal(expected, UiDisplay.ChangeDetail("PercentComplete", before, after));

    [Fact]
    public void ChangeDetailsTranslateTypedValuesAndPreserveUserContentAndIdentifiers()
    {
        Assert.Equal("Trạng thái: Chờ xử lý → Đang thực hiện", UiDisplay.ChangeDetail("Status", "0", "InProgress"));
        Assert.Equal("Mức ưu tiên: Thấp → Cao", UiDisplay.ChangeDetail("Priority", "Low", "High"));
        Assert.Equal("Tình trạng vướng mắc: Có → Không", UiDisplay.ChangeDetail("IsBlocker", "True", "False"));
        Assert.Equal("Ngày kết thúc: Chưa ghi nhận → 18/12/2026", UiDisplay.ChangeDetail("EndDate", null, "2026-12-18T00:00:00"));
        Assert.Equal("Thông tin khác: 1 → 2", UiDisplay.ChangeDetail("UnexpectedField", "1", "2"));
        Assert.Equal("Tiêu đề: Original title → Updated title. Lý do: Original reason",
            UiDisplay.ChangeDetail("Title", "Original title", "Updated title", "Original reason"));
        Assert.Equal("user-technical-id", UiDisplay.ChangeValue("AssignedTo", "user-technical-id"));
    }

    [Theory]
    [InlineData("Cập nhật tiến độ")]
    [InlineData("Tiến độ hoàn thành")]
    [InlineData("ProgressUpdated")]
    public void AuditSearchSupportsVietnameseWhileFilterValuesAndRecordsStayRaw(string keyword)
    {
        var actor = new ApplicationUser { Id = "actor-id", FullName = "Người thực hiện" };
        var entry = new TaskAuditLog { Action = "ProgressUpdated", FieldName = "PercentComplete",
            OldValue = "0", NewValue = "45", PerformedBy = actor, PerformedById = actor.Id };
        var model = new TaskDetailsViewModel
        {
            Task = new ConstructionProjectManagement.Models.Task { Title = "Công việc thử nghiệm" },
            Audit = [entry, new TaskAuditLog { Action = "Created", PerformedBy = actor, PerformedById = actor.Id }]
        };
        var query = new QueryCollection(new Dictionary<string, StringValues>
        {
            ["auditAction"] = "ProgressUpdated", ["auditKeyword"] = keyword
        });

        Assert.True(TaskDetailsTables.TryCreate(model, query, out var result));
        Assert.Same(entry, Assert.Single(result!.Audit.Items));
        var filter = result.Audit.Pagination.Filters.Single(item => item.Name == "auditAction");
        Assert.Equal("ProgressUpdated", filter.Value);
        Assert.Equal("Cập nhật tiến độ", filter.Options.Single(item => item.Value == "ProgressUpdated").Label);
        Assert.Equal("ProgressUpdated", entry.Action);
        Assert.Equal("PercentComplete", entry.FieldName);
        Assert.Equal("45", entry.NewValue);
    }

    [Fact]
    public void ValidationLocalizesImplicitRequiredAndLengthErrorsWithoutChangingRules()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllersWithViews(options =>
            options.ModelMetadataDetailsProviders.Add(new VietnameseValidationMetadataProvider()));
        using var provider = services.BuildServiceProvider();
        var metadata = provider.GetRequiredService<IModelMetadataProvider>().GetMetadataForProperty(typeof(Input), nameof(Input.Title));
        var required = Assert.Single(metadata.ValidatorMetadata.OfType<RequiredAttribute>());
        var length = Assert.Single(metadata.ValidatorMetadata.OfType<MaxLengthAttribute>());

        Assert.Equal("Tiêu đề", metadata.DisplayName);
        Assert.Equal("Vui lòng nhập Tiêu đề.", required.FormatErrorMessage(metadata.DisplayName!));
        Assert.Contains("5", length.FormatErrorMessage(metadata.DisplayName!));
        Assert.False(required.IsValid(null));
        Assert.False(length.IsValid("123456"));
        Assert.True(length.IsValid("12345"));
        var explicitMetadata = provider.GetRequiredService<IModelMetadataProvider>().GetMetadataForProperty(typeof(Input), nameof(Input.Note));
        Assert.Equal("Thông báo riêng.", Assert.Single(explicitMetadata.ValidatorMetadata.OfType<RequiredAttribute>()).ErrorMessage);
    }

    [Fact]
    public void EnumDropdownsTranslateLabelsWithoutChangingRawValueKeys()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllersWithViews();
        using var provider = services.BuildServiceProvider();
        var metadata = provider.GetRequiredService<IModelMetadataProvider>().GetMetadataForType(typeof(ContractType));
        Assert.Equal("Thi công xây dựng", metadata.EnumGroupedDisplayNamesAndValues!.Single(item =>
            item.Value == ((int)ContractType.Construction).ToString()).Key.Name);
        Assert.Equal("Construction", ContractType.Construction.ToString());
        Assert.Equal("Nhân công", ExpenseCategory.Labor.DisplayName());
    }

    [Fact]
    public void IdentityDescriptionsTranslateRolesButPreserveIdentityErrorCodes()
    {
        var original = new IdentityErrorDescriber();
        var localized = new VietnameseIdentityErrorDescriber();
        Assert.Equal(original.UserAlreadyInRole(RoleNames.ProjectManager).Code, localized.UserAlreadyInRole(RoleNames.ProjectManager).Code);
        Assert.Contains("Quản lý dự án", localized.UserAlreadyInRole(RoleNames.ProjectManager).Description);
        Assert.Equal(original.PasswordTooShort(8).Code, localized.PasswordTooShort(8).Code);
        Assert.Contains("8 ký tự", localized.PasswordTooShort(8).Description);
        Assert.Equal("Quản trị viên, Quản lý dự án", UiDisplay.RoleList("Admin, PROJECT_MANAGER"));
    }

    [Theory]
    [InlineData("Invalid login attempt.", "Thông tin đăng nhập không hợp lệ.")]
    [InlineData("Your profile has been updated", "Đã cập nhật hồ sơ.")]
    [InlineData("Error:Incorrect password.", "Lỗi: Mật khẩu không đúng.")]
    public void FrameworkIdentityMessagesHaveVietnameseDisplay(string raw, string expected) =>
        Assert.Equal(expected, IdentityUiDisplay.Message(raw, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance));

    [Fact]
    public void UnknownIdentityMessagesStayFailureShapedAndVietnameseMessagesArePreserved()
    {
        var logger = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        Assert.StartsWith("Không thể", IdentityUiDisplay.Message("Unknown framework message.", logger));
        Assert.Equal("Mật khẩu không khớp.", IdentityUiDisplay.Message("Mật khẩu không khớp.", logger));
    }

    [Fact]
    public void FrameworkIdentityMetadataTranslatesExplicitLabelsAndMessagesWithoutChangingRules()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllersWithViews(options =>
            options.ModelMetadataDetailsProviders.Add(new VietnameseValidationMetadataProvider()));
        using var provider = services.BuildServiceProvider();
        var metadataProvider = provider.GetRequiredService<IModelMetadataProvider>();
        var password = metadataProvider.GetMetadataForProperty(
            typeof(Microsoft.AspNetCore.Identity.UI.V5.Pages.Account.Internal.RegisterModel.InputModel), "Password");
        var length = Assert.Single(password.ValidatorMetadata.OfType<StringLengthAttribute>());
        Assert.Equal("Mật khẩu", password.DisplayName);
        Assert.Equal(6, length.MinimumLength);
        Assert.Equal(100, length.MaximumLength);
        Assert.DoesNotContain("The ", length.FormatErrorMessage(password.DisplayName!));
        var confirmation = metadataProvider.GetMetadataForProperty(
            typeof(Microsoft.AspNetCore.Identity.UI.V5.Pages.Account.Internal.RegisterModel.InputModel), "ConfirmPassword");
        Assert.Equal("Mật khẩu và mật khẩu xác nhận không khớp.",
            Assert.Single(confirmation.ValidatorMetadata.OfType<CompareAttribute>()).ErrorMessage);
    }

    private sealed class Input
    {
        [MaxLength(5)]
        public string Title { get; set; } = "";
        [Required(ErrorMessage = "Thông báo riêng.")]
        public string? Note { get; set; }
    }
}
