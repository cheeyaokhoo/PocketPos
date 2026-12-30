(() => {
    const byId = id => document.getElementById(id);
    const money = new Intl.NumberFormat('en-MY', { style: 'currency', currency: 'MYR' });
    const picker = byId('payment-selector');
    const once = byId('one-off');
    const retry = byId('retry');
    const pendingKey = 'pocketpos-unresolved-sale';
    const methodKey = 'pocketpos-default-method';
    let method = localStorage.getItem(methodKey) === 'QR' ? 'QR' : 'Cash';
    let selected = method;
    let pending = JSON.parse(sessionStorage.getItem(pendingKey));
    let busy = false;
    let timer;

    function render() {
        picker.querySelectorAll('button').forEach(button => {
            button.classList.toggle('selected', button.dataset.method === selected);
            button.disabled = busy || !!pending;
        });
        once.disabled = busy || !!pending;
        document.querySelectorAll('.product-card').forEach(card => card.disabled = busy || !!pending);
        retry.disabled = busy;
        byId('uncertain').hidden = !pending || busy;
    }

    function show(message, error = false) {
        const toast = byId('sale-toast');
        clearTimeout(timer);
        toast.textContent = message;
        toast.className = 'toast show' + (error ? ' error' : '');
        timer = setTimeout(() => toast.className = 'toast', 4500);
    }

    picker.addEventListener('click', event => {
        const button = event.target.closest('button');
        if (!button) return;
        selected = button.dataset.method;
        if (!once.checked) {
            method = selected;
            localStorage.setItem(methodKey, method);
        }
        render();
    });
    once.addEventListener('change', () => {
        selected = method;
        render();
    });

    async function refresh() {
        const response = await fetch('?handler=Metrics', { cache: 'no-store', signal: AbortSignal.timeout(8000) });
        if (!response.ok) throw new Error();
        const stats = await response.json();
        byId('todayTotal').textContent = money.format(stats.recordedSales);
        byId('saleCount').textContent = stats.transactionCount;
        byId('pendingCount').textContent = stats.pendingCount;
        byId('pendingAmount').textContent = money.format(stats.pendingAmount);
    }

    async function send() {
        if (busy || !pending) return;
        busy = true;
        render();
        try {
            const response = await fetch('?handler=RecordSale', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': byId('request-token').value
                },
                body: JSON.stringify(pending),
                signal: AbortSignal.timeout(15000)
            });
            const result = await response.json();
            if (response.status === 400 && result.error) {
                sessionStorage.removeItem(pendingKey);
                pending = null;
                show(result.error, true);
                return;
            }
            if (!response.ok || !result.orderNumber) throw new Error();
            const message = pending.name + ' saved · ' +
                (pending.method === 'QR' ? 'Awaiting QR payment' : 'Cash received');
            sessionStorage.removeItem(pendingKey);
            pending = null;
            selected = method;
            once.checked = false;
            show(message);
            try {
                await refresh();
            } catch {
                show('Sale saved. Totals unavailable. Refresh the page.', true);
            }
        } catch {
            show('Sale status unknown. Retry the same sale.', true);
        } finally {
            busy = false;
            render();
        }
    }

    byId('product-grid').addEventListener('click', event => {
        const card = event.target.closest('.product-card');
        if (!card || busy || pending) return;
        const bytes = crypto.getRandomValues(new Uint8Array(16));
        const requestId = Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('')
            .replace(/^(........)(....)(....)(....)/, '$1-$2-$3-$4-');
        pending = { requestId, productId: Number(card.dataset.productId), method: selected,
            name: card.querySelector('.product-name').textContent };
        sessionStorage.setItem(pendingKey, JSON.stringify(pending));
        send();
    });
    retry.addEventListener('click', send);
    render();
})();
