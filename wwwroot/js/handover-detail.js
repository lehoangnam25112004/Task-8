(() => {
    const edit = document.querySelector('[data-handover-edit]');
    const editModal = document.getElementById('handover-edit-modal');
    if (edit && editModal) {
        const content = editModal.querySelector('[data-handover-edit-content]');
        const error = document.getElementById('handover-edit-error');
        edit.addEventListener('click', async event => {
            if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            if (edit.dataset.loading) return;
            edit.dataset.loading = 'true';
            error.hidden = true;
            error.className = '';
            try {
                const response = await fetch(edit.href);
                if (response.redirected) throw new Error('Phiên đăng nhập hoặc quyền truy cập đã thay đổi');
                if (!response.ok) throw new Error(`HTTP ${response.status}`);
                const documentResult = new DOMParser().parseFromString(await response.text(), 'text/html');
                const form = documentResult.querySelector('form[data-handover-editor]');
                if (!form) throw new Error('Không tìm thấy biểu mẫu chỉnh sửa');
                const cancel = form.querySelector('[data-handover-edit-cancel]');
                if (!cancel) throw new Error('Không tìm thấy nút hủy');
                const button = document.createElement('button');
                button.type = 'button';
                button.className = cancel.className;
                button.textContent = cancel.textContent;
                button.dataset.bsDismiss = 'modal';
                cancel.replaceWith(button);
                content.replaceChildren(form);
                form.dispatchEvent(new Event('handover:editor-ready', { bubbles: true }));
                bootstrap.Modal.getOrCreateInstance(editModal).show(edit);
            } catch (reason) {
                console.error('Lỗi mở biểu mẫu chỉnh sửa bàn giao:', reason);
                error.className = 'alert alert-danger';
                error.textContent = `Không thể mở biểu mẫu chỉnh sửa (${window.uiErrorMessage(reason)}). Vui lòng thử lại.`;
                error.hidden = false;
            } finally {
                delete edit.dataset.loading;
            }
        });
        editModal.addEventListener('hidden.bs.modal', () => {
            content.replaceChildren();
            edit.focus({ preventScroll: true });
        });
    }
    const back = document.querySelector('.handover-detail-back a');
    const key = `handover-return:${location.pathname}`;
    const saved = sessionStorage.getItem(key);
    if (saved && URL.canParse(saved, location.origin) &&
        new URL(saved, location.origin).origin === location.origin &&
        !new URLSearchParams(location.search).has('returnUrl')) {
        const url = new URL(location.href);
        url.searchParams.set('returnUrl', saved);
        history.replaceState(history.state, '', url);
        back.href = saved;
    }
    sessionStorage.removeItem(key);

    document.querySelectorAll('[data-handover-form]').forEach(form => {
        form.addEventListener('submit', () => {
            const target = new URL(back.href);
            if (target.origin === location.origin)
                sessionStorage.setItem(key, target.pathname + target.search + target.hash);
        });
    });

    const normalize = value => value.normalize('NFC').toLocaleLowerCase('vi').trim();
    document.querySelectorAll('[data-table-filter]').forEach(form => {
        const panel = form.closest('[data-detail-panel]');
        const entries = [...panel.querySelectorAll('[data-filter-entry]')];
        const selects = [...form.querySelectorAll('[data-filter-key]')];
        const query = form.querySelector('[data-filter-query]');
        const reset = form.querySelector('[data-filter-reset]');
        const empty = panel.querySelector('[data-filter-empty]');
        const noData = panel.querySelector('[data-filter-no-data]');
        let applied = false;
        const hasInput = () => Boolean(query.value.trim()) || selects.some(select => select.value);
        const updateReset = () => { reset.hidden = !applied && !hasInput(); };
        const apply = () => {
            const term = normalize(query.value);
            let visible = 0;
            entries.forEach(entry => {
                const text = entry.querySelector('[data-filter-text]') || entry;
                const match = selects.every(select => !select.value ||
                    entry.getAttribute(`data-filter-${select.dataset.filterKey}`) === select.value) &&
                    normalize(text.textContent + ' ' + (entry.dataset.filterAction || '')).includes(term);
                entry.hidden = !match;
                if (match) visible++;
            });
            applied = hasInput();
            noData.hidden = entries.length !== 0 || applied;
            empty.hidden = visible !== 0 || !applied;
            updateReset();
        };
        form.addEventListener('submit', event => { event.preventDefault(); apply(); });
        form.addEventListener('input', updateReset);
        form.addEventListener('change', updateReset);
        reset.addEventListener('click', () => {
            form.reset();
            apply();
            query.focus();
        });
    });
})();
