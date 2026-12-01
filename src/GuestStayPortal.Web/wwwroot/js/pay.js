/* Botones de PayPal del paso "Confirma tu pedido". Configuración solo por data- y meta (sin scripts en línea por la CSP). */
(() => {
  const host = document.getElementById('paypal-button');
  if (!host) return;

  const status = document.getElementById('pay-status');
  const token = (document.querySelector('meta[name="request-verification-token"]') || {}).content || '';
  const base = `/p/${host.dataset.code}/pay`;
  const orderIds = host.dataset.orders.split(',').filter(Boolean);
  const t = host.dataset; // texts arrive from the server in the guest's language (data-t-*)
  let busy = false;

  const say = (text) => { status.textContent = text; };

  async function post(action, body) {
    const response = await fetch(`${base}/${action}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', RequestVerificationToken: token },
      body: JSON.stringify(body),
    });
    const data = await response.json().catch(() => ({}));
    if (!response.ok) throw new Error(data.message || t.tRequestFail);
    return data;
  }

  // One request at a time: a second tap while one is in flight is refused.
  async function once(work) {
    if (busy) throw new Error(t.tBusy);
    busy = true;
    say(t.tProcessing);
    try { return await work(); } finally { busy = false; }
  }

  function render() {
    if (!window.paypal) {
      say(t.tLoadFail);
      return;
    }
    const fail = (error) => say(error && error.message ? error.message : t.tFail);
    const common = {
      createOrder: () => once(async () => (await post('create', { orderIds })).id),
      onApprove: (data) => once(async () => {
        await post('capture', { id: data.orderID });
        // Both outcomes reload: the page itself shows the thank-you or the persistent "verifying" notice.
        window.location.href = window.location.href;
      }).catch(fail),
      onCancel: () => say(t.tCancelled),
      onError: fail,
    };
    for (const [id, source] of [['paypal-button', paypal.FUNDING.PAYPAL], ['card-button', paypal.FUNDING.CARD]]) {
      const buttons = paypal.Buttons({ fundingSource: source, ...common });
      if (buttons.isEligible()) buttons.render(`#${id}`).catch(fail);
    }
  }

  render();
})();
