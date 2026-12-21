(() => {
    const initialHash = location.hash;
    const initialPanels = document.currentScript.dataset.panels.split(' ');
    const anchoredHash = document.currentScript.hasAttribute('data-anchored-hash');
    const initialOtherPanel = initialPanels.slice(1).some(id => initialHash === '#' + id);
    const interceptHash = initialOtherPanel && !anchoredHash;
    if (initialOtherPanel) document.documentElement.dataset.detailOtherInitial = 'true';
    if (interceptHash) {
        history.replaceState(history.state, '', location.pathname + location.search);
    }

    document.addEventListener('DOMContentLoaded', () => {
        const panels = [...document.querySelectorAll('[data-detail-panel]')];
        const tabs = [...document.querySelectorAll('[data-detail-tab]')];
        const panelHash = panel => '#' + (panel.dataset.detailFragment || panel.id);
        const showPanel = hash => {
            const alias = document.getElementById(hash.slice(1));
            const selected = panels.find(panel => panelHash(panel) === hash || panel.id === alias?.dataset.detailTarget) || panels[0];
            panels.forEach(panel => { panel.hidden = panel !== selected; });
            document.querySelectorAll('[data-detail-show-for]').forEach(element => {
                element.hidden = element.dataset.detailShowFor !== selected.id;
            });
            tabs.forEach(tab => {
                const active = tab.dataset.detailTab === selected.id;
                tab.classList.toggle('active', active);
                tab.setAttribute('aria-selected', String(active));
                tab.tabIndex = active ? 0 : -1;
                if (active) tab.setAttribute('aria-current', 'page');
                else tab.removeAttribute('aria-current');
            });
            document.querySelectorAll('[data-detail-return]').forEach(link => {
                const url = new URL(link.href);
                url.searchParams.set('returnUrl', location.pathname + location.search + panelHash(selected));
                link.href = url.href;
            });
            document.querySelectorAll('[data-detail-form]').forEach(form => {
                const url = new URL(form.action);
                url.hash = panelHash(selected);
                form.action = url.href;
            });
            document.querySelectorAll('[data-cost-report-snapshot="true"]').forEach(link => {
                const url = new URL(link.href);
                url.searchParams.set('returnReport', location.pathname + location.search + panelHash(selected));
                link.href = url.href;
            });
            document.querySelectorAll('[data-cost-report-current="true"]').forEach(link => {
                link.href = location.pathname + location.search + panelHash(selected);
            });
        };
        showPanel(initialHash);
        delete document.documentElement.dataset.detailOtherInitial;
        if (interceptHash) {
            history.replaceState(history.state, '', location.pathname + location.search + initialHash);
        }

        const activate = tab => {
            const hash = panelHash(panels.find(panel => panel.id === tab.dataset.detailTab));
            if (location.hash !== hash)
                history.pushState(null, '', location.pathname + location.search + hash);
            showPanel(hash);
        };
        tabs.forEach(tab => {
            tab.addEventListener('click', () => activate(tab));
            tab.addEventListener('keydown', event => {
                const index = tabs.indexOf(tab);
                const target = event.key === 'ArrowRight' ? tabs[(index + 1) % tabs.length] :
                    event.key === 'ArrowLeft' ? tabs[(index + tabs.length - 1) % tabs.length] :
                    event.key === 'Home' ? tabs[0] : event.key === 'End' ? tabs[tabs.length - 1] : null;
                if (!target) return;
                event.preventDefault();
                activate(target);
                target.focus({ preventScroll: true });
            });
        });
        window.addEventListener('hashchange', () => showPanel(location.hash));
    });
})();
