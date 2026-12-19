(() => {
    const tabs = document.getElementById('contract-detail-tabs');
    if (!tabs) return;

    const create = document.getElementById('contract-create-amendment');
    const update = () => {
        if (create) create.classList.toggle('d-none',
            tabs.querySelector('.nav-link.active')?.dataset.bsTarget !== '#amendments');
    };
    tabs.addEventListener('shown.bs.tab', update);
    update();

    document.querySelectorAll('[data-contract-search]').forEach(form => {
        const advanced = form.querySelector('[data-contract-advanced]');
        const search = form.querySelector('input[type="search"]');
        const filters = [...advanced.querySelectorAll('select')];
        const reset = form.querySelector('.table-search-reset');
        const updateReset = () => {
            reset.hidden = !search.value.trim() && !filters.some(filter => filter.value);
        };
        form.addEventListener('input', updateReset);
        form.addEventListener('change', updateReset);
        updateReset();
    });
})();
