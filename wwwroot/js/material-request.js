(() => {
    const form = document.getElementById("material-request-form");
    if (!form) return;
    const lines = document.getElementById("material-lines");
    const project = form.querySelector("select[name='ProjectId']");
    const task = document.getElementById("TaskId");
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
    });
    lines.addEventListener("click", event => {
        const button = event.target.closest(".remove-material-line");
        if (!button) return;
        button.closest("tr").remove();
        reindex();
    });
    project.addEventListener("change", filterTasks);
    filterTasks();
})();
