// Run with Node.js: node --test tests/browser/live-updates.test.cjs
const test = require('node:test');
const assert = require('node:assert/strict');
const vm = require('node:vm');
const fs = require('node:fs');
const path = require('node:path');
const source = fs.readFileSync(path.join(__dirname, '../../src/Genpower.clientapp/wwwroot/js/site.js'), 'utf8');
const tick = () => new Promise(resolve => setImmediate(resolve));

function harness(live) {
    const events = {}, inputs = {}, pendingFetches = [];
    let notices = 0, replacements = 0;
    const region = { dataset: { live: String(live) }, replaceWith: () => replacements++ };
    const badge = { classList: { add() {}, remove() {} } };
    const connection = {
        on: (event, handler) => events[event] = handler,
        onreconnecting() {}, onreconnected() {}, onclose() {}, start: async () => {}
    };
    class Builder {
        withUrl() { return this; }
        withAutomaticReconnect() { return this; }
        build() { return connection; }
    }
    const context = {
        window: { signalR: {} }, signalR: { HubConnectionBuilder: Builder },
        location: { href: 'http://localhost/Dashboard' }, console,
        setTimeout() {},
        document: {
            querySelector: selector => ({
                '#live-region': region, '#live-status': badge, '[data-authenticated]': {},
                '#update-notice': { classList: { add: () => notices++ } }
            }[selector] ?? null),
            addEventListener: (event, handler) => inputs[event] = handler
        },
        fetch: () => new Promise(resolve => pendingFetches.push(resolve)),
        DOMParser: class { parseFromString() { return { querySelector: () => region }; } }
    };
    vm.runInNewContext(source, context);
    return {
        events, inputs, pendingFetches,
        notices: () => notices, replacements: () => replacements,
        finishFetch: () => pendingFetches.shift()({ ok: true, text: async () => '<main/>' })
    };
}

test('opening a form does not falsely announce an incoming update', async () => {
    const h = harness(false);
    await tick();
    assert.equal(h.notices(), 0);
    await h.events.dataChanged();
    assert.equal(h.notices(), 1);
    assert.equal(h.pendingFetches.length, 0);
});

test('events arriving during a fetch cause another read', async () => {
    const h = harness(true);
    await tick();
    assert.equal(h.pendingFetches.length, 1);
    await h.events.dataChanged();
    h.finishFetch();
    await tick();
    assert.equal(h.pendingFetches.length, 1);
    h.finishFetch();
    await tick();
    assert.equal(h.replacements(), 2);
});

test('an unfinished form is not replaced by a response already in flight', async () => {
    const h = harness(true);
    await tick();
    h.inputs.input({ target: { closest: () => ({}) } });
    h.finishFetch();
    await tick();
    await h.events.dataChanged();
    assert.equal(h.replacements(), 0);
    assert.equal(h.notices(), 1);
});
