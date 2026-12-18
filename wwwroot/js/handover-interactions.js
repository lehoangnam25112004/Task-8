(() => {
    const clearValidation = form => {
        if (window.jQuery?.fn.validate && window.jQuery(form).data('validator'))
            window.jQuery(form).validate().resetForm();
        form.querySelectorAll('.is-invalid, .is-valid, .input-validation-error').forEach(element =>
            element.classList.remove('is-invalid', 'is-valid', 'input-validation-error'));
        form.querySelectorAll('[aria-invalid]').forEach(element => element.removeAttribute('aria-invalid'));
        form.querySelectorAll('.field-validation-error').forEach(element => {
            element.textContent = '';
            element.classList.replace('field-validation-error', 'field-validation-valid');
        });
    };

    document.querySelectorAll('form[data-handover-form]').forEach(form => {
        form.addEventListener('reset', () => clearValidation(form));
    });
    document.querySelectorAll('[data-handover-modal]').forEach(modal => {
        modal.addEventListener('hidden.bs.modal', () => {
            const form = modal.querySelector('form');
            form.reset();
            clearValidation(form);
        });
    });
})();
