(() => {
    const main = document.querySelector('main[data-report-ui="true"]');
    if (!main) return;

    let timer;
    let request;
    let revision = 0;
    let appliedSearch = location.search;
    const scrollKey = 'project-report-list-scroll';

    try {
        const saved = sessionStorage.getItem(scrollKey);
        if (saved) {
            const position = JSON.parse(saved);
            if (position.url === location.pathname + location.search && Number.isFinite(position.y)) {
                sessionStorage.removeItem(scrollKey);
                requestAnimationFrame(() => window.scrollTo(0, position.y));
            }
        }
    } catch (error) {
        console.warn('Không thể khôi phục vị trí danh sách báo cáo.', error);
    }

    const showPanel = hash => {
        const panels = [...main.querySelectorAll('[data-report-panel]')];
        if (!panels.length) return;
        const target = document.getElementById(hash.slice(1));
        const selected = target?.closest('[data-report-panel]') ||
            (/^#inspection-\d+$/.test(hash) && main.querySelector('#report-inspections')) || panels[0];
        panels.forEach(panel => { panel.hidden = panel !== selected; });
        main.querySelectorAll('[data-report-filter-for]').forEach(filter => {
            filter.hidden = filter.dataset.reportFilterFor !== selected.id;
        });
        main.querySelectorAll('[data-report-tab]').forEach(tab => {
            const active = tab.dataset.reportTab === selected.id;
            if (tab.classList.contains('btn')) {
                tab.classList.toggle('btn-primary', active);
                tab.classList.toggle('btn-secondary', !active);
            } else tab.classList.toggle('active', active);
            tab.setAttribute('aria-selected', String(active));
            tab.tabIndex = active ? 0 : -1;
            if (active) tab.setAttribute('aria-current', 'page');
            else tab.removeAttribute('aria-current');
        });
    };

    const setState = (busy, stale) => {
        main.querySelectorAll('.table-responsive, .table-pagination').forEach(element => {
            element.inert = stale;
            element.classList.toggle('report-stale', stale);
            element.setAttribute('aria-busy', String(busy));
        });
        main.querySelector('#report-refresh-status').textContent = busy ? 'Đang cập nhật báo cáo…' : '';
    };

    const preservePostFields = () => [...main.querySelectorAll('form[method="post"] input[id]:not([type="hidden"]), form[method="post"] select[id], form[method="post"] textarea[id]')]
        .map(field => ({
            id: field.id,
            value: field instanceof HTMLSelectElement && field.multiple
                ? [...field.selectedOptions].map(option => option.value) : field.value,
            checked: field.checked
        }));

    const refresh = async (url, requestRevision, originalHash, updateHistory, drafts) => {
        const controller = new AbortController();
        request = controller;
        try {
            const response = await fetch(url, { signal: controller.signal });
            if (response.redirected) throw new Error('Phiên đăng nhập đã hết hoặc trang đã chuyển hướng');
            if (!response.ok) throw new Error(`HTTP ${response.status}`);
            const result = new DOMParser().parseFromString(await response.text(), 'text/html');
            const replacement = result.querySelector('main[data-report-ui="true"]');
            if (!replacement) throw new Error('Nội dung báo cáo không hợp lệ hoặc phiên đăng nhập đã hết');
            if (requestRevision !== revision) return;
            const focused = document.activeElement;
            const focusId = focused instanceof HTMLElement && main.contains(focused) ? focused.id : null;
            const textField = focused instanceof HTMLTextAreaElement ||
                focused instanceof HTMLInputElement && ['text', 'search', 'url', 'tel', 'password'].includes(focused.type);
            const start = textField ? focused.selectionStart : null;
            const end = textField ? focused.selectionEnd : null;
            const postFields = preservePostFields();
            const x = window.scrollX;
            const y = window.scrollY;
            if (location.hash !== originalHash) url.hash = location.hash;
            // DOMParser parses noscript contents as active markup; do not activate fallback styles on refresh.
            replacement.querySelectorAll('noscript').forEach(element => element.remove());
            main.replaceChildren(...replacement.childNodes);
            postFields.forEach(saved => {
                const field = document.getElementById(saved.id);
                if (!field) return;
                if (field instanceof HTMLSelectElement && field.multiple && Array.isArray(saved.value))
                    [...field.options].forEach(option => { option.selected = saved.value.includes(option.value); });
                else {
                    field.value = saved.value;
                    if (field instanceof HTMLInputElement) field.checked = saved.checked;
                }
            });
            drafts.forEach(saved => {
                const field = document.getElementById(saved.id);
                if (field && field.form?.id === saved.formId) field.value = saved.value;
            });
            const projectSelection = main.querySelector('[data-report-project-selection]');
            if (projectSelection) {
                const count = main.querySelectorAll('#report-snapshot-create input[name="ProjectIds"]:checked').length;
                projectSelection.textContent = count ? `${count} dự án được chọn` : 'Chọn dự án';
            }
            if (updateHistory) history.replaceState(history.state, '', url.pathname + url.search + url.hash);
            appliedSearch = location.search;
            showPanel(location.hash);
            const replacementFocus = focusId && document.getElementById(focusId);
            if (replacementFocus instanceof HTMLElement) {
                replacementFocus.focus({ preventScroll: true });
                if ((replacementFocus instanceof HTMLInputElement || replacementFocus instanceof HTMLTextAreaElement) &&
                    start !== null && end !== null) replacementFocus.setSelectionRange(start, end);
            }
            window.scrollTo(x, y);
            setState(false, false);
        } catch (error) {
            if (error.name === 'AbortError' || requestRevision !== revision) return;
            console.error('Lỗi cập nhật báo cáo:', error);
            const alert = main.querySelector('#report-refresh-error');
            alert.textContent = `Không thể cập nhật báo cáo (${window.uiErrorMessage(error)}). Dữ liệu đang hiển thị chưa được cập nhật; vui lòng thử lại.`;
            alert.hidden = false;
            setState(false, true);
        } finally {
            if (request === controller) request = null;
        }
    };

    const schedule = (url, delay, updateHistory = true, excludedForm = null) => {
        const current = ++revision;
        clearTimeout(timer);
        if (request) request.abort();
        main.querySelector('#report-refresh-error').hidden = true;
        setState(true, true);
        const originalHash = location.hash;
        const applied = new URLSearchParams(appliedSearch);
        const drafts = [...main.querySelectorAll('[data-report-panel] input[type="search"], [data-report-panel] select.table-search-filter')]
            .filter(field => field.id && field.form && field.form !== excludedForm &&
                field.value !== (applied.get(field.name) || ''))
            .map(field => ({ id: field.id, formId: field.form.id, value: field.value }));
        timer = setTimeout(() => refresh(url, current, originalHash, updateHistory, drafts), delay);
    };

    const searchForm = form => form instanceof HTMLFormElement && form.method.toLowerCase() === 'get' &&
        (form.id.startsWith('live-report-filters') || form.id === 'live-report-list-filters' ||
         form.id === 'report-snapshot-filters' || form.id.startsWith('table-search-form-'));
    const scheduleForm = (form, delay) => {
        if (!form.checkValidity()) {
            clearTimeout(timer);
            if (request) request.abort();
            revision++;
            const alert = main.querySelector('#report-refresh-error');
            alert.textContent = form.id === 'live-report-list-filters'
                ? 'Vui lòng nhập kỳ báo cáo hợp lệ trước khi tìm kiếm.'
                : 'Vui lòng chọn dự án và nhập kỳ báo cáo hợp lệ trước khi tìm kiếm.';
            alert.hidden = false;
            setState(false, form.id === 'live-report-list-filters' || form.id.startsWith('live-report-filters'));
            return;
        }
        const url = new URL(form.action);
        url.search = new URLSearchParams(new FormData(form)).toString();
        if (!url.hash) url.hash = location.hash;
        schedule(url, delay, true, form);
    };

    document.addEventListener('change', event => {
        const control = event.target;
        if (!(control instanceof HTMLInputElement) || !control.matches('#report-snapshot-create input[name="ProjectIds"]')) return;
        const modal = control.closest('#report-snapshot-create');
        const count = modal.querySelectorAll('input[name="ProjectIds"]:checked').length;
        modal.querySelector('[data-report-project-selection]').textContent = count ? `${count} dự án được chọn` : 'Chọn dự án';
        if (count) modal.querySelector('#report-project-error').hidden = true;
    });
    document.addEventListener('submit', event => {
        const create = event.target.closest('#report-snapshot-create');
        if (create && !create.querySelector('input[name="ProjectIds"]:checked')) {
            event.preventDefault();
            create.querySelector('#report-project-error').hidden = false;
            create.querySelector('#ProjectIds').focus();
            return;
        }
        if (!searchForm(event.target)) return;
        event.preventDefault();
        scheduleForm(event.target, 0);
    });
    document.addEventListener('click', event => {
        const detail = event.target.closest('[data-report-detail]');
        if (detail && main.contains(detail) && event.button === 0 && !event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey) {
            try {
                sessionStorage.setItem(scrollKey, JSON.stringify({ url: location.pathname + location.search, y: window.scrollY }));
            } catch (error) {
                console.warn('Không thể lưu vị trí danh sách báo cáo.', error);
            }
        }
        const tab = event.target.closest('[data-report-tab]');
        if (tab && main.contains(tab)) {
            event.preventDefault();
            const hash = '#' + tab.dataset.reportTab;
            if (location.hash !== hash) history.pushState(history.state, '', location.pathname + location.search + hash);
            showPanel(hash);
            return;
        }
        const link = event.target.closest('.table-search-reset, .table-pagination a');
        if (!link || !main.contains(link) || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (link.closest('.disabled')) return;
        const url = new URL(link.href);
        const excludedForm = link.matches('.table-search-reset') && link.closest('.table-search-bar')?.querySelector('input[type="search"]')?.form;
        if (!url.hash) url.hash = location.hash;
        schedule(url, 0, true, excludedForm || null);
    });
    document.addEventListener('keydown', event => {
        const tab = event.target.closest('[data-report-tab]');
        if (!tab || !main.contains(tab)) return;
        const tabs = [...main.querySelectorAll('[data-report-tab]')];
        const index = tabs.indexOf(tab);
        const target = event.key === 'ArrowRight' ? tabs[(index + 1) % tabs.length] :
            event.key === 'ArrowLeft' ? tabs[(index + tabs.length - 1) % tabs.length] :
            event.key === 'Home' ? tabs[0] : event.key === 'End' ? tabs[tabs.length - 1] : null;
        if (!target) return;
        event.preventDefault();
        target.click();
        target.focus({ preventScroll: true });
    });
    window.addEventListener('popstate', () => {
        if (location.search !== appliedSearch) schedule(new URL(location.href), 0, false);
        else showPanel(location.hash);
    });
    showPanel(location.hash);
})();
