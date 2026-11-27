(() => {
    const normalize = value => value.normalize("NFC").toLocaleLowerCase("vi").trim();

    document.querySelectorAll("[data-material-search]").forEach(container => {
        const input = container.querySelector("input");
        const clear = container.querySelector("[data-clear-search]");
        const count = container.querySelector("[data-search-count]");
        const tableBody = document.getElementById(input.getAttribute("aria-controls"));
        const rows = Array.from(tableBody.querySelectorAll("[data-search-row]"));
        const emptyRow = tableBody.querySelector("[data-empty-row]");
        const searchable = rows.map(row => ({
            row,
            text: normalize(Array.from(row.querySelectorAll("[data-search-cell]"))
                .map(cell => `${cell.textContent} ${cell.dataset.searchExtra || ""}`).join(" "))
        }));

        function filter() {
            const query = normalize(input.value);
            let visible = 0;
            searchable.forEach(item => {
                const matches = item.text.includes(query);
                item.row.hidden = !matches;
                if (matches) visible++;
            });
            emptyRow.hidden = visible > 0;
            count.textContent = `${visible} / ${rows.length} dòng`;
        }

        input.addEventListener("input", filter);
        clear.addEventListener("click", () => {
            input.value = "";
            filter();
            input.focus();
        });
        filter();
    });

    const auditModal = document.getElementById("material-audit-modal");
    if (auditModal) {
        auditModal.addEventListener("show.bs.modal", event => {
            const cell = event.relatedTarget.closest("[data-audit-raw]");
            auditModal.querySelector(".material-audit-raw").textContent = cell.dataset.auditRaw;
        });
    }
})();
