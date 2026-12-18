(() => {
    const initialHash = location.hash;
    const target = initialHash === '#completion-expenses' ? '#completion-costs' : initialHash;
    if (!['#completion-handovers', '#completion-costs', '#completion-tasks'].includes(target)) return;
    history.replaceState(history.state, '', location.pathname + location.search);
    document.addEventListener('DOMContentLoaded', () => {
        const button = document.querySelector(`#completion-tabs [data-bs-target="${target}"]`);
        if (button) bootstrap.Tab.getOrCreateInstance(button).show();
        history.replaceState(history.state, '', location.pathname + location.search);
    });
    window.addEventListener('load', () => {
        setTimeout(() => {
            if (!location.hash)
                history.replaceState(history.state, '', location.pathname + location.search + initialHash);
        }, 0);
    });
})();
