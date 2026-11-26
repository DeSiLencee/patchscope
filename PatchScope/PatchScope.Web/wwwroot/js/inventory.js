const selection = document.querySelector("[data-inventory-selection]");
if (selection) {
    const checkboxes = [...selection.querySelectorAll('input[name="SelectedIds"]')];
    const count = document.querySelector("[data-inventory-count]");
    const updateCount = () => { count.textContent = checkboxes.filter(box => box.checked).length; };
    selection.addEventListener("change", updateCount);
    selection.querySelector("[data-select-visible]")?.addEventListener("click", () => {
        const select = checkboxes.some(box => !box.checked);
        checkboxes.forEach(box => { box.checked = select; });
        updateCount();
    });
    updateCount();
}
