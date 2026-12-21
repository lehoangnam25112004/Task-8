(() => {
    const select = document.getElementById("AssigneeIds");
    const dropdown = document.getElementById("assigneeDropdown");
    const options = document.getElementById("assigneeOptions");
    const summary = document.getElementById("assigneeSummary");
    const label = document.getElementById("assigneeLabel");

    if (!select || !dropdown || !options || !summary || !label) return;

    const updateSummary = () => {
        const names = Array.from(select.selectedOptions, option => option.dataset.displayName || option.textContent.trim());
        const text = names.join(", ");
        summary.textContent = text || "Chọn người phụ trách";
        const toggle = dropdown.querySelector("button");
        if (text) toggle.title = text;
        else toggle.removeAttribute("title");
    };

    for (const [index, option] of Array.from(select.options).entries()) {
        const row = document.createElement("div");
        row.className = "form-check";
        const checkbox = document.createElement("input");
        checkbox.type = "checkbox";
        checkbox.className = "form-check-input";
        checkbox.id = `assignee-option-${index}`;
        checkbox.checked = option.selected;
        checkbox.disabled = option.disabled;
        checkbox.addEventListener("change", () => {
            option.selected = checkbox.checked;
            select.dispatchEvent(new Event("change", { bubbles: true }));
        });
        const optionLabel = document.createElement("label");
        optionLabel.className = "form-check-label";
        optionLabel.htmlFor = checkbox.id;
        optionLabel.textContent = option.textContent;
        row.append(checkbox, optionLabel);
        options.append(row);
    }

    select.addEventListener("change", () => {
        Array.from(options.querySelectorAll("input")).forEach((checkbox, index) => {
            checkbox.checked = select.options[index].selected;
        });
        updateSummary();
    });
    updateSummary();
    select.hidden = true;
    label.htmlFor = "";
    dropdown.hidden = false;
})();
