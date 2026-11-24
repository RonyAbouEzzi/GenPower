/* Shared presentation behavior. All business actions remain MVC form submissions. */
(() => {
    const charts = new Map();
    let statusFilter = 'all';
    const root = document.documentElement;
    const themeButtons = () => document.querySelectorAll('[data-set-theme]');
    const mobileNavigation = window.matchMedia('(max-width: 760px)');
    function syncNavigation() {
        const open = mobileNavigation.matches && document.body.classList.contains('nav-open');
        if (!mobileNavigation.matches) document.body.classList.remove('nav-open');
        document.querySelector('.sidebar')?.toggleAttribute('inert', mobileNavigation.matches && !open);
        document.querySelector('.menu-toggle')?.setAttribute('aria-expanded', String(open));
    }
    mobileNavigation.addEventListener('change', syncNavigation);

    function reflectTheme() {
        const theme = root.dataset.theme;
        themeButtons().forEach(button => button.setAttribute('aria-pressed', String(button.dataset.setTheme === theme)));
        document.querySelector('meta[name="theme-color"]')?.setAttribute('content', theme === 'dark' ? '#071419' : '#F5F9F6');
    }

    function drawCharts() {
        charts.forEach(chart => chart.destroy());
        charts.clear();
        if (!window.Chart) return;
        const css = getComputedStyle(root);
        const color = name => css.getPropertyValue(name).trim();
        const dark = root.dataset.theme === 'dark';
        const primary = dark ? '#C7FF30' : '#087F70';
        const secondary = color('--secondary');
        Chart.defaults.font.family = '"Segoe UI", Arial, sans-serif';
        Chart.defaults.font.size = 10;
        Chart.defaults.color = color('--muted');
        Chart.defaults.borderColor = color('--line');

        document.querySelectorAll('canvas[data-chart], #billing-chart').forEach(canvas => {
            let type = canvas.dataset.chart || 'bar';
            let labels, series;
            if (canvas.id === 'billing-chart') {
                const rows = JSON.parse(canvas.dataset.rows);
                labels = rows.map(row => row.Generator);
                series = [{ label: 'Billed', values: rows.map(row => row.Billed) }, { label: 'Collected', values: rows.map(row => row.Collected) }];
            } else {
                labels = JSON.parse(canvas.dataset.labels);
                series = JSON.parse(canvas.dataset.series);
            }
            const doughnut = type === 'doughnut';
            const datasets = series.map((item, index) => {
                const stroke = index === 0 ? primary : secondary;
                if (doughnut) return { label: item.label, data: item.values, backgroundColor: [primary, secondary, '#C7F53C'], borderWidth: 0, hoverOffset: 4 };
                if (type === 'line') {
                    const gradient = canvas.getContext('2d').createLinearGradient(0, 0, 0, 250);
                    gradient.addColorStop(0, dark ? '#20DDB044' : '#0CB69A44');
                    gradient.addColorStop(1, dark ? '#20DDB000' : '#0CB69A00');
                    return { label: item.label, data: item.values, borderColor: stroke, backgroundColor: gradient, fill: true, tension: .35, borderWidth: 2.5, pointRadius: item.values.length === 1 ? 5 : 2.5, pointHoverRadius: 5, pointBackgroundColor: stroke, pointBorderColor: color('--surface'), pointBorderWidth: 2 };
                }
                return { label: item.label, data: item.values, backgroundColor: stroke, borderRadius: 5, maxBarThickness: 38 };
            });
            const suffix = canvas.dataset.unit ? ' ' + canvas.dataset.unit : '';
            const options = {
                responsive: true, maintainAspectRatio: false, animation: false,
                interaction: { intersect: false, mode: 'index' },
                plugins: {
                    legend: { display: !doughnut && datasets.length > 1, position: 'bottom', labels: { usePointStyle: true, pointStyle: 'circle', boxWidth: 6, padding: 15 } },
                    tooltip: { backgroundColor: dark ? '#C7FF30' : '#087F70', titleColor: dark ? '#132A2A' : '#FFFFFF', bodyColor: dark ? '#132A2A' : '#FFFFFF', padding: 10, cornerRadius: 8, displayColors: false, callbacks: { label: item => `${item.dataset.label}: ${Number(doughnut ? item.parsed : item.parsed.y).toLocaleString(undefined, { maximumFractionDigits: 3 })}${suffix}` } }
                }
            };
            if (doughnut) options.cutout = '74%';
            else options.scales = {
                y: { beginAtZero: true, border: { display: false }, grid: { color: color('--line'), drawTicks: false }, ticks: { padding: 8, maxTicksLimit: 6 } },
                x: { border: { display: false }, grid: { display: false }, ticks: { maxRotation: 0, maxTicksLimit: 6, padding: 8 } }
            };
            charts.set(canvas, new Chart(canvas, { type, data: { labels, datasets }, options }));
        });
    }

    function filterRecords() {
        if (document.querySelector('[data-list-search]')) return;
        const query = (document.querySelector('#page-search')?.value || '').trim().toLocaleLowerCase();
        let visible = 0, total = 0;
        document.querySelectorAll('#live-region tbody tr, #live-region .request-card').forEach(row => {
            total++;
            const matchesText = !query || row.textContent.toLocaleLowerCase().includes(query);
            const matchesStatus = statusFilter === 'all' || !row.dataset.status || row.dataset.status === statusFilter;
            row.hidden = !(matchesText && matchesStatus);
            if (!row.hidden) visible++;
        });
        const notice = document.querySelector('#search-status');
        if (notice) {
            notice.hidden = !query && statusFilter === 'all';
            notice.textContent = total ? `${visible} of ${total} records match your filters.` : 'There are no records to search on this page.';
        }
        document.querySelectorAll('[data-status-filter]').forEach(button => button.setAttribute('aria-pressed', String(button.dataset.statusFilter === statusFilter)));
    }

    function refresh() {
        drawCharts();
        // A refreshed page retains the visible search and status selection.
        if (!document.querySelector(`[data-status-filter="${statusFilter}"]`)) statusFilter = 'all';
        filterRecords();
        setupReadingPreview();
        setupCoverageSelection();
    }

    function setupCoverageSelection() {
        const coverage = document.querySelector('[data-coverage-options]');
        const owner = document.querySelector('[data-generator-owner]');
        if (!coverage || !owner) return;
        const update = () => {
            let count = 0;
            coverage.querySelectorAll('[data-coverage-option]').forEach(option => {
                const available = !!owner.value && option.dataset.areaOwner === owner.value;
                option.hidden = !available;
                const checkbox = option.querySelector('input[type="checkbox"]');
                checkbox.disabled = !available;
                if (!available) checkbox.checked = false;
                if (available) count++;
            });
            const hint = coverage.querySelector('[data-no-owner-areas]');
            if (hint) hint.hidden = count > 0;
        };
        if (!owner.dataset.coverageInitialized) {
            owner.dataset.coverageInitialized = 'true';
            owner.addEventListener('change', update);
        }
        update();
    }

    function setupReadingPreview() {
        const input = document.querySelector('[data-new-reading]');
        if (!input || input.dataset.previewInitialized) return;
        input.dataset.previewInitialized = 'true';
        const selector = document.querySelector('[data-manual-meter-selector]');
        const previousPanel = document.querySelector('[data-manual-previous]');
        const oldOutput = document.querySelector('[data-previous-reading]');
        const usageOutput = document.querySelector('[data-reading-usage]');
        const update = () => {
            const raw = selector ? selector.selectedOptions[0]?.dataset.previous : input.dataset.previous;
            const previous = raw === undefined || raw === '' ? NaN : Number(raw);
            const next = input.value === '' ? NaN : Number(input.value);
            if (previousPanel) previousPanel.hidden = !Number.isFinite(previous);
            if (oldOutput) oldOutput.textContent = Number.isFinite(previous) ? previous.toLocaleString(undefined, { maximumFractionDigits: 3 }) : '—';
            if (usageOutput) usageOutput.textContent = Number.isFinite(previous) && Number.isFinite(next) && next >= previous
                ? (next - previous).toLocaleString(undefined, { maximumFractionDigits: 3 }) : '—';
        };
        selector?.addEventListener('change', update);
        input.addEventListener('input', update);
        update();
    }

    document.addEventListener('click', event => {
        const themeButton = event.target.closest('[data-set-theme]');
        if (themeButton) {
            const theme = themeButton.dataset.setTheme;
            root.dataset.theme = theme;
            root.style.colorScheme = theme;
            try { localStorage.setItem('genpower-theme', theme); } catch { }
            reflectTheme();
            drawCharts();
        }
        const filter = event.target.closest('[data-status-filter]');
        if (filter) { statusFilter = filter.dataset.statusFilter; filterRecords(); }
        const toggle = document.querySelector('.menu-toggle');
        if (event.target.closest('.menu-toggle')) {
            const open = document.body.classList.toggle('nav-open');
            toggle?.setAttribute('aria-expanded', String(open));
            syncNavigation();
            if (open) document.querySelector('.sidebar nav a')?.focus();
        } else if (!event.target.closest('.sidebar')) {
            document.body.classList.remove('nav-open');
            toggle?.setAttribute('aria-expanded', 'false');
            syncNavigation();
        }
        const menu = document.querySelector('.account-menu');
        if (menu && !event.target.closest('.account-menu')) menu.open = false;
    });
    document.querySelector('#page-search')?.addEventListener('input', filterRecords);
    document.addEventListener('keydown', event => {
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
            const search = document.querySelector('#page-search');
            if (search) { event.preventDefault(); search.focus(); }
        }
        if (event.key === 'Escape') {
            const wasOpen = document.body.classList.contains('nav-open');
            document.body.classList.remove('nav-open');
            document.querySelector('.menu-toggle')?.setAttribute('aria-expanded', 'false');
            syncNavigation();
            if (wasOpen) document.querySelector('.menu-toggle')?.focus();
            const menu = document.querySelector('.account-menu');
            if (menu?.open) { menu.open = false; menu.querySelector('summary').focus(); }
        }
    });
    // Photo previews stay in the browser until the user submits the reading form.
    const upload = document.querySelector('input[type="file"][name="Photo"]');
    if (upload) {
        let previewUrl;
        upload.addEventListener('change', () => {
            const preview = document.querySelector('[data-upload-preview]');
            if (!preview) return;
            if (previewUrl) URL.revokeObjectURL(previewUrl);
            const file = upload.files[0];
            preview.hidden = !file || !['image/png', 'image/jpeg'].includes(file.type);
            if (!preview.hidden) { previewUrl = URL.createObjectURL(file); preview.src = previewUrl; }
        });
    }
    function reflectRequestDecision(form) {
        const approve = form.querySelector('[name="Outcome"]').value === 'Approved';
        form.querySelectorAll('[data-approval-fields]').forEach(section => { section.hidden = !approve; });
        form.querySelectorAll('[data-required-for-approval]').forEach(input => { input.required = approve; });
    }
    document.addEventListener('change', event => {
        const form = event.target.closest('form[data-request-review]');
        if (form && event.target.name === 'Outcome') reflectRequestDecision(form);
    });
    document.querySelectorAll('form[data-request-review]').forEach(reflectRequestDecision);
    document.addEventListener('submit', event => {
        const form = event.target.closest('form[data-invoice-generation]');
        const filters = document.querySelector('form[data-invoice-filter]');
        if (form && filters) {
            for (const name of ['Period', 'BillingType', 'CustomerId']) {
                form.elements[name].value = filters.elements[name].value;
            }
        }
    });
    reflectTheme();
    syncNavigation();
    setupCoverageSelection();
    window.GenPowerUI = { refresh };
})();
