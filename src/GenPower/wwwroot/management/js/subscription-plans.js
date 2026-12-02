(() => {
    const generator = document.querySelector('[data-subscription-generator]');
    const plan = document.querySelector('[data-subscription-plan]');
    const [placeholder, ...options] = plan.options;

    function filterPlans() {
        const selected = plan.value;
        const available = options.filter(option => option.dataset.generatorId === generator.value);
        placeholder.textContent = !generator.value ? 'Choose a generator first' : available.length ? 'Select plan' : 'No active plans for this generator';
        plan.replaceChildren(placeholder, ...available);
        plan.value = available.some(option => option.value === selected) ? selected : '';
    }

    generator.addEventListener('change', filterPlans);
    filterPlans();
})();
