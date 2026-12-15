(() => {
    const aliases = {
        '#incident-history': '#quality-detail-history',
        '#quality-detail-rfi-history': '#quality-detail-history',
        '#quality-detail-rfi-responses': '#quality-detail-history',
        '#inspection-history': '#quality-detail-history',
        '#quality-evidence': '#quality-detail-evidence',
        '#punch-list': '#quality-detail-punch'
    };
    const rfiAliases = {
        '#rfi-history': '#quality-detail-rfi-history',
        '#rfi-responses': '#quality-detail-rfi-responses'
    };
    const initialHash = rfiAliases[location.hash] || (aliases[location.hash] && !location.hash.startsWith('#quality-detail-rfi-')
        ? aliases[location.hash] : location.hash);
    if (initialHash.startsWith('#quality-detail-')) {
        document.documentElement.dataset.qualityDetailInitial = 'true';
        history.replaceState(history.state, '', location.pathname + location.search);
    }

    document.addEventListener('DOMContentLoaded', () => {
        const panels = [...document.querySelectorAll('[data-quality-detail-panel]')];
        const tabs = [...document.querySelectorAll('[data-quality-detail-tab]')];
        const rfiPanels = [...document.querySelectorAll('[data-quality-rfi-panel]')];
        const rfiTabs = [...document.querySelectorAll('[data-quality-rfi-tab]')];
        let rfiHash = '#quality-detail-rfi-responses';
        const currentUrl = panel => location.pathname + location.search + '#' + panel.id;
        const updateReturns = () => panels.forEach(panel => {
            const target = currentUrl(panel);
            panel.querySelectorAll('input[name=detailReturnUrl]').forEach(input => { input.value = target; });
            panel.querySelectorAll('form a').forEach(link => {
                if (link.textContent.trim() === 'Hủy') link.href = target;
            });
            panel.querySelectorAll('a[data-quality-detail-return]').forEach(link => {
                const url = new URL(link.href);
                url.searchParams.set('returnUrl', target);
                link.href = url.href;
            });
        });
        const showPanel = hash => {
            const canonical = rfiAliases[hash] || hash;
            const selectedRfi = rfiPanels.find(panel => `#${panel.dataset.qualityRfiPanel}` === canonical);
            if (selectedRfi) rfiHash = canonical;
            rfiPanels.forEach(panel => { panel.hidden = `#${panel.dataset.qualityRfiPanel}` !== rfiHash; });
            rfiTabs.forEach(tab => {
                const active = `#${tab.dataset.qualityRfiTab}` === rfiHash;
                tab.classList.toggle('active', active);
                tab.setAttribute('aria-selected', String(active));
                tab.tabIndex = active ? 0 : -1;
            });
            const normalized = aliases[canonical] || canonical;
            const selected = panels.find(panel => `#${panel.id}` === normalized) || panels[0];
            panels.forEach(panel => { panel.hidden = panel !== selected; });
            tabs.forEach(tab => {
                const active = tab.dataset.qualityDetailTab === selected.id;
                tab.classList.toggle('active', active);
                tab.setAttribute('aria-selected', String(active));
                tab.tabIndex = active ? 0 : -1;
                if (active) tab.setAttribute('aria-current', 'page');
                else tab.removeAttribute('aria-current');
            });
            updateReturns();
        };
        showPanel(initialHash);
        delete document.documentElement.dataset.qualityDetailInitial;
        if (initialHash.startsWith('#quality-detail-')) {
            const address = location.pathname + location.search;
            const restore = () => setTimeout(() => {
                if (!location.hash && location.pathname + location.search === address)
                    history.replaceState(history.state, '', address + initialHash);
            }, 0);
            if (document.readyState === 'complete') restore();
            else window.addEventListener('load', restore, { once: true });
        }
        const activateTab = tab => {
            const hash = tab.dataset.qualityDetailTab === 'quality-detail-history' && rfiPanels.length
                ? rfiHash : '#' + tab.dataset.qualityDetailTab;
            history.pushState(null, '', location.pathname + location.search + hash);
            showPanel(hash);
        };
        tabs.forEach(tab => {
            tab.addEventListener('click', () => activateTab(tab));
            tab.addEventListener('keydown', event => {
                const index = tabs.indexOf(tab);
                const target = event.key === 'ArrowRight' ? tabs[(index + 1) % tabs.length] :
                    event.key === 'ArrowLeft' ? tabs[(index + tabs.length - 1) % tabs.length] :
                    event.key === 'Home' ? tabs[0] : event.key === 'End' ? tabs[tabs.length - 1] : null;
                if (!target) return;
                event.preventDefault();
                activateTab(target);
                target.focus({ preventScroll: true });
            });
            const activateRfiTab = tab => {
                const hash = '#' + tab.dataset.qualityRfiTab;
                if (location.hash === hash) return;
                history.pushState(null, '', location.pathname + location.search + hash);
                showPanel(hash);
            };
            rfiTabs.forEach(tab => {
                tab.addEventListener('click', () => activateRfiTab(tab));
                tab.addEventListener('keydown', event => {
                    const index = rfiTabs.indexOf(tab);
                    const target = event.key === 'ArrowRight' ? rfiTabs[(index + 1) % rfiTabs.length] :
                        event.key === 'ArrowLeft' ? rfiTabs[(index + rfiTabs.length - 1) % rfiTabs.length] :
                        event.key === 'Home' ? rfiTabs[0] : event.key === 'End' ? rfiTabs[rfiTabs.length - 1] : null;
                    if (!target) return;
                    event.preventDefault();
                    activateRfiTab(target);
                    target.focus({ preventScroll: true });
                });
            });
        });

        let activeRequest;
        const update = async (url, pushHistory) => {
            activeRequest?.abort();
            const request = new AbortController();
            activeRequest = request;
            const startingHash = location.hash;
            try {
                const response = await fetch(url, { signal: request.signal });
                if (!response.ok || response.redirected) throw new Error('Không thể tải danh sách.');
                const copy = new DOMParser().parseFromString(await response.text(), 'text/html');
                const replacements = panels.flatMap(panel => {
                    const bars = [...panel.querySelectorAll('.table-search-bar')];
                    const incoming = [...copy.querySelectorAll(`#${panel.id} .table-search-bar`)];
                    const pages = [...panel.querySelectorAll('.table-pagination')];
                    const incomingPages = [...copy.querySelectorAll(`#${panel.id} .table-pagination`)];
                    if (bars.length !== incoming.length || bars.length !== pages.length || pages.length !== incomingPages.length)
                        throw new Error('Không tìm thấy danh sách.');
                    return bars.flatMap((bar, index) => {
                        const next = incoming[index];
                        return [[bar, next], [bar.nextElementSibling, next.nextElementSibling],
                            [pages[index], incomingPages[index]]];
                    });
                });
                if (replacements.some(([current, next]) => !current || !next))
                    throw new Error('Không tìm thấy danh sách.');
                replacements.forEach(([current, next]) => current.replaceWith(next));
                if (pushHistory) {
                    if (location.hash !== startingHash) url.hash = location.hash;
                    history.pushState(null, '', url);
                }
                showPanel(location.hash);
            } catch (error) {
                if (error.name !== 'AbortError') location.assign(url);
            } finally {
                if (activeRequest === request) activeRequest = null;
            }
        };
        document.addEventListener('submit', event => {
            const form = event.target;
            if (!form.matches('[data-quality-detail-panel] form[id^="table-search-form-"]')) return;
            event.preventDefault();
            const url = new URL(form.action, location.href);
            url.search = new URLSearchParams(new FormData(form)).toString();
            const rfiPanel = form.closest('[data-quality-rfi-panel]');
            url.hash = rfiPanel ? rfiPanel.dataset.qualityRfiPanel : form.closest('[data-quality-detail-panel]').id;
            update(url, true);
        });
        document.addEventListener('click', event => {
            if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            const cancel = event.target.closest('[data-quality-detail-panel] form a');
            if (cancel?.textContent.trim() === 'Hủy') {
                event.preventDefault();
                cancel.closest('form').reset();
                return;
            }
            const link = event.target.closest('[data-quality-detail-panel] .table-pagination a.page-link, [data-quality-detail-panel] .table-search-reset');
            if (!link) return;
            event.preventDefault();
            if (link.getAttribute('aria-disabled') !== 'true') {
                const url = new URL(link.href);
                const rfiPanel = link.closest('[data-quality-rfi-panel]');
                if (rfiPanel) url.hash = rfiPanel.dataset.qualityRfiPanel;
                update(url, true);
            }
        });
        window.addEventListener('hashchange', () => showPanel(location.hash));
        window.addEventListener('popstate', () => update(new URL(location.href), false));
    });
})();
