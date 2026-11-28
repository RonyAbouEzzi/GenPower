(() => {
    const dialog = document.getElementById("assistant-chat");
    if (!dialog || typeof dialog.showModal !== "function") return;

    const launchers = [...document.querySelectorAll("[data-assistant-open]")];
    const close = dialog.querySelector("[data-assistant-close]");
    const thread = dialog.querySelector("[data-assistant-thread]");
    const form = dialog.querySelector("[data-assistant-form]");
    const input = form?.elements.namedItem("question");
    const send = form?.querySelector("button[type=submit]");
    const examples = [...dialog.querySelectorAll("[data-assistant-example]")];
    let returnFocus;
    let pending = false;

    function open(button) {
        if (dialog.open) return;
        returnFocus = button;
        if (document.body.classList.contains("nav-open")) {
            document.getElementById("menu-close")?.click();
            returnFocus = document.getElementById("menu-toggle");
        }
        dialog.showModal();
        (input ?? close).focus();
        thread.scrollTop = thread.scrollHeight;
    }

    for (const launcher of launchers) {
        launcher.hidden = false;
        launcher.setAttribute("aria-haspopup", "dialog");
        launcher.setAttribute("aria-controls", dialog.id);
        launcher.addEventListener("click", event => {
            if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            open(launcher);
        });
    }

    close.addEventListener("click", () => dialog.close());
    dialog.addEventListener("close", () => returnFocus?.focus());
    dialog.addEventListener("click", event => {
        if (event.target === dialog) dialog.close();
    });

    if (dialog.dataset.openOnLoad === "true") {
        open(launchers.find(launcher => launcher.classList.contains("assistant-launcher")));
    }

    if (!form || !input || !send) return;

    function textElement(tag, text, className) {
        const element = document.createElement(tag);
        element.textContent = text;
        if (className) element.className = className;
        return element;
    }

    function message(author, text, fromUser = false) {
        const bubble = document.createElement("div");
        bubble.className = fromUser ? "assistant-message assistant-message-user" : "assistant-message";
        bubble.append(textElement("span", author, "assistant-message-author"), textElement("p", text));
        return bubble;
    }

    function recordLink(label, href) {
        if (typeof href !== "string" || !href.startsWith("/")) return textElement("span", label);
        const url = new URL(href, window.location.href);
        if (url.origin !== window.location.origin) return textElement("span", label);
        const link = textElement("a", label);
        link.href = url.href;
        return link;
    }

    function answerMessage(answer) {
        const bubble = message("DieselFlow", answer.summary);
        if (answer.records?.length) {
            const records = document.createElement("ul");
            const number = new Intl.NumberFormat(undefined, { maximumFractionDigits: 3 });
            for (const row of answer.records) {
                const item = document.createElement("li");
                item.append(recordLink(row.orderNumber, row.detailsUrl), ` · ${row.status} · ${number.format(row.litres)} L`);
                records.append(item);
            }
            bubble.append(records);
        }
        if (answer.note) bubble.append(textElement("p", answer.note, "assistant-message-note"));
        if (answer.sourceLabel && answer.sourceUrl) bubble.append(recordLink(answer.sourceLabel, answer.sourceUrl));
        if (answer.generatedBy) bubble.append(textElement("p", `AI reply via ${answer.generatedBy}`, "assistant-message-note"));
        return bubble;
    }

    async function ask(rawQuestion) {
        const question = rawQuestion.trim();
        if (pending || !question || question.length > input.maxLength) return;

        const request = new FormData(form);
        request.set("question", question);
        input.value = "";
        pending = true;
        send.disabled = true;
        for (const example of examples) example.disabled = true;

        const waiting = message("DieselFlow", "Checking…");
        thread.append(message("You", question, true), waiting);
        thread.scrollTop = thread.scrollHeight;

        try {
            const response = await fetch(form.action, { method: "POST", body: request, headers: { Accept: "application/json" } });
            if (response.redirected || response.status === 401 || response.status === 403) {
                throw new Error("Sign in as an admin or manager to continue.");
            }
            if (response.status === 429) throw new Error("Too many questions. Wait a moment and try again.");
            if (!response.ok) throw new Error("DieselFlow couldn’t answer this question. Try again shortly.");

            const result = await response.json();
            waiting.replaceWith(result.answer ? answerMessage(result.answer)
                : message("DieselFlow", result.error || "No answer came back. Try again shortly."));
        } catch (error) {
            waiting.replaceWith(message("DieselFlow", error instanceof SyntaxError
                ? "DieselFlow returned an unexpected response. Try refreshing the page." : error.message));
        } finally {
            pending = false;
            send.disabled = false;
            for (const example of examples) example.disabled = false;
            thread.scrollTop = thread.scrollHeight;
        }
    }

    form.addEventListener("submit", event => {
        event.preventDefault();
        void ask(input.value);
    });
    for (const example of examples) {
        example.addEventListener("click", () => {
            input.focus();
            void ask(example.dataset.assistantExample);
        });
    }
})();
