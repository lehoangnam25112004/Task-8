(() => {
    const equipmentContent = document.getElementById('equipment-index-content');
    const equipmentHistoryContent = document.getElementById('equipment-history-content');
    const projectContent = document.getElementById('project-resource-content');
    const materialContent = document.getElementById('material-index-content');
    const content = equipmentContent || equipmentHistoryContent || materialContent || document.getElementById('material-history-content') || projectContent;
    if (!content) return;

    const buttons = [...document.querySelectorAll('#material-index-tabs [data-bs-target], #material-history-tabs [data-bs-target], #equipment-index-tabs [data-bs-target], #equipment-history-tabs [data-bs-target], #project-detail-tabs [data-bs-target], #project-resource-tabs [data-bs-target]')];
    const normalizedHash = hash => ({
        '#material-catalog': '#material-catalog-tab',
        '#material-requests': '#material-requests-tab'
    })[hash] || hash;
    const updateEquipmentLinks = selected => {
        if (!equipmentContent) return;
        const active = selected || document.querySelector('#equipment-index-tabs .nav-link.active')?.dataset.bsTarget;
        document.querySelectorAll('a[data-equipment-return]').forEach(link => {
            const panel = link.closest('[data-equipment-table]');
            const tab = (panel ? `#${panel.id}` : active) === '#equipment-assignments' ? 'assignments' : 'equipment';
            const back = new URL(location.href);
            back.hash = '';
            back.searchParams.set('equipmentTab', tab);
            const target = new URL(link.href);
            target.searchParams.set('returnUrl', back.pathname + back.search);
            link.href = target;
        });
    };
    const updateMaterialLinks = selected => {
        if (!materialContent) return;
        const active = selected || location.hash ||
            document.querySelector('#material-index-tabs .nav-link.active')?.dataset.bsTarget;
        document.querySelectorAll('a[data-material-return]').forEach(link => {
            const panel = link.closest('[data-material-table]');
            const back = new URL(location.href);
            back.hash = panel ? panel.id : active;
            const target = new URL(link.href);
            target.searchParams.set('returnUrl', back.pathname + back.search + back.hash);
            link.href = target;
        });
    };
    let restoring = false;
    const showHash = (hash = location.hash) => {
        const params = new URLSearchParams(location.search);
        const defaultId = equipmentContent
            ? (params.get('equipmentTab') === 'assignments' ? 'equipment-assignments-button' : 'equipment-list-button')
            : (params.get('materialTab') === 'requests' ? 'material-requests-button' : 'material-catalog-button');
        const defaultButton = document.getElementById(defaultId) || buttons[0];
        const button = buttons.find(item => item.dataset.bsTarget === normalizedHash(hash)) ||
            (!hash ? defaultButton : null);
        if (button) {
            restoring = true;
            if (button.closest('#material-history-tabs')) {
                const outer = document.getElementById('material-history-button');
                if (outer) bootstrap.Tab.getOrCreateInstance(outer).show();
            }
            if (button.closest('#project-resource-tabs')) {
                bootstrap.Tab.getOrCreateInstance(document.getElementById('project-resources-button')).show();
            }
            bootstrap.Tab.getOrCreateInstance(button).show();
            restoring = false;
            updateEquipmentLinks(button.dataset.bsTarget);
            updateMaterialLinks();
        }
    };
    buttons.forEach(button => button.addEventListener('show.bs.tab', () => {
        if (!restoring) {
            const target = button.id === 'material-history-button'
                ? document.querySelector('#material-history-tabs .nav-link.active')?.dataset.bsTarget
                : button.id === 'project-resources-button'
                    ? document.querySelector('#project-resource-tabs .nav-link.active')?.dataset.bsTarget
                    : button.dataset.bsTarget;
            history.replaceState(null, '', location.pathname + location.search + (target || button.dataset.bsTarget));
            updateEquipmentLinks(button.dataset.bsTarget);
            updateMaterialLinks(target || button.dataset.bsTarget);
        }
    }));
    window.addEventListener('hashchange', () => showHash());
    const initialHash = (materialContent || equipmentContent) && window.initialTableTabHash;
    if (initialHash) {
        const fadingPanels = [...content.querySelectorAll('.tab-pane.fade')];
        fadingPanels.forEach(panel => panel.classList.remove('fade'));
        showHash(initialHash);
        fadingPanels.forEach(panel => panel.classList.add('fade'));
        const address = location.pathname + location.search;
        // Restoring the fragment before load lets the browser scroll to and focus the panel.
        const restoreHash = () => setTimeout(() => {
            if (!location.hash && location.pathname + location.search === address) {
                history.replaceState(history.state, '', address + initialHash);
                updateMaterialLinks();
                updateEquipmentLinks();
            }
        }, 0);
        if (document.readyState === 'complete') restoreHash();
        else window.addEventListener('load', restoreHash, { once: true });
    } else {
        showHash();
    }
    updateEquipmentLinks();
    updateMaterialLinks();

    let activeRequest;
    const update = async (url, pushHistory) => {
        activeRequest?.abort();
        const request = new AbortController();
        activeRequest = request;
        const startingHash = location.hash;
        content.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { signal: request.signal });
            if (!response.ok || response.redirected) throw new Error('Không thể tải danh sách.');
            const copy = new DOMParser().parseFromString(await response.text(), 'text/html');
            const panels = [...content.querySelectorAll(equipmentContent || equipmentHistoryContent ? '[data-equipment-table]' : '[data-material-table]')]
                .filter(panel => panel.querySelector('.table-search-bar'));
            const resultsSelector = equipmentContent || equipmentHistoryContent ? '.equipment-tab-results' : '.material-tab-results';
            const replacements = panels.flatMap(panel =>
                ['.table-search-bar', resultsSelector, '.table-pagination'].map(selector => [
                    panel.querySelector(selector), copy.querySelector(`#${panel.id} ${selector}`)
                ]));
            if (equipmentContent)
                replacements.push([document.getElementById('equipment-category-notice'),
                    copy.getElementById('equipment-category-notice')]);
            if (replacements.some(([current, next]) => !current || !next))
                throw new Error('Không tìm thấy danh sách.');
            const focused = document.activeElement;
            const focusId = focused?.id;
            replacements.forEach(([current, next]) => current.replaceWith(next));
            if (focusId) document.getElementById(focusId)?.focus({ preventScroll: true });
            if (pushHistory) {
                if (location.hash !== startingHash) url.hash = location.hash;
                history.pushState(null, '', url);
            } else {
                showHash();
            }
            updateEquipmentLinks();
            updateMaterialLinks();
        } catch (error) {
            if (error.name !== 'AbortError') location.assign(url);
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
        const link = event.target.closest('.table-pagination a.page-link, .table-search-bar a.table-search-reset');
        if (!link) return;
        event.preventDefault();
        if (link.getAttribute('aria-disabled') === 'true') return;
        update(new URL(link.href), true);
    });
    window.addEventListener('popstate', () => update(new URL(location.href), false));
    window.addEventListener('material-categories-changed', () => update(new URL(location.href), false));
})();
