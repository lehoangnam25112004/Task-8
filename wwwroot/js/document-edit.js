(() => {
    const contract = document.getElementById("contractId");
    const amendment = document.getElementById("amendmentId");
    const filterAmendments = () => {
        for (const option of amendment.options) {
            if (!option.dataset.contractId) continue;
            option.hidden = option.dataset.contractId !== contract.value;
            if (option.hidden && option.selected) amendment.value = "";
        }
    };
    contract.addEventListener("change", filterAmendments);
    filterAmendments();

    const tabs = Array.from(document.querySelectorAll("#document-edit-tabs [data-bs-toggle='tab']"));
    const showHash = () => {
        const selected = tabs.find(tab => tab.dataset.bsTarget === location.hash) || tabs[0];
        bootstrap.Tab.getOrCreateInstance(selected).show();
    };
    tabs.forEach(tab => tab.addEventListener("shown.bs.tab", () => {
        const hash = tab.dataset.bsTarget;
        history.replaceState(history.state, "", location.pathname + location.search + hash);
    }));
    window.addEventListener("hashchange", showHash);
    showHash();

    const file = document.getElementById("file");
    const picker = document.getElementById("document-file-picker");
    const fileButton = document.getElementById("document-file-button");
    const status = document.getElementById("document-file-status");
    const error = document.getElementById("document-file-error");
    fileButton.addEventListener("click", () => file.click());
    file.addEventListener("change", () => {
        const names = Array.from(file.files, item => item.name);
        status.textContent = names.length > 1
            ? `${names[0]} (+${names.length - 1} tệp)`
            : names[0] || "Chưa chọn tệp";
        status.classList.toggle("text-muted", names.length === 0);
        if (names.length) status.title = names.join(", ");
        else status.removeAttribute("title");
        error.hidden = true;
        file.removeAttribute("aria-invalid");
    });
    file.addEventListener("invalid", event => {
        event.preventDefault();
        error.hidden = false;
        file.setAttribute("aria-invalid", "true");
        fileButton.focus();
    });
    file.classList.add("visually-hidden");
    picker.hidden = false;
    picker.classList.add("d-flex");
})();
