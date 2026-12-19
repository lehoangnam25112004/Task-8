(function ($) {
    "use strict";
    $.extend($.validator.messages, {
        required: "Vui lòng nhập thông tin này.",
        remote: "Vui lòng kiểm tra lại thông tin này.",
        email: "Vui lòng nhập địa chỉ thư điện tử hợp lệ.",
        url: "Vui lòng nhập địa chỉ liên kết hợp lệ.",
        date: "Vui lòng nhập ngày hợp lệ.",
        dateISO: "Vui lòng nhập ngày theo định dạng năm-tháng-ngày.",
        number: "Vui lòng nhập số hợp lệ.",
        digits: "Vui lòng chỉ nhập chữ số.",
        creditcard: "Vui lòng nhập số thẻ hợp lệ.",
        equalTo: "Vui lòng nhập lại cùng một giá trị.",
        maxlength: $.validator.format("Không được nhập quá {0} ký tự."),
        minlength: $.validator.format("Vui lòng nhập ít nhất {0} ký tự."),
        rangelength: $.validator.format("Vui lòng nhập từ {0} đến {1} ký tự."),
        range: $.validator.format("Vui lòng nhập giá trị từ {0} đến {1}."),
        max: $.validator.format("Vui lòng nhập giá trị không lớn hơn {0}."),
        min: $.validator.format("Vui lòng nhập giá trị không nhỏ hơn {0}."),
        step: $.validator.format("Vui lòng nhập giá trị là bội số của {0}.")
    });
})(jQuery);
