window.uiErrorMessage = error => {
    if (error instanceof TypeError || error instanceof SyntaxError || error instanceof DOMException)
        return 'Không thể xử lý yêu cầu. Vui lòng thử lại.';
    return error instanceof Error ? error.message : 'Không thể xử lý yêu cầu. Vui lòng thử lại.';
};

(() => {
    const tabs = document.getElementById('document-detail-tabs') || document.getElementById('task-detail-tabs') ||
        document.getElementById('construction-log-detail-tabs') || document.getElementById('completion-tabs') ||
        document.getElementById('document-statistics-tabs');
    if (!tabs) return;
    const buttons = [...tabs.querySelectorAll('[data-bs-target]')];
    const showFragment = () => {
        const hash = tabs.id === 'completion-tabs' && window.location.hash === '#completion-expenses'
            ? '#completion-costs' : window.location.hash;
        const button = buttons.find(item => item.dataset.bsTarget === hash);
        if (button) bootstrap.Tab.getOrCreateInstance(button).show();
    };
    buttons.forEach(button => {
        const updateFragment = () => {
            window.history.replaceState(null, '', window.location.pathname + window.location.search + button.dataset.bsTarget);
        };
        button.addEventListener('click', updateFragment);
        button.addEventListener('show.bs.tab', updateFragment);
    });
    window.addEventListener('hashchange', showFragment);
    showFragment();
})();
(() => {
    const panel = document.getElementById('log-evidence');
    const form = document.getElementById('table-search-form-evidencePage');
    if (!panel || !form) return;

    let activeRequest;
    const updateResults = async (url, pushHistory) => {
        activeRequest?.abort();
        const request = new AbortController();
        activeRequest = request;
        panel.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { signal: request.signal });
            if (!response.ok || response.redirected) throw new Error('Không thể tải kết quả minh chứng.');
            const documentCopy = new DOMParser().parseFromString(await response.text(), 'text/html');
            const selectors = ['.table-search-bar', '.construction-log-evidence-results', '.table-pagination'];
            const replacements = selectors.map(selector => [panel.querySelector(selector), documentCopy.querySelector(`#log-evidence ${selector}`)]);
            if (replacements.some(([current, next]) => !current || !next))
                throw new Error('Không tìm thấy kết quả minh chứng.');
            const focused = document.activeElement;
            const focusedInBar = replacements[0][0].contains(focused);
            replacements.forEach(([current, next]) => current.replaceWith(next));
            if (focusedInBar) {
                const selector = focused.name
                    ? `[name="${CSS.escape(focused.name)}"]`
                    : 'button[type="submit"]';
                panel.querySelector(`.table-search-bar ${selector}`)?.focus({ preventScroll: true });
            }
            const otherPanels = panel.parentElement.querySelectorAll('.tab-pane[id]:not(#log-evidence)');
            otherPanels.forEach(other => {
                const bar = other.querySelector('.table-search-bar');
                const nextPanel = documentCopy.getElementById(other.id);
                const nextBar = nextPanel?.querySelector('.table-search-bar');
                if (!bar || !nextBar) return;
                bar.querySelectorAll(':scope > input[type="hidden"]').forEach(input => input.remove());
                const hidden = [...nextBar.querySelectorAll(':scope > input[type="hidden"]')];
                bar.prepend(...hidden);
                const reset = bar.querySelector('a.table-search-reset');
                const nextReset = nextBar.querySelector('a.table-search-reset');
                if (reset && nextReset) reset.setAttribute('href', nextReset.getAttribute('href'));
                const pagination = other.querySelector('.table-pagination');
                const nextPagination = nextPanel.querySelector('.table-pagination');
                if (pagination && nextPagination) pagination.replaceWith(nextPagination);
            });
            if (pushHistory) history.pushState(null, '', url);
        } catch (error) {
            if (error.name !== 'AbortError') window.location.assign(url);
        } finally {
            if (activeRequest === request) {
                panel.removeAttribute('aria-busy');
                activeRequest = null;
            }
        }
    };

    form.addEventListener('submit', event => {
        event.preventDefault();
        const url = new URL(form.action, window.location.href);
        url.search = new URLSearchParams(new FormData(form)).toString();
        updateResults(url, true);
    });
    panel.addEventListener('click', event => {
        if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        const link = event.target.closest('.table-pagination a.page-link, .table-search-bar a.table-search-reset');
        if (!link) return;
        event.preventDefault();
        if (link.getAttribute('aria-disabled') === 'true') return;
        updateResults(new URL(link.href), true);
    });
    window.addEventListener('popstate', () => {
        if (window.location.hash === '#log-evidence')
            updateResults(new URL(window.location.href), false);
    });
})();

(() => {
    const tabs = document.getElementById('contract-detail-tabs');
    if (!tabs) return;
    const historyTabs = document.getElementById('contract-history-tabs');
    const mainButtons = [...tabs.querySelectorAll('[data-bs-target]')];
    const historyButtons = historyTabs ? [...historyTabs.querySelectorAll('[data-bs-target]')] : [];
    const showFragment = () => {
        const fragment = window.location.hash;
        const historyButton = historyButtons.find(item => item.dataset.bsTarget === fragment);
        const mainButton = mainButtons.find(item =>
            item.dataset.bsTarget === (historyButton ? '#history' : fragment));
        if (mainButton) bootstrap.Tab.getOrCreateInstance(mainButton).show();
        if (historyButton) bootstrap.Tab.getOrCreateInstance(historyButton).show();
    };
    [...mainButtons, ...historyButtons].forEach(button => button.addEventListener('click', () => {
        const target = button.dataset.bsTarget === '#history'
            ? historyTabs?.querySelector('.nav-link.active')?.dataset.bsTarget || '#history'
            : button.dataset.bsTarget;
        window.history.replaceState(null, '', window.location.pathname + window.location.search + target);
    }));
    window.addEventListener('hashchange', showFragment);
    showFragment();
})();
