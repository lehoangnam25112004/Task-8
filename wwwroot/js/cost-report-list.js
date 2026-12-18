(() => {
    const url = new URL(location.href);
    const fragments = ['#cost-summary', '#cost-categories', '#cost-work-items', '#cost-maintenance', '#cost-expenses'];
    const hasProject = [...url.searchParams.keys()].some(key => key.toLowerCase() === 'projectid');
    if (hasProject && fragments.includes(url.hash)) {
        url.pathname = document.currentScript.dataset.detailsPath;
        location.replace(url.href);
    }
})();
