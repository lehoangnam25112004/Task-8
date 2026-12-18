(() => {
    const initialize = form => {
        const container = form.querySelector('#handover-items');
        const original = container.firstElementChild.cloneNode(true);
        const reindex = () => container.querySelectorAll('.handover-row').forEach((row, i) => {
            row.querySelectorAll('[name]').forEach(input => { input.name = input.name.replace(/Items\[\d+\]/, `Items[${i}]`); });
            row.querySelectorAll('[id]').forEach(input => { input.id = input.id.replace(/Items_\d+__/, `Items_${i}__`); });
            row.querySelectorAll('[data-valmsg-for]').forEach(input => { input.dataset.valmsgFor = input.dataset.valmsgFor.replace(/Items\[\d+\]/, `Items[${i}]`); });
        });
        form.querySelector('#add-handover-row').addEventListener('click', () => {
            const row = original.cloneNode(true);
            row.querySelectorAll('input').forEach(input => { input.value = ''; });
            row.querySelectorAll('select').forEach(input => { input.selectedIndex = 0; });
            container.appendChild(row);
            reindex();
        });
        container.addEventListener('click', event => {
            if (event.target.classList.contains('remove-row') && container.children.length > 1) {
                event.target.closest('.handover-row').remove();
                reindex();
            }
        });
    };
    document.querySelectorAll('form[data-handover-editor]').forEach(initialize);
    document.addEventListener('handover:editor-ready', event => initialize(event.target));
})();
