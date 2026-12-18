(() => {
    const modal = document.getElementById('cost-snapshot-create');
    const form = modal.querySelector('form');
    const button = modal.querySelector('#ProjectIds');
    const selection = modal.querySelector('[data-project-selection]');
    const error = modal.querySelector('#snapshot-project-error');
    const projects = [...modal.querySelectorAll('input[name="ProjectIds"]')];

    const updateSelection = () => {
        const count = projects.filter(project => project.checked).length;
        selection.textContent = count ? `${count} dự án được chọn` : 'Chọn dự án';
        if (count) error.hidden = true;
    };

    projects.forEach(project => project.addEventListener('change', updateSelection));
    form.addEventListener('submit', event => {
        if (projects.some(project => project.checked)) return;
        event.preventDefault();
        error.hidden = false;
        button.focus();
    });
})();
