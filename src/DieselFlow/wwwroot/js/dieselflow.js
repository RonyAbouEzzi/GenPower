(() => {
    "use strict";

    const menu = document.getElementById("menu-toggle");
    const sidebar = document.getElementById("sidebar");
    const drawerClose = document.getElementById("menu-close");
    const mobileNavigation = window.matchMedia("(max-width: 800px)");
    const toast = document.getElementById("toast");

    if (menu && sidebar && drawerClose) {
        const main = document.querySelector(".main-wrap");
        const skip = document.querySelector(".skip-link");
        const setNavigation = (requested, restoreFocus = false) => {
            const open = requested && mobileNavigation.matches;
            document.body.classList.toggle("nav-open", open);
            menu.setAttribute("aria-expanded", String(open));
            sidebar.inert = mobileNavigation.matches && !open;
            main.inert = open;
            skip.inert = open;
            toast.inert = open;
            if (open) {
                sidebar.setAttribute("role", "dialog");
                sidebar.setAttribute("aria-modal", "true");
                sidebar.setAttribute("aria-label", "Navigation");
                drawerClose.focus();
            } else {
                sidebar.removeAttribute("role");
                sidebar.removeAttribute("aria-modal");
                sidebar.removeAttribute("aria-label");
                if (restoreFocus) menu.focus();
            }
        };

        menu.addEventListener("click", () => setNavigation(true));
        drawerClose.addEventListener("click", () => setNavigation(false, true));
        document.getElementById("shade")?.addEventListener("click", () => setNavigation(false, true));
        document.addEventListener("keydown", event => {
            if (event.key === "Escape" && document.body.classList.contains("nav-open")) {
                setNavigation(false, true);
            }
        });
        mobileNavigation.addEventListener("change", () => setNavigation(false));
        setNavigation(false);
    }

    const account = document.querySelector(".workspace-account");
    if (account) {
        document.addEventListener("click", event => {
            if (account.open && !account.contains(event.target)) account.open = false;
        });
        account.addEventListener("keydown", event => {
            if (event.key !== "Escape" || !account.open) return;
            account.open = false;
            account.querySelector("summary").focus();
        });
    }

    const period = document.querySelector("[data-period-form]");
    if (period) {
        period.querySelector("button").hidden = true;
        period.elements.namedItem("days").addEventListener("change", () => period.requestSubmit());
    }

    document.querySelectorAll("[data-password-toggle]").forEach(button => {
        const input = document.getElementById(button.dataset.passwordToggle);
        if (!input) return;
        const show = button.getAttribute("aria-label");
        const hide = show.replace("Show", "Hide");
        button.hidden = false;
        button.addEventListener("click", () => {
            const reveal = input.type === "password";
            input.type = reveal ? "text" : "password";
            button.setAttribute("aria-label", reveal ? hide : show);
        });
    });

    const pageSearch = document.getElementById("page-search");
    const searchableRows = [...document.querySelectorAll("[data-page-search-row]")];
    if (pageSearch && searchableRows.length > 0) {
        const empty = document.querySelector("[data-page-search-empty]");
        pageSearch.closest("label").hidden = false;
        pageSearch.addEventListener("input", () => {
            const query = pageSearch.value.trim().toLocaleLowerCase();
            let visible = 0;
            for (const row of searchableRows) {
                row.hidden = !row.textContent.replace(/\s+/g, " ").toLocaleLowerCase().includes(query);
                if (!row.hidden) visible++;
            }
            if (empty) empty.hidden = visible > 0;
        });
    }

    const asLitres = value => value.toLocaleString("en", { maximumFractionDigits: 3 }) + " L";
    const quantity = document.querySelector("[data-order-quantity]");
    const total = document.querySelector("[data-order-total]");
    if (quantity && total) {
        const renderEstimate = () => {
            const litres = quantity.valueAsNumber;
            if (!quantity.validity.valid || !Number.isFinite(litres)) {
                total.textContent = "—";
                return;
            }
            const cost = litres * Number(total.dataset.price) + Number(total.dataset.fee);
            total.textContent = cost.toLocaleString("en", { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + " USD";
        };
        quantity.addEventListener("input", renderEstimate);
        renderEstimate();
    }

    const customer = document.querySelector("[data-customer-url]");
    customer?.addEventListener("change", () => {
        const url = new URL(customer.dataset.customerUrl, window.location.origin);
        if (customer.value) url.searchParams.set("customerId", customer.value);
        window.location.assign(url);
    });

    const approval = document.querySelector("[data-availability-form]");
    const stockPreview = document.querySelector("[data-stock-preview]");
    if (approval && stockPreview) {
        const tank = approval.elements.namedItem("tankId");
        const approvedLitres = approval.elements.namedItem("quantity");
        const placeholder = document.querySelector("[data-preview-empty]");
        const warning = approval.querySelector("[data-stock-warning]");
        const stockCard = stockPreview.closest(".stock-preview");
        const mobileStock = approval.querySelector("[data-mobile-stock]");
        const desktopStock = document.querySelector("[data-desktop-stock]");
        const stackedLayout = window.matchMedia("(max-width: 980px)");
        const positionStock = () => {
            if (stackedLayout.matches) mobileStock.append(stockCard);
            else desktopStock.prepend(stockCard);
        };
        stackedLayout.addEventListener("change", positionStock);
        positionStock();

        const renderStock = () => {
            const selected = tank.selectedOptions[0];
            const hasTank = Boolean(selected?.value);
            stockPreview.hidden = !hasTank;
            placeholder.hidden = hasTank;
            warning.hidden = true;
            if (!hasTank) return;

            const litres = approvedLitres.valueAsNumber;
            const available = Number(selected.dataset.available);
            const validQuantity = approvedLitres.validity.valid && Number.isFinite(litres);
            const canReserve = validQuantity && litres <= available;
            const reservation = canReserve ? litres : 0;

            stockPreview.querySelector("[data-preview-tank]").textContent = selected.dataset.name;
            stockPreview.querySelector("[data-preview-label]").textContent = canReserve ? "After this approval" : "Current tank levels";
            stockPreview.querySelector("[data-preview-physical]").textContent = asLitres(Number(selected.dataset.physical));
            stockPreview.querySelector("[data-preview-reserved]").textContent = asLitres(Number(selected.dataset.reserved) + reservation);
            stockPreview.querySelector("[data-preview-available]").textContent = asLitres(available - reservation);

            if (validQuantity && !canReserve) {
                warning.textContent = "Only " + asLitres(available) + " is available. Lower the quantity or choose another tank.";
                warning.hidden = false;
            }
        };
        tank.addEventListener("change", renderStock);
        approvedLitres.addEventListener("input", renderStock);
        renderStock();
    }

    const deliveryUpdate = document.querySelector("[data-delivery-update]");
    if (deliveryUpdate) {
        const status = deliveryUpdate.elements.namedItem("status");
        const delivered = deliveryUpdate.elements.namedItem("delivered");
        const notes = deliveryUpdate.elements.namedItem("notes");
        const deliveredField = deliveryUpdate.querySelector("[data-delivered-field]");
        const preview = deliveryUpdate.querySelector("[data-load-preview]");
        const notesLabel = deliveryUpdate.querySelector("[data-delivery-label]");
        const save = deliveryUpdate.querySelector("button[type='submit']");
        const actions = {
            "In Transit": "Start delivery",
            Arrived: "Mark arrived",
            Delivered: "Confirm delivered",
            Failed: "Report failed delivery"
        };
        const renderProgress = () => {
            const completing = status.value === "Delivered";
            const failed = status.value === "Failed";
            deliveredField.hidden = !completing;
            delivered.disabled = !completing;
            delivered.required = completing;
            delivered.min = completing ? "0.001" : "0";
            notes.required = failed;
            notesLabel.textContent = failed ? "Failure reason" : "Notes (optional)";
            save.textContent = actions[status.value] || "Save delivery update";
            const valid = completing && delivered.validity.valid && Number.isFinite(delivered.valueAsNumber);
            preview.hidden = !valid;
            if (valid) {
                const remaining = Number(delivered.max) - delivered.valueAsNumber;
                preview.textContent = remaining > 0
                    ? asLitres(remaining) + " will remain on the truck for warehouse return."
                    : "The full load will be recorded as delivered.";
            }
        };
        status.addEventListener("change", renderProgress);
        delivered.addEventListener("input", renderProgress);
        renderProgress();
    }

    const payment = document.querySelector("[data-payment-form]");
    if (payment) {
        const method = payment.elements.namedItem("method");
        const simulatedOutcome = payment.querySelector("[data-simulated-outcome]");
        const renderPayment = () => { simulatedOutcome.hidden = method.value === "Cash"; };
        method.addEventListener("change", renderPayment);
        renderPayment();
    }

    document.querySelectorAll("form[method='post']").forEach(form => {
        form.addEventListener("submit", event => {
            if (form.dataset.confirm && !window.confirm(form.dataset.confirm)) {
                event.preventDefault();
                return;
            }
            if (!form.checkValidity() || (window.jQuery && window.jQuery(form).data("validator") && !window.jQuery(form).valid())) return;
            window.setTimeout(() => {
                if (event.defaultPrevented) return;
                form.querySelectorAll("button[type='submit']:enabled").forEach(button => {
                    button.disabled = true;
                    button.setAttribute("aria-busy", "true");
                    button.dataset.submitting = "";
                });
            }, 0);
        });
    });

    window.addEventListener("pageshow", event => {
        if (!event.persisted) return;
        document.querySelectorAll("[data-submitting]").forEach(button => {
            button.disabled = false;
            button.removeAttribute("aria-busy");
            delete button.dataset.submitting;
        });
    });

    document.addEventListener("DOMContentLoaded", () => {
        if (!window.Chart) return;
        document.querySelectorAll("canvas[data-chart]").forEach(canvas => {
            const data = JSON.parse(canvas.dataset.chart);
            new window.Chart(canvas, {
                type: "bar",
                data: {
                    labels: data.labels,
                    datasets: [{
                        label: data.label,
                        data: data.values,
                        backgroundColor: "#263956",
                        borderRadius: 5,
                        maxBarThickness: 36
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    animation: !window.matchMedia("(prefers-reduced-motion: reduce)").matches,
                    font: { family: "Inter, sans-serif" },
                    plugins: {
                        legend: { display: false },
                        tooltip: {
                            callbacks: {
                                label: context => context.formattedValue + " " + data.unit
                            }
                        }
                    },
                    scales: {
                        y: {
                            beginAtZero: true,
                            grid: { color: "#e9edf4" },
                            ticks: { color: "#53627a", maxTicksLimit: 6 }
                        },
                        x: { grid: { display: false }, ticks: { color: "#53627a" } }
                    }
                }
            });
        });
    });

    const indicator = document.getElementById("live-status");
    const notifications = document.querySelector(".notification-link");
    if (window.signalR && indicator && notifications) {
        const label = document.getElementById("live-label");
        const setStatus = (text, connected = false) => {
            indicator.classList.toggle("connected", connected);
            label.textContent = text;
        };

        const connection = new window.signalR.HubConnectionBuilder()
            .withUrl("/hubs/updates")
            .withAutomaticReconnect()
            .build();
        let toastTimer;
        connection.on("notification", notification => {
            notifications.classList.add("has-updates");
            const title = document.createElement("strong");
            title.textContent = notification.title;
            const body = document.createElement("div");
            body.textContent = notification.body;
            const link = document.createElement("a");
            link.href = notifications.href;
            link.textContent = "View notifications";
            window.clearTimeout(toastTimer);
            toast.hidden = false;
            toast.replaceChildren(title, body, link);
            toastTimer = window.setTimeout(() => { toast.hidden = true; }, 10000);
        });
        connection.onreconnecting(() => setStatus("Reconnecting"));
        connection.onreconnected(() => setStatus("Live", true));
        connection.onclose(() => setStatus("Updates paused"));
        connection.start().then(() => setStatus("Live", true)).catch(() => setStatus("Updates paused"));
    }
})();
