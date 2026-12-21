(() => {
    const aliases = {
        '#incident-history': '#quality-detail-history',
        '#quality-detail-rfi-history': '#quality-detail-history',
        '#quality-detail-rfi-responses': '#quality-detail-history',
        '#quality-detail-rfi-assign': '#quality-detail-overview',
        '#quality-detail-rfi-reply': '#quality-detail-overview',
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
        const rfiActionPanels = [...document.querySelectorAll('[data-quality-rfi-action-panel]')];
        const rfiActionTabs = [...document.querySelectorAll('[data-quality-rfi-action-tab]')];
        const rfiResponseForm = document.querySelector('[data-quality-rfi-response-form]');
        let rfiHash = '#quality-detail-rfi-responses';
        let rfiActionHash = '#quality-detail-rfi-assign';
        const currentUrl = panel => location.pathname + location.search + '#' + panel.id;
        const updateReturns = () => panels.forEach(panel => {
            const target = currentUrl(panel);
            const actionTarget = element => {
                const actionPanel = element.closest('[data-quality-rfi-action-panel]');
                return actionPanel ? location.pathname + location.search + '#' + actionPanel.dataset.qualityRfiActionPanel : target;
            };
            panel.querySelectorAll('input[name=detailReturnUrl]').forEach(input => { input.value = actionTarget(input); });
            panel.querySelectorAll('form a').forEach(link => {
                if (link.textContent.trim() === 'Hủy') link.href = actionTarget(link);
            });
            panel.querySelectorAll('a[data-quality-detail-return]').forEach(link => {
                const url = new URL(link.href);
                url.searchParams.set('returnUrl', target);
                link.href = url.href;
            });
            if (rfiResponseForm && panel.contains(rfiResponseForm)) {
                const url = new URL(rfiResponseForm.action);
                url.searchParams.set('returnUrl', actionTarget(rfiResponseForm));
                rfiResponseForm.action = url.href;
            }
        });
        const evidenceForm = document.getElementById('quality-evidence-form');
        const evidenceToggle = document.querySelector('[data-quality-evidence-toggle]');
        if (evidenceForm && evidenceToggle) {
            const setEvidenceOpen = open => {
                if (!open) {
                    evidenceForm.reset();
                    updateReturns();
                }
                evidenceForm.hidden = !open;
                evidenceToggle.setAttribute('aria-expanded', String(open));
            };
            evidenceToggle.addEventListener('click', () => setEvidenceOpen(evidenceForm.hidden));
            evidenceForm.querySelector('[data-quality-evidence-cancel]').addEventListener('click', () => {
                setEvidenceOpen(false);
                evidenceToggle.focus();
            });
        }
        const punchForm = document.getElementById('quality-punch-form');
        const punchToggle = document.querySelector('[data-quality-punch-toggle]');
        if (punchForm && punchToggle) {
            const setPunchOpen = open => {
                if (!open) {
                    punchForm.reset();
                    updateReturns();
                }
                punchForm.hidden = !open;
                punchToggle.setAttribute('aria-expanded', String(open));
            };
            punchToggle.addEventListener('click', () => setPunchOpen(punchForm.hidden));
            punchForm.querySelector('[data-quality-punch-cancel]').addEventListener('click', () => {
                setPunchOpen(false);
                punchToggle.focus();
            });
        }
        const showPanel = hash => {
            const canonical = rfiAliases[hash] || hash;
            const selectedRfi = rfiPanels.find(panel => `#${panel.dataset.qualityRfiPanel}` === canonical);
            if (selectedRfi) rfiHash = canonical;
            const selectedRfiAction = rfiActionPanels.find(panel => `#${panel.dataset.qualityRfiActionPanel}` === canonical);
            if (selectedRfiAction) rfiActionHash = canonical;
            rfiPanels.forEach(panel => { panel.hidden = `#${panel.dataset.qualityRfiPanel}` !== rfiHash; });
            rfiTabs.forEach(tab => {
                const active = `#${tab.dataset.qualityRfiTab}` === rfiHash;
                tab.classList.toggle('active', active);
                tab.setAttribute('aria-selected', String(active));
                tab.tabIndex = active ? 0 : -1;
            });
            rfiActionPanels.forEach(panel => { panel.hidden = `#${panel.dataset.qualityRfiActionPanel}` !== rfiActionHash; });
            rfiActionTabs.forEach(tab => {
                const active = `#${tab.dataset.qualityRfiActionTab}` === rfiActionHash;
                tab.classList.toggle('active', active);
                tab.setAttribute('aria-selected', String(active));
                tab.tabIndex = active ? 0 : -1;
            });
            const normalized = aliases[canonical] || canonical;
            const selected = panels.find(panel => `#${panel.id}` === normalized) || panels[0];
            panels.forEach(panel => { panel.hidden = panel !== selected; });
            if (punchToggle) punchToggle.hidden = selected.id !== 'quality-detail-punch';
            if (evidenceToggle) evidenceToggle.hidden = selected.id !== 'quality-detail-evidence';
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
                ? rfiHash : tab.dataset.qualityDetailTab === 'quality-detail-overview' && rfiActionPanels.length
                    ? rfiActionHash : '#' + tab.dataset.qualityDetailTab;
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
            const activateRfiActionTab = tab => {
                const hash = '#' + tab.dataset.qualityRfiActionTab;
                if (location.hash === hash) return;
                history.pushState(null, '', location.pathname + location.search + hash);
                showPanel(hash);
            };
            rfiActionTabs.forEach(tab => {
                tab.addEventListener('click', () => activateRfiActionTab(tab));
                tab.addEventListener('keydown', event => {
                    const index = rfiActionTabs.indexOf(tab);
                    const target = event.key === 'ArrowRight' ? rfiActionTabs[(index + 1) % rfiActionTabs.length] :
                        event.key === 'ArrowLeft' ? rfiActionTabs[(index + rfiActionTabs.length - 1) % rfiActionTabs.length] :
                        event.key === 'Home' ? rfiActionTabs[0] : event.key === 'End' ? rfiActionTabs[rfiActionTabs.length - 1] : null;
                    if (!target) return;
                    event.preventDefault();
                    activateRfiActionTab(target);
                    target.focus({ preventScroll: true });
                });
            });
            if (rfiResponseForm) {
                const errors = rfiResponseForm.querySelector('[data-quality-rfi-response-errors]');
                const submit = rfiResponseForm.querySelector('button[type=submit]');
                rfiResponseForm.addEventListener('submit', async event => {
                    event.preventDefault();
                    if (submit.disabled) return;
                    submit.disabled = true;
                    errors.hidden = true;
                    try {
                        const response = await fetch(rfiResponseForm.action, {
                            method: 'POST',
                            body: new FormData(rfiResponseForm),
                            headers: { 'X-Requested-With': 'XMLHttpRequest' }
                        });
                        if (response.status === 400 && response.headers.get('content-type')?.includes('application/json')) {
                            const result = await response.json();
                            errors.textContent = result.errors?.join(' ') || 'Dữ liệu phản hồi không hợp lệ.';
                            errors.hidden = false;
                            return;
                        }
                        if (!response.ok) throw new Error(`Không thể gửi phản hồi (${response.status}).`);
                        const result = await response.json();
                        if (typeof result.redirectUrl !== 'string' || !result.redirectUrl)
                            throw new Error('Không có địa chỉ trở về.');
                        const target = new URL(result.redirectUrl, location.href);
                        if (target.origin !== location.origin) throw new Error('Địa chỉ trở về không hợp lệ.');
                        if (target.pathname === location.pathname && target.search === location.search) {
                            history.replaceState(history.state, '', target.href);
                            location.reload();
                        } else {
                            location.assign(target.href);
                        }
                    } catch (error) {
                        console.error('Không thể gửi phản hồi RFI.', error);
                        errors.textContent = 'Không thể gửi phản hồi. Vui lòng tải lại trang và thử lại.';
                        errors.hidden = false;
                    } finally {
                        submit.disabled = false;
                    }
                });
            }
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
                if (cancel.closest('form') === rfiResponseForm) {
                    rfiResponseForm.querySelector('[data-quality-rfi-response-errors]').hidden = true;
                }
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
