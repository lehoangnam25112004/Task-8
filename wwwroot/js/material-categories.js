(() => {
    const placeholder = document.getElementById('material-category-placeholder');
    const errorBox = document.getElementById('material-category-error');
    if (!placeholder || !errorBox) return;
    const showError = message => {
        errorBox.textContent = message;
        errorBox.className = 'alert alert-danger mt-2';
        errorBox.hidden = false;
    };
    const refresh = () => {
        const button = document.getElementById('material-groups-button');
        bootstrap.Tab.getOrCreateInstance(button).show();
        window.dispatchEvent(new Event('material-categories-changed'));
    };
    document.addEventListener('click', async event => {
        const button = event.target.closest('[data-category-url]');
        if (!button) return;
        errorBox.hidden = true;
        try {
            const response = await fetch(button.dataset.categoryUrl);
            if (!response.ok || response.redirected) throw new Error('Không thể tải biểu mẫu nhóm vật tư.');
            placeholder.innerHTML = await response.text();
            bootstrap.Modal.getOrCreateInstance(placeholder.firstElementChild).show();
        } catch (error) {
            console.error('Lỗi tải biểu mẫu nhóm vật tư:', error);
            showError(window.uiErrorMessage(error));
        }
    });
    document.addEventListener('submit', async event => {
        const form = event.target;
        if (!form.matches('[data-category-form], [data-category-toggle]')) return;
        event.preventDefault();
        errorBox.hidden = true;
        const submit = form.querySelector('button[type=submit]');
        submit.disabled = true;
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form) });
            if (response.status === 400 && form.matches('[data-category-form]')) {
                const documentCopy = new DOMParser().parseFromString(await response.text(), 'text/html');
                const body = documentCopy.querySelector('.modal-body');
                if (!body) throw new Error('Không thể hiển thị lỗi biểu mẫu.');
                form.querySelector('.modal-body').replaceWith(body);
                return;
            }
            if (!response.ok || response.redirected) {
                const message = response.status === 400 ? await response.text() : 'Không thể cập nhật nhóm vật tư.';
                throw new Error(message);
            }
            const modal = form.closest('.modal');
            if (modal) bootstrap.Modal.getInstance(modal).hide();
            refresh();
        } catch (error) {
            console.error('Lỗi cập nhật nhóm vật tư:', error);
            const message = window.uiErrorMessage(error);
            const validation = form.closest('.modal')?.querySelector('[data-valmsg-summary]');
            if (validation) {
                validation.classList.remove('validation-summary-valid');
                validation.classList.add('validation-summary-errors');
                validation.textContent = message;
            }
            else showError(message);
        } finally {
            submit.disabled = false;
        }
    });
})();
