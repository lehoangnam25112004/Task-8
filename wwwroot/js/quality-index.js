(() => {
    const hashes = ['#quality-incident', '#quality-rfi', '#quality-inspection'];
    const initialHash = hashes.includes(location.hash) ? location.hash : '';
    if (initialHash) {
        document.documentElement.dataset.qualityInitialPanel = initialHash.slice(1);
        history.replaceState(history.state, '', location.pathname + location.search);
    }

    document.addEventListener('DOMContentLoaded', () => {
        const panels = [...document.querySelectorAll('[data-quality-panel]')];
        const tabs = [...document.querySelectorAll('[data-quality-tab]')];
        const heading = document.querySelector('[data-quality-heading]');
        const titleSeparator = document.title.indexOf(' - ');
        const titleSuffix = titleSeparator < 0 ? '' : document.title.slice(titleSeparator);
        const createButtons = [...document.querySelectorAll('[data-quality-create]')];
        const updateLinks = () => document.querySelectorAll('a[data-quality-return]').forEach(link => {
            const panel = link.closest('[data-quality-panel]') || panels.find(item => !item.hidden);
            const back = new URL(location.href);
            back.hash = panel ? panel.id : '';
            const url = new URL(link.href);
            url.searchParams.set('returnUrl', back.pathname + back.search + back.hash);
            link.href = url.href;
        });
        const showPanel = hash => {
            const selected = panels.find(panel => `#${panel.id}` === hash) || panels.find(panel => !panel.hidden);
            panels.forEach(panel => { panel.hidden = !!selected && panel !== selected; });
            createButtons.forEach(button => { button.hidden = button.dataset.qualityCreate !== selected?.id; });
            tabs.forEach(tab => {
                const active = tab.dataset.qualityTab === selected?.id;
                tab.classList.toggle('btn-primary', active);
                tab.classList.toggle('btn-secondary', !active);
                if (active) tab.setAttribute('aria-current', 'page');
                else tab.removeAttribute('aria-current');
                if (active && heading) {
                    heading.textContent = tab.dataset.qualityTitle;
                    document.title = tab.dataset.qualityTitle + titleSuffix;
                }
                const url = new URL(location.href);
                url.hash = tab.dataset.qualityTab;
                tab.href = url.href;
            });
            updateLinks();
        };
        showPanel(initialHash || location.hash);
        delete document.documentElement.dataset.qualityInitialPanel;

        if (initialHash) {
            const address = location.pathname + location.search;
            // Wait until native fragment scrolling has completed before restoring the URL.
            const restoreHash = () => setTimeout(() => {
                if (!location.hash && location.pathname + location.search === address)
                    history.replaceState(history.state, '', address + initialHash);
            }, 0);
            if (document.readyState === 'complete') restoreHash();
            else window.addEventListener('load', restoreHash, { once: true });
        }

        let activeRequest;
        const updateResults = async (url, pushHistory) => {
            activeRequest?.abort();
            const request = new AbortController();
            activeRequest = request;
            const startingHash = location.hash || initialHash || `#${panels.find(panel => !panel.hidden)?.id}`;
            const selected = panels.find(panel => `#${panel.id}` === startingHash);
            selected?.setAttribute('aria-busy', 'true');
            try {
                const response = await fetch(url, { signal: request.signal });
                if (!response.ok || response.redirected) throw new Error('Không thể tải danh sách.');
                const copy = new DOMParser().parseFromString(await response.text(), 'text/html');
                const focusedPanel = panels.find(panel => panel.querySelector('.table-search-bar')?.contains(document.activeElement));
                const replacements = panels.flatMap(panel =>
                    ['.table-search-bar', '.table-responsive', '.table-pagination'].map(selector =>
                        [panel.querySelector(selector), copy.querySelector(`#${panel.id} ${selector}`)]));
                if (replacements.some(([current, next]) => !current || !next))
                    throw new Error('Không tìm thấy danh sách.');
                replacements.forEach(([current, next]) => current.replaceWith(next));
                focusedPanel?.querySelector('.table-search-bar button[type="submit"]')?.focus({ preventScroll: true });
                if (pushHistory) {
                    if (location.hash && location.hash !== startingHash) url.hash = location.hash;
                    if (url.searchParams.has('QualityView'))
                        url.searchParams.set('QualityView', url.hash.slice('#quality-'.length));
                    history.pushState(null, '', url);
                }
                showPanel(location.hash);
            } catch (error) {
                if (error.name !== 'AbortError') location.assign(url);
            } finally {
                if (activeRequest === request) {
                    selected?.removeAttribute('aria-busy');
                    activeRequest = null;
                }
            }
        };
        document.addEventListener('submit', event => {
            const form = event.target;
            if (!form.matches('[data-quality-panel] form[id^="table-search-form-"]')) return;
            event.preventDefault();
            const url = new URL(form.action, location.href);
            const data = new FormData(form);
            url.search = new URLSearchParams(data).toString();
            url.hash = form.closest('[data-quality-panel]').id;
            if (url.searchParams.has('QualityView'))
                url.searchParams.set('QualityView', url.hash.slice('#quality-'.length));
            updateResults(url, true);
        });
        document.addEventListener('click', event => {
            if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            const link = event.target.closest('a');
            if (!link) return;
            if (link.matches('[data-quality-tab]')) {
                event.preventDefault();
                const url = new URL(location.href);
                url.hash = link.dataset.qualityTab;
                if (url.searchParams.has('QualityView'))
                    url.searchParams.set('QualityView', url.hash.slice('#quality-'.length));
                history.pushState(null, '', url);
                showPanel(url.hash);
                return;
            }
            if (!link.closest('[data-quality-panel]') ||
                !link.matches('.table-pagination a.page-link, .table-search-bar a.table-search-reset')) return;
            event.preventDefault();
            if (link.getAttribute('aria-disabled') !== 'true') updateResults(new URL(link.href), true);
        });
        window.addEventListener('hashchange', () => showPanel(location.hash));
        window.addEventListener('popstate', () => updateResults(new URL(location.href), false));
    });
})();
