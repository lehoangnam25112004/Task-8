(() => {
    const showTeam = () => {
        if (!/^#team-\d+$/.test(location.hash)) return;
        const team = document.getElementById(location.hash.slice(1));
        const details = team?.querySelector('.collapse');
        if (details) bootstrap.Collapse.getOrCreateInstance(details, { toggle: false }).show();
    };
    window.addEventListener('hashchange', showTeam);
    showTeam();
})();
