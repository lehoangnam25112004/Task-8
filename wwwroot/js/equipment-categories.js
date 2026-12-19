(() => {
    const placeholder = document.getElementById('equipment-category-placeholder');
    const errorBox = document.getElementById('equipment-category-error');
    if (!placeholder || !errorBox) return;
    const showError = message => {
        errorBox.textContent = message;
        errorBox.className = 'alert alert-danger mt-2';
        errorBox.hidden = false;
    };
    document.addEventListener('click', async event => {
        const button = event.target.closest('[data-equipment-category-url]');
        if (!button) return;
        errorBox.hidden = true;
        try {
            const response = await fetch(button.dataset.equipmentCategoryUrl);
            if (!response.ok || response.redirected) throw new Error('Không thể tải biểu mẫu nhóm thiết bị.');
            placeholder.innerHTML = await response.text();
            bootstrap.Modal.getOrCreateInstance(placeholder.firstElementChild).show();
        } catch (error) {
            console.error('Lỗi tải biểu mẫu nhóm thiết bị:', error);
            showError(window.uiErrorMessage(error));
        }
    });
    document.addEventListener('submit', async event => {
        const form = event.target;
        if (!form.matches('[data-equipment-category-form], [data-equipment-category-toggle]')) return;
        event.preventDefault();
        errorBox.hidden = true;
        const submit = form.querySelector('button[type=submit]');
        submit.disabled = true;
        try {
            const response = await fetch(form.action, { method: 'POST', body: new FormData(form) });
            if (response.status === 400 && form.matches('[data-equipment-category-form]')) {
                const copy = new DOMParser().parseFromString(await response.text(), 'text/html');
                const body = copy.querySelector('.modal-body');
                if (!body) throw new Error('Không thể hiển thị lỗi biểu mẫu.');
                form.querySelector('.modal-body').replaceWith(body);
                return;
            }
            if (!response.ok || response.redirected)
                throw new Error(response.status === 400 ? await response.text() : 'Không thể cập nhật nhóm thiết bị.');
            const name = form.matches('[data-equipment-category-form]') ? (await response.json()).name : null;
            const target = document.getElementById('equipment-groups')
                ? new URL(location.href) : new URL(placeholder.dataset.groupsUrl, location.href);
            if (name) {
                target.searchParams.set('groupKeyword', name);
                target.searchParams.delete('groupPage');
            }
            target.hash = 'equipment-groups';
            if (!document.getElementById('equipment-groups')) {
                location.assign(target);
                return;
            }
            const refreshed = await fetch(target);
            if (!refreshed.ok || refreshed.redirected) throw new Error('Không thể tải lại danh sách nhóm thiết bị.');
            const copy = new DOMParser().parseFromString(await refreshed.text(), 'text/html');
            for (const selector of ['.table-search-bar', '#equipment-groups', '.table-pagination']) {
                const current = document.querySelector(selector);
                const replacement = copy.querySelector(selector);
                if (!current || !replacement) throw new Error('Không thể hiển thị danh sách nhóm thiết bị.');
                current.replaceWith(replacement);
            }
            const modal = form.closest('.modal');
            if (modal) bootstrap.Modal.getInstance(modal).hide();
            history.replaceState(null, '', target);
        } catch (error) {
            console.error('Lỗi cập nhật nhóm thiết bị:', error);
            const message = window.uiErrorMessage(error);
            const validation = form.closest('.modal')?.querySelector('[data-valmsg-summary]');
            if (validation) validation.textContent = message;
            else showError(message);
        } finally {
            submit.disabled = false;
        }
    });
})();
