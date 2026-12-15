(() => {
    const auditModal = document.getElementById("material-audit-modal");
    if (auditModal) {
        auditModal.addEventListener("show.bs.modal", event => {
            const cell = event.relatedTarget.closest("[data-audit-raw]");
            auditModal.querySelector(".material-audit-raw").textContent = cell.dataset.auditRaw;
        });
    }
})();
