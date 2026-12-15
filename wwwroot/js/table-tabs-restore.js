(() => {
    const hash = location.hash;
    if (!/^#(?:material-(?:catalog-tab|groups-tab|requests-tab|history-tab|history-transactions|history-audit|catalog|requests)|equipment-(?:list|assignments))$/.test(hash)) return;
    window.initialTableTabHash = hash;
    history.replaceState(history.state, '', location.pathname + location.search);
})();
