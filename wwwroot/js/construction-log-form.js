(() => {
    const form = document.querySelector('form[data-construction-log-form]');
    if (!form) return;
    const project = form.querySelector('#ProjectId');
    const refreshProjectOptions = () => {
        const projectId = project ? project.value : form.dataset.projectId;
        form.querySelectorAll('[data-project-filter]').forEach(select => {
            for (const option of select.options) {
                if (!option.value || !option.dataset.project) continue;
                const unavailable = option.dataset.project !== projectId;
                option.hidden = unavailable;
                option.disabled = unavailable;
            }
            for (const option of Array.from(select.selectedOptions)) {
                if (option.disabled) option.selected = false;
            }
        });
    };
    form.querySelectorAll('[data-repeater]').forEach(repeater => {
        const rows = repeater.querySelector('[data-rows]');
        const template = repeater.querySelector('template[data-row-template]');
        const reindex = () => {
            rows.querySelectorAll('[data-row]').forEach((row, index) => {
                row.querySelectorAll('[name]').forEach(input => {
                    input.name = input.name.replace(/\[\d+\]/, `[${index}]`);
                });
            });
        };
        repeater.querySelector('[data-add-row]').addEventListener('click', () => {
            const index = rows.querySelectorAll('[data-row]').length;
            const html = template.innerHTML.replace(/__index__/g, String(index));
            rows.insertAdjacentHTML('beforeend', html);
            refreshProjectOptions();
        });
        repeater.addEventListener('click', event => {
            const remove = event.target.closest('[data-remove-row]');
            if (!remove) return;
            const row = remove.closest('[data-row]');
            if (rows.querySelectorAll('[data-row]').length > 1)
                row.remove();
            else
                row.outerHTML = template.innerHTML.replace(/__index__/g, '0');
            reindex();
            refreshProjectOptions();
        });
    });
    const fileInput = form.querySelector('[data-evidence-files]');
    const fileStatus = form.querySelector('[data-evidence-status]');
    const filePicker = form.querySelector('[data-evidence-picker]');
    const updateFileStatus = () => {
        if (!fileStatus) return;
        fileStatus.textContent = fileInput.files.length === 0 ? 'Chưa chọn tệp'
            : fileInput.files.length === 1 ? fileInput.files[0].name : `Đã chọn ${fileInput.files.length} tệp`;
    };
    if (filePicker) filePicker.addEventListener('click', () => fileInput.click());
    form.addEventListener('change', event => {
        if (event.target.matches('[data-project-filter]') && event.target.hasAttribute('data-equipment-assignment')) {
            const selected = event.target.selectedOptions[0];
            const id = event.target.closest('[data-row]').querySelector('[data-equipment-id]');
            id.value = selected && selected.dataset.equipment ? selected.dataset.equipment : '0';
        }
        if (event.target.matches('[data-material]')) {
            const row = event.target.closest('[data-row]');
            const option = event.target.selectedOptions[0];
            if (option && option.value) {
                row.querySelector('[name$=".MaterialNameSnapshot"]').value = option.textContent.trim();
                row.querySelector('[name$=".Unit"]').value = option.dataset.unit || '';
            }
        }
        if (event.target.matches('[data-evidence-files]')) {
            const container = form.querySelector('[data-evidence-captions]');
            container.replaceChildren();
            Array.from(event.target.files).forEach((file, index) => {
                const row = document.createElement('div');
                row.className = 'd-flex gap-2 align-items-end';
                const label = document.createElement('label');
                label.className = 'form-label small flex-grow-1';
                label.textContent = `Mô tả: ${file.name}`;
                const input = document.createElement('input');
                input.name = `EvidenceCaptions[${index}]`;
                input.maxLength = 300;
                input.className = 'form-control';
                label.append(input);
                const remove = document.createElement('button');
                remove.type = 'button';
                remove.className = 'btn btn-sm btn-danger text-white text-nowrap w-auto';
                remove.textContent = 'Xóa';
                remove.addEventListener('click', () => {
                    const position = Array.from(container.children).indexOf(row);
                    const files = new DataTransfer();
                    Array.from(event.target.files).forEach((item, i) => {
                        if (i !== position) files.items.add(item);
                    });
                    event.target.files = files.files;
                    row.remove();
                    Array.from(container.children).forEach((item, i) => {
                        item.querySelector('input').name = `EvidenceCaptions[${i}]`;
                    });
                    updateFileStatus();
                });
                row.append(label, remove);
                container.append(row);
            });
            updateFileStatus();
        }
    });
    const lateReason = form.querySelector('[data-late-reason]');
    const logDate = form.querySelector('#LogDate');
    const updateLateReasonVisibility = () => {
        if (!lateReason || !logDate || !logDate.value) return;
        const threshold = Date.parse(`${logDate.value}T00:00:00+07:00`) + 48 * 60 * 60 * 1000 - 1;
        lateReason.hidden = Date.now() <= threshold && !lateReason.querySelector('input').value;
    };
    if (logDate) logDate.addEventListener('change', updateLateReasonVisibility);
    updateLateReasonVisibility();
    if (project) project.addEventListener('change', refreshProjectOptions);
    refreshProjectOptions();

    const tabs = form.querySelector('[data-construction-log-tabs]');
    if (!tabs) return;
    const buttons = Array.from(tabs.querySelectorAll('[data-bs-target]'));
    const showFragment = () => {
        const button = buttons.find(item => item.dataset.bsTarget === window.location.hash);
        if (button) bootstrap.Tab.getOrCreateInstance(button).show();
    };
    buttons.forEach(button => button.addEventListener('show.bs.tab', () => {
        window.history.replaceState(null, '', window.location.pathname + window.location.search + button.dataset.bsTarget);
    }));
    window.addEventListener('hashchange', showFragment);
    const revealField = field => {
        const pane = field.closest('.tab-pane');
        const button = buttons.find(item => item.dataset.bsTarget === `#${pane?.id}`);
        const focus = () => (field === fileInput && filePicker ? filePicker : field).focus();
        if (button && !pane.classList.contains('active')) {
            button.addEventListener('shown.bs.tab', focus, { once: true });
            bootstrap.Tab.getOrCreateInstance(button).show();
        } else {
            focus();
        }
    };
    const summary = form.querySelector('[data-valmsg-summary]');
    const showValidationMessage = message => {
        const item = document.createElement('li');
        item.textContent = message;
        summary.querySelector('ul').replaceChildren(item);
        summary.classList.remove('d-none', 'validation-summary-valid');
        summary.classList.add('validation-summary-errors');
    };
    let nativeInvalidHandled = false;
    form.addEventListener('invalid', event => {
        event.preventDefault();
        if (nativeInvalidHandled) return;
        nativeInvalidHandled = true;
        queueMicrotask(() => { nativeInvalidHandled = false; });
        event.target.classList.add('input-validation-error');
        showValidationMessage('Vui lòng kiểm tra trường được đánh dấu trước khi lưu.');
        revealField(event.target);
    }, true);
    if (window.jQuery?.validator?.unobtrusive) {
        const target = window.jQuery(form);
        window.jQuery.validator.unobtrusive.parse(form);
        const validator = target.data('validator');
        // Validate inactive panes, but not technical hidden fields or disabled controls.
        validator.settings.ignore = 'input[type=hidden], :disabled';
        target.on('invalid-form.construction-log', (_, current) => {
            if (current.errorList.length === 0) return;
            summary.classList.remove('d-none');
            revealField(current.errorList[0].element);
        });
    } else {
        console.error('Không thể tải thư viện kiểm tra dữ liệu nhật ký thi công.');
        showValidationMessage('Không thể tải kiểm tra dữ liệu. Máy chủ sẽ kiểm tra khi lưu.');
    }
    const errorFields = JSON.parse(form.dataset.errorFields);
    const invalidField = Array.from(form.querySelectorAll('input:not([type=hidden]), select, textarea'))
        .find(field => !field.disabled && (errorFields.includes(field.name) || field.classList.contains('input-validation-error')));
    if (invalidField) {
        if (document.readyState === 'complete') revealField(invalidField);
        else window.addEventListener('load', () => revealField(invalidField), { once: true });
    } else {
        showFragment();
    }
})();
