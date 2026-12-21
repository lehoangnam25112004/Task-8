(() => {
    const rows = document.getElementById("fileRows");
    const template = document.getElementById("fileRowTemplate");
    let nextIndex = Number(rows.dataset.nextIndex);

    const initializePicker = row => {
        const file = row.querySelector('input[type="file"]');
        const picker = row.querySelector("[data-file-picker]");
        const button = row.querySelector("[data-file-button]");
        const status = row.querySelector("[data-file-status]");
        const error = row.querySelector("[data-file-error]");
        button.addEventListener("click", () => file.click());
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
            if (file.classList.contains("input-validation-error") && window.jQuery?.validator)
                window.jQuery(file).valid();
        });
        file.addEventListener("invalid", event => {
            event.preventDefault();
            error.hidden = false;
            file.setAttribute("aria-invalid", "true");
            button.focus();
        });
        file.addEventListener("focus", () => {
            if (file.classList.contains("input-validation-error")) button.focus();
        });
        file.classList.add("visually-hidden");
        picker.hidden = false;
        picker.classList.add("d-flex");
    };
    rows.querySelectorAll(".document-file-row").forEach(initializePicker);

    document.getElementById("addFileRow").addEventListener("click", () => {
        const html = template.innerHTML.replace(/__index__/g, String(nextIndex++));
        rows.insertAdjacentHTML("beforeend", html);
        initializePicker(rows.lastElementChild);
    });

    rows.addEventListener("click", event => {
        if (!event.target.classList.contains("remove-file-row")) return;
        const fileRows = rows.querySelectorAll(".document-file-row");
        if (fileRows.length <= 1) return;
        event.target.closest(".document-file-row").remove();
    });

    const toggleProjectField = () => {
        const systemWide = document.getElementById("isSystemWide");
        const projectField = document.getElementById("projectField");
        if (systemWide && projectField) {
            projectField.hidden = systemWide.checked;
            if (systemWide.checked) {
                document.getElementById("projectId").value = "";
                document.getElementById("contractId").value = "";
                document.getElementById("amendmentId").value = "";
            }
        }
    };
    const systemWide = document.getElementById("isSystemWide");
    if (systemWide) {
        systemWide.addEventListener("change", toggleProjectField);
        toggleProjectField();
    }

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
})();
