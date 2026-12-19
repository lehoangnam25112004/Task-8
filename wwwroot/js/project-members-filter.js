(() => {
    const panel = document.getElementById('project-members');
    if (!panel) return;

    const search = panel.querySelector('#project-member-search');
    const role = panel.querySelector('#project-member-role');
    const status = panel.querySelector('#project-member-status');
    const reset = panel.querySelector('#project-member-reset');
    const empty = panel.querySelector('#project-member-empty');
    const count = panel.querySelector('#project-member-count');
    const normalize = value => value.normalize('NFC').toLocaleLowerCase('vi').trim();
    const members = [...panel.querySelectorAll('[data-project-member]')].map(row => ({
        row,
        text: normalize([row.dataset.memberCode, row.dataset.memberName, row.dataset.memberEmail].join(' ')),
        roles: JSON.parse(row.dataset.memberRoles),
        status: row.dataset.memberStatus
    }));
    const filter = () => {
        const term = normalize(search.value);
        let visible = 0;
        members.forEach(member => {
            const matchesRole = !role.value || (role.value === 'unassigned'
                ? member.roles.length === 0
                : member.roles.includes(role.value.slice(5)));
            const matchesStatus = !status || !status.value || member.status === status.value;
            const matches = matchesRole && matchesStatus && member.text.includes(term);
            member.row.classList.toggle('d-none', !matches);
            if (matches) visible++;
        });
        empty.classList.toggle('d-none', visible !== 0);
        count.textContent = `Hiển thị ${visible}/${members.length} thành viên`;
    };

    search.addEventListener('input', filter);
    role.addEventListener('change', filter);
    if (status) status.addEventListener('change', filter);
    reset.addEventListener('click', () => {
        search.value = '';
        role.value = '';
        if (status) status.value = '';
        filter();
    });
    filter();
})();
