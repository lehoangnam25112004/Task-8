(() => {
    const select = document.getElementById('material-category-select');
    const input = document.getElementById('Category');
    if (!select || !input) return;

    const syncSelection = () => {
        const option = [...select.options].find(item => item.value === input.value);
        select.selectedIndex = option ? option.index : -1;
    };
    select.addEventListener('change', () => { input.value = select.value; });
    input.addEventListener('input', syncSelection);
    syncSelection();
})();
