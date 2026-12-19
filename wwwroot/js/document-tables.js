(() => {
    const content = document.querySelector('[data-document-tables], [data-task-tables]');
    if (!content) return;
    const taskTables = content.hasAttribute('data-task-tables');
    const resultsSelector = taskTables ? '.task-detail-results' : '.document-table-results';
    const searchSelector = taskTables ? '.task-detail-search' : '.document-history-search';
    let activeRequest;
    const update = async (url, pushHistory) => {
        activeRequest?.abort();
        const request = new AbortController();
        activeRequest = request;
        const startingHash = location.hash;
        const panels = [...content.querySelectorAll('.tab-pane[id]')]
            .filter(panel => panel.querySelector('.table-search-bar'));
        content.setAttribute('aria-busy', 'true');
        const scroll = panels.map(panel => [panel.id, panel.querySelector(resultsSelector).scrollTop]);
        try {
            const response = await fetch(url, { signal: request.signal });
            if (!response.ok || response.redirected) throw new Error(`Không thể tải dữ liệu (HTTP ${response.status}).`);
            const copy = new DOMParser().parseFromString(await response.text(), 'text/html');
            const replacements = panels.flatMap(panel =>
                [searchSelector, resultsSelector, '.table-pagination'].map(selector => [
                    panel.querySelector(selector), copy.querySelector(`#${panel.id} ${selector}`)
                ]));
            if (replacements.some(([current, next]) => !current || !next))
                throw new Error('Không tìm thấy bảng dữ liệu.');
            const focused = document.activeElement;
            const focusPanel = focused.closest('.tab-pane');
            const focusSelector = focused.id ? `#${CSS.escape(focused.id)}`
                : focused.matches('button[type="submit"]') ? 'button[type="submit"]' : null;
            replacements.forEach(([current, next]) => current.replaceWith(next));
            scroll.forEach(([id, top]) => {
                const results = document.getElementById(id).querySelector(resultsSelector);
                results.scrollTop = url.hash === `#${id}` ? 0 : top;
            });
            if (focusSelector && focusPanel?.classList.contains('active'))
                focusPanel.querySelector(focusSelector)?.focus({ preventScroll: true });
            if (pushHistory) {
                if (location.hash !== startingHash) url.hash = location.hash;
                history.pushState(null, '', url);
            }
            content.querySelector('.document-table-error')?.remove();
        } catch (error) {
            if (error.name !== 'AbortError') {
                console.error('Lỗi tải bảng dữ liệu:', error.message);
                let notice = content.querySelector('.document-table-error');
                if (!notice) {
                    notice = document.createElement('div');
                    notice.className = 'alert alert-danger document-table-error';
                    notice.setAttribute('role', 'alert');
                    content.prepend(notice);
                }
                notice.textContent = 'Không thể tải dữ liệu. Vui lòng thử lại hoặc tải lại trang.';
            }
        } finally {
            if (activeRequest === request) {
                content.removeAttribute('aria-busy');
                activeRequest = null;
            }
        }
    };
    content.addEventListener('submit', event => {
        const form = event.target;
        if (!form.matches('form[id^="table-search-form-"]')) return;
        event.preventDefault();
        const url = new URL(form.action, location.href);
        url.search = new URLSearchParams(new FormData(form)).toString();
        update(url, true);
    });
    content.addEventListener('click', event => {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        const link = event.target.closest('.table-pagination a.page-link, .table-search-reset');
        if (!link || !content.contains(link)) return;
        event.preventDefault();
        if (link.getAttribute('aria-disabled') !== 'true') update(new URL(link.href), true);
    });
    window.addEventListener('popstate', () => {
        window.dispatchEvent(new Event('hashchange'));
        update(new URL(location.href), false);
    });
})();
