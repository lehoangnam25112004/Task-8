(() => {
    const normalize = value => value.normalize("NFC").toLocaleLowerCase("vi").trim();

    document.querySelectorAll("[data-equipment-search]").forEach(container => {
        const input = container.querySelector("input");
        const clear = container.querySelector("[data-clear-search]");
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
        }

        input.addEventListener("input", filter);
        clear.addEventListener("click", () => {
            input.value = "";
            filter();
            input.focus();
        });
        filter();
    });
})();
