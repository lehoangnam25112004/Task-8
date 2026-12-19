using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace ConstructionProjectManagement.Helpers;

public sealed class VietnameseValidationMetadataProvider : IValidationMetadataProvider, IDisplayMetadataProvider
{
    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if ((!context.Attributes.OfType<DisplayAttribute>().Any() ||
            context.Key.ContainerType?.Namespace?.StartsWith("Microsoft.AspNetCore.Identity.UI.", StringComparison.Ordinal) == true) &&
            context.Key.Name is { } name)
            context.DisplayMetadata.DisplayName = () => UiDisplay.Field(name);
    }

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        foreach (var attribute in context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
        {
            if (context.Key.ContainerType?.Namespace?.StartsWith("Microsoft.AspNetCore.Identity.UI.", StringComparison.Ordinal) == true &&
                IdentityUiDisplay.ValidationTemplate(attribute.ErrorMessage) is { } translated)
                attribute.ErrorMessage = translated;
            if (attribute.ErrorMessage is not null || attribute.ErrorMessageResourceType is not null)
                continue;
            attribute.ErrorMessage = attribute switch
            {
                RequiredAttribute => "Vui lòng nhập {0}.",
                StringLengthAttribute => "{0} phải có từ {2} đến {1} ký tự.",
                MaxLengthAttribute => "{0} không được vượt quá {1} ký tự hoặc phần tử.",
                MinLengthAttribute => "{0} phải có ít nhất {1} ký tự hoặc phần tử.",
                RangeAttribute => "{0} phải nằm trong khoảng {1} đến {2}.",
                EmailAddressAttribute => "{0} không phải địa chỉ thư điện tử hợp lệ.",
                PhoneAttribute => "{0} không phải số điện thoại hợp lệ.",
                UrlAttribute => "{0} không phải địa chỉ liên kết hợp lệ.",
                CompareAttribute => "{0} và {1} phải giống nhau.",
                RegularExpressionAttribute => "{0} không đúng định dạng yêu cầu.",
                CreditCardAttribute => "{0} không phải số thẻ hợp lệ.",
                FileExtensionsAttribute => "{0} phải có phần mở rộng thuộc danh sách: {1}.",
                _ => attribute.ErrorMessage
            };
        }
    }
}
