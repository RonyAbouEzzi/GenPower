(() => {
    function normalized(value) {
        return value.toLocaleLowerCase().normalize('NFD').replace(/\p{Diacritic}/gu, '');
    }

    function enhance(root) {
        const select = document.getElementById(root.dataset.searchSelectFor);
        const input = root.querySelector('[role="combobox"]');
        const toggle = root.querySelector('[data-search-toggle]');
        const popup = root.querySelector('[data-search-popup]');
        const list = root.querySelector('[role="listbox"]');
        const empty = root.querySelector('[data-search-empty]');
        const label = select.labels[0];
        const labelText = label.textContent.trim();
        const required = select.required;
        let active = -1;

        function close() {
            popup.hidden = true;
            input.setAttribute('aria-expanded', 'false');
            toggle.setAttribute('aria-label', 'Show options');
            input.removeAttribute('aria-activedescendant');
            active = -1;
        }

        function render(query) {
            active = -1;
            input.removeAttribute('aria-activedescendant');
            list.replaceChildren();
            const terms = normalized(query.trim()).split(/\s+/).filter(Boolean);
            for (const option of select.options) {
                if (!option.value || option.disabled) continue;
                const text = normalized(option.text);
                if (!terms.every(term => text.includes(term))) continue;
                const item = document.createElement('li');
                item.id = `${list.id}-${list.children.length}`;
                item.dataset.value = option.value;
                item.setAttribute('role', 'option');
                item.setAttribute('aria-selected', String(option.selected));
                const title = document.createElement('strong');
                title.textContent = option.dataset.resident ?? option.text;
                item.append(title);
                if (option.dataset.meter) {
                    const detail = document.createElement('span');
                    detail.textContent = option.dataset.meter;
                    item.append(detail);
                }
                list.append(item);
            }
            empty.hidden = list.children.length !== 0;
            empty.textContent = terms.length ? 'No matching results.' : 'No options are available.';
            list.scrollTop = 0;
        }

        function open() {
            if (input.matches(':disabled') || !popup.hidden) return;
            render(select.value ? '' : input.value);
            popup.hidden = false;
            input.setAttribute('aria-expanded', 'true');
            toggle.setAttribute('aria-label', 'Hide options');
        }

        function reflectSelection() {
            input.value = select.value ? select.selectedOptions[0].text : '';
            input.setCustomValidity('');
        }

        function setValue(value) {
            select.value = value;
            reflectSelection();
            select.dispatchEvent(new Event('change', { bubbles: true }));
        }

        function choose(item) {
            setValue(item.dataset.value);
            close();
        }

        root.searchSelect = {
            setValue,
            enable(enabled) {
                close();
                input.disabled = toggle.disabled = !enabled;
            },
            focus() { input.focus(); open(); }
        };
        select.required = false;
        input.setAttribute('aria-required', String(required));
        list.setAttribute('aria-label', labelText);
        label.htmlFor = input.id;
        root.hidden = false;
        select.hidden = true;
        reflectSelection();

        input.addEventListener('focus', open);
        input.addEventListener('click', open);
        input.addEventListener('input', () => {
            if (select.value) {
                select.value = '';
                select.dispatchEvent(new Event('change', { bubbles: true }));
            }
            input.setCustomValidity('');
            if (popup.hidden) open();
            else render(input.value);
        });
        toggle.addEventListener('click', () => {
            const wasOpen = !popup.hidden;
            input.focus();
            if (wasOpen) close();
            else open();
        });
        list.addEventListener('mousedown', event => event.preventDefault());
        list.addEventListener('click', event => {
            const item = event.target.closest('[role="option"]');
            if (item) choose(item);
        });
        input.addEventListener('keydown', event => {
            if (event.key === 'Escape' || event.key === 'Tab') {
                if (!popup.hidden && event.key === 'Escape') event.preventDefault();
                close();
            } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
                event.preventDefault();
                open();
                const last = list.children.length - 1;
                if (last < 0) return;
                list.children[active]?.classList.remove('is-active');
                active = event.key === 'ArrowDown' ? Math.min(active + 1, last) : active < 0 ? last : Math.max(active - 1, 0);
                const item = list.children[active];
                item.classList.add('is-active');
                input.setAttribute('aria-activedescendant', item.id);
                item.scrollIntoView({ block: 'nearest' });
            } else if (event.key === 'Enter' && !popup.hidden) {
                event.preventDefault();
                if (active >= 0) choose(list.children[active]);
            }
        });
        document.addEventListener('pointerdown', event => {
            if (!root.contains(event.target)) close();
        });
        if (required) select.form.addEventListener('submit', event => {
            if (select.matches(':disabled') || select.value || input.matches(':disabled')) return;
            event.preventDefault();
            input.setCustomValidity(`Choose ${labelText.toLocaleLowerCase()} from the list.`);
            input.reportValidity();
            open();
        });
    }

    document.querySelectorAll('[data-search-select-for]').forEach(enhance);
})();
