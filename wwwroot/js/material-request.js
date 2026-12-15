(() => {
    const form = document.getElementById("material-request-form");
    if (!form) return;
    const lines = document.getElementById("material-lines");
    const project = form.querySelector("select[name='ProjectId']");
    const task = document.getElementById("TaskId");
    const searchForm = document.getElementById("material-lines-search-form");
    const searchBar = document.querySelector("#material-lines-search .table-search-bar");
    const search = searchBar.querySelector("input[type=search]");
    const pagination = document.querySelector("#material-lines-pagination .table-pagination");
    const empty = document.getElementById("material-lines-empty");
    const initialUrl = new URL(window.location.href);
    let page = Number.parseInt(initialUrl.searchParams.get("linePage"), 10) || 1;
    let keyword = search.value.trim();
    const pageSize = 20;
    let reset = searchBar.querySelector("a");
    if (!reset) {
        reset = document.createElement("a");
        reset.className = "btn btn-secondary table-search-reset";
        reset.textContent = "Xóa lọc";
        searchBar.querySelector(".table-search-actions").append(reset);
    }

    function renderLines() {
        const rows = [...lines.querySelectorAll("tr")];
        const term = keyword.normalize().toLocaleLowerCase("vi");
        const matching = rows.filter(row => {
            const selected = row.querySelector("select")?.selectedOptions[0]?.textContent || "";
            const quantity = row.querySelector("input[type=number]")?.value || "";
            return (selected + " " + quantity).normalize().toLocaleLowerCase("vi").includes(term);
        });
        const totalPages = Math.max(1, Math.ceil(matching.length / pageSize));
        page = Math.max(1, Math.min(page, totalPages));
        const visible = new Set(matching.slice((page - 1) * pageSize, page * pageSize));
        rows.forEach(row => { row.hidden = !visible.has(row); });
        empty.hidden = matching.length > 0;
        const first = matching.length ? (page - 1) * pageSize + 1 : 0;
        const last = Math.min(page * pageSize, matching.length);
        pagination.querySelector("span").textContent = `Hiển thị ${first}–${last} trên tổng ${matching.length} mục`;
        const url = new URL(window.location.href);
        if (keyword) url.searchParams.set("lineKeyword", keyword); else url.searchParams.delete("lineKeyword");
        if (page > 1) url.searchParams.set("linePage", page); else url.searchParams.delete("linePage");
        history.replaceState(null, "", url);
        reset.href = url.pathname + url.search + url.hash;
        reset.classList.toggle("d-none", !keyword);
        const list = pagination.querySelector(".pagination");
        list.replaceChildren();
        for (let index = 0; index <= totalPages + 1; index++) {
            const target = index === 0 ? page - 1 : index === totalPages + 1 ? page + 1 : index;
            const disabled = target < 1 || target > totalPages;
            const item = document.createElement("li");
            item.className = `page-item${disabled ? " disabled" : ""}${index === page ? " active" : ""}`;
            const link = document.createElement("a");
            link.className = "page-link";
            const targetUrl = new URL(url);
            targetUrl.searchParams.set("linePage", target);
            link.href = targetUrl.pathname + targetUrl.search + targetUrl.hash;
            link.textContent = index === 0 ? "« Trước" : index === totalPages + 1 ? "Sau »" : index.toString();
            if (disabled) link.setAttribute("aria-disabled", "true");
            if (index === page) link.setAttribute("aria-current", "page");
            link.addEventListener("click", event => {
                event.preventDefault();
                if (!disabled) { page = target; renderLines(); }
            });
            item.append(link);
            list.append(item);
        }
    }
    searchForm.addEventListener("submit", event => {
        event.preventDefault();
        keyword = search.value.trim();
        page = 1;
        renderLines();
    });
    reset.addEventListener("click", event => {
        event.preventDefault();
        search.value = "";
        keyword = "";
        page = 1;
        renderLines();
    });
    form.addEventListener("invalid", event => {
        const row = event.target.closest("tr");
        if (row && lines.contains(row)) row.hidden = false;
    }, true);
    const taskOptions = Array.from(task.options).slice(1).map(option => option.cloneNode(true));
    function filterTasks() {
        const selected = task.value;
        task.replaceChildren(new Option("-- Không chọn --", ""));
        for (const option of taskOptions) {
            if (option.dataset.projectId === project.value) task.append(option.cloneNode(true));
        }
        if (Array.from(task.options).some(option => option.value === selected)) task.value = selected;
    }
    function reindex() {
        lines.querySelectorAll("tr").forEach((row, index) => {
            row.querySelectorAll("[name], [id], [data-valmsg-for]").forEach(element => {
                for (const attr of ["name", "id", "data-valmsg-for", "value"]) {
                    if (element.hasAttribute(attr)) element.setAttribute(attr,
                        element.getAttribute(attr).replace(/Items\[\d+\]/g, `Items[${index}]`).replace(/Items_\d+__/g, `Items_${index}__`));
                }
            });
        });
        if (window.jQuery && window.jQuery.validator) {
            const target = window.jQuery(form);
            target.removeData("validator").removeData("unobtrusiveValidation");
            window.jQuery.validator.unobtrusive.parse(form);
        }
    }
    document.getElementById("add-material-line").addEventListener("click", () => {
        lines.insertAdjacentHTML("beforeend", document.getElementById("material-line-template").innerHTML
            .replaceAll("__index__", lines.querySelectorAll("tr").length));
        reindex();
        renderLines();
    });
    lines.addEventListener("click", event => {
        const button = event.target.closest(".remove-material-line");
        if (!button) return;
        button.closest("tr").remove();
        reindex();
        renderLines();
    });
    project.addEventListener("change", filterTasks);
    filterTasks();
    renderLines();
})();
