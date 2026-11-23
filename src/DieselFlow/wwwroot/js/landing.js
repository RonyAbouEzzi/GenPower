const menuToggle = document.querySelector('.menu');
const mobileNav = document.getElementById('mobile-nav');

function setMenu(open) {
    mobileNav.hidden = !open;
    menuToggle.setAttribute('aria-expanded', String(open));
    menuToggle.setAttribute('aria-label', open ? 'Close navigation' : 'Open navigation');
}

menuToggle.addEventListener('click', () => setMenu(mobileNav.hidden));
mobileNav.addEventListener('click', event => {
    if (event.target.closest('a')) setMenu(false);
});
document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && !mobileNav.hidden) {
        setMenu(false);
        menuToggle.focus();
    }
});
matchMedia('(width > 800px)').addEventListener('change', event => {
    if (event.matches) setMenu(false);
});

const form = document.getElementById('quote-form');
const quantity = document.getElementById('qty');
const presets = form.querySelectorAll('[data-litres]');
const quoteError = document.getElementById('quote-error');
const subtotal = document.getElementById('subtotal');
const total = document.getElementById('total');
const equivalent = document.getElementById('equiv');
const hasRate = Number(form.dataset.rate) > 0;
const units = new Intl.NumberFormat('en-US');
const usd = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' });

function scaled(value, factor) {
    return BigInt(Math.round(Number(value || 0) * factor));
}

// Keep the calculator's cent rounding consistent with the order service.
function divideRounded(value, divisor) {
    return (value + divisor / 2n) / divisor;
}

function updateQuote() {
    const litres = quantity.valueAsNumber;
    const valid = quantity.validity.valid && Number.isFinite(litres);
    quoteError.hidden = valid;
    quantity.setAttribute('aria-invalid', String(!valid));
    for (const preset of presets)
        preset.setAttribute('aria-pressed', String(valid && Number(preset.dataset.litres) === litres));

    if (!valid || !hasRate) {
        subtotal.textContent = total.textContent = '—';
        equivalent.textContent = '';
        return;
    }

    const fuelCents = divideRounded(scaled(litres, 1_000) * scaled(form.dataset.rate, 10_000), 100_000n);
    const totalCents = fuelCents + scaled(form.dataset.fee, 100);
    const exchange = scaled(form.dataset.fx, 100);
    subtotal.textContent = usd.format(Number(fuelCents) / 100);
    total.textContent = usd.format(Number(totalCents) / 100);
    equivalent.textContent = exchange > 0n ? units.format(divideRounded(totalCents * exchange, 10_000n)) + ' LBP' : '';
}

quantity.addEventListener('input', updateQuote);
quantity.addEventListener('invalid', updateQuote);
for (const preset of presets) {
    preset.addEventListener('click', () => {
        quantity.value = preset.dataset.litres;
        updateQuote();
    });
}
form.addEventListener('submit', () => {
    quantity.value = String(quantity.valueAsNumber);
});
updateQuote();
