(() => {
    const tabs = document.getElementById('task-detail-tabs');
    if (!tabs) return;
    const actions = [...document.querySelectorAll('[data-task-context-tab]')];
    const update = target => actions.forEach(action =>
        action.classList.toggle('d-none', action.dataset.taskContextTab !== target));
    tabs.addEventListener('show.bs.tab', event => update(event.target.dataset.bsTarget));
    update(tabs.querySelector('.nav-link.active')?.dataset.bsTarget);
})();
