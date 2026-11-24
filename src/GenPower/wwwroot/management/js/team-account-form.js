(() => {
    const role = document.querySelector('[data-team-role]');
    const business = document.querySelector('[data-team-business]');
    const owner = document.querySelector('[data-team-owner]');
    const name = document.querySelector('[data-team-name-label]');

    function showRoleFields() {
        const isManager = role.value === 'Manager';
        business.disabled = business.hidden = !isManager;
        owner.disabled = owner.hidden = !['Staff', 'Collector'].includes(role.value);
        name.textContent = isManager ? 'Manager name' : 'Full name';
    }

    role.addEventListener('change', showRoleFields);
    showRoleFields();
})();
