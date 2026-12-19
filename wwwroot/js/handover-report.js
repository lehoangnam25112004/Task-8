(() => {
    const form = document.getElementById('handover-report-filters');
    const project = document.getElementById('ProjectId');
    const period = document.getElementById('report-period');
    const start = document.getElementById('StartDate');
    const end = document.getElementById('EndDate');
    const search = document.querySelector('.quality-search-controls input[type="search"]');
    const searchActions = document.querySelector('.quality-search-controls > div');
    const error = document.getElementById('report-refresh-error');
    const status = document.getElementById('report-refresh-status');
    const replaceIds = ['report-validation', 'report-export-actions', 'report-list-data'];
    const resultIds = ['report-export-actions', 'report-list-data'];
    const today = new Date(Date.now() + 7 * 60 * 60 * 1000);
    const year = today.getUTCFullYear();
    const month = today.getUTCMonth();
    const dateString = date => date.toISOString().slice(0, 10);
    const previousEnd = new Date(Date.UTC(year, month, 0));
    const periods = {
        month: [dateString(new Date(Date.UTC(year, month, 1))), dateString(today)],
        'previous-month': [dateString(new Date(Date.UTC(previousEnd.getUTCFullYear(), previousEnd.getUTCMonth(), 1))), dateString(previousEnd)],
        year: [dateString(new Date(Date.UTC(year, 0, 1))), dateString(today)]
    };
    const syncPeriod = () => {
        period.value = Object.keys(periods).find(key => periods[key][0] === start.value && periods[key][1] === end.value) || '';
    };
    syncPeriod();
    period.disabled = false;
    if (['#handover-report-list', '#handover-report-summary'].includes(location.hash))
        history.replaceState(history.state, '', location.pathname + location.search);
    const updateReset = () => {
        const hasFilter = project.value || search.value.trim() ||
            start.value !== periods.month[0] || end.value !== periods.month[1];
        const reset = searchActions.querySelector('.table-search-reset');
        if (hasFilter && !reset)
            searchActions.append(document.getElementById('report-reset-template').content.cloneNode(true));
        else if (!hasFilter && reset)
            reset.remove();
    };
    const setPending = (pending, stale) => {
        resultIds.forEach(id => {
            const element = document.getElementById(id);
            element.inert = stale;
            element.classList.toggle('report-stale', stale);
            element.setAttribute('aria-busy', String(pending));
        });
        status.textContent = pending ? 'Đang cập nhật báo cáo…' : '';
    };
    let timer;
    let currentRequest;
    let revision = 0;
    let appliedSearch = location.search;
    const schedule = delay => {
        const requestRevision = ++revision;
        clearTimeout(timer);
        if (currentRequest) currentRequest.abort();
        error.hidden = true;
        updateReset();
        setPending(true, true);
        timer = setTimeout(async () => {
            const controller = new AbortController();
            currentRequest = controller;
            const url = new URL(form.action);
            url.search = new URLSearchParams(new FormData(form)).toString();
            url.hash = '';
            try {
                const response = await fetch(url, { signal: controller.signal });
                if (!response.ok) throw new Error(`HTTP ${response.status}`);
                const documentResult = new DOMParser().parseFromString(await response.text(), 'text/html');
                const replacements = replaceIds.map(id => documentResult.getElementById(id));
                const note = documentResult.getElementById('report-state-note');
                if (replacements.some(element => !element) || !note)
                    throw new Error('Phiên đăng nhập hoặc nội dung báo cáo không hợp lệ');
                if (requestRevision !== revision) return;
                history.replaceState(history.state, '', url.pathname + url.search);
                appliedSearch = location.search;
                replaceIds.forEach((id, index) => {
                    document.getElementById(id).replaceChildren(...replacements[index].childNodes);
                });
                const stateNote = document.getElementById('report-state-note');
                stateNote.replaceChildren(...note.childNodes);
                stateNote.hidden = note.hidden;
                const oldReset = searchActions.querySelector('.table-search-reset');
                const newReset = documentResult.querySelector('.table-search-reset');
                if (oldReset) oldReset.remove();
                if (newReset) searchActions.append(newReset);
                updateReset();
                setPending(false, false);
            } catch (reason) {
                if (reason.name === 'AbortError' || requestRevision !== revision) return;
                console.error('Lỗi cập nhật báo cáo bàn giao:', reason);
                error.textContent = `Không thể cập nhật báo cáo (${window.uiErrorMessage(reason)}). Kết quả cũ chưa được cập nhật; vui lòng thử lại.`;
                error.hidden = false;
                setPending(false, true);
            } finally {
                if (currentRequest === controller) currentRequest = null;
            }
        }, delay);
    };
    project.addEventListener('change', () => schedule(0));
    period.addEventListener('change', () => {
        if (period.value) [start.value, end.value] = periods[period.value];
        schedule(0);
    });
    [start, end].forEach(input => {
        input.addEventListener('input', () => { syncPeriod(); schedule(250); });
        input.addEventListener('change', () => { syncPeriod(); schedule(0); });
    });
    search.addEventListener('input', () => schedule(250));
    form.addEventListener('submit', event => {
        event.preventDefault();
        schedule(0);
    });
    window.addEventListener('popstate', () => {
        if (location.search !== appliedSearch) location.reload();
    });
    updateReset();
})();
