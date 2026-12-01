/* Portal del huésped: total en vivo, botón Continuar y selección de importe. Sin JS el formulario funciona igual
   (el servidor valida y calcula el total). */
(() => {
  const form = document.getElementById('order-form');
  if (!form) return;

  const totalEl = form.querySelector('[data-total]');
  const cta = document.getElementById('continue');
  const accept = form.querySelector('input[name="Selection.AcceptTerms"]');
  const custom = form.querySelector('input[name="Selection.ElectricityCustom"]');
  const customField = document.getElementById('custom-field');
  const amounts = [...form.querySelectorAll('input[name="Selection.ElectricityAmount"]')];
  const late = form.querySelector('input[name="Selection.AddLateCheckout"]');
  const money = (n) => 'US$' + (Number.isInteger(n) ? n : n.toFixed(2));

  function chosen() {
    let total = 0;
    let count = 0;
    const picked = amounts.find((r) => r.checked);
    if (picked) {
      count += 1;
      if (picked.value === 'custom') {
        const typed = parseFloat((custom && custom.value) || '');
        if (!Number.isNaN(typed) && typed > 0) total += typed;
      } else {
        total += parseFloat(picked.dataset.price);
      }
    }
    if (late && late.checked) {
      count += 1;
      total += parseFloat(late.dataset.price);
    }
    return { total, count };
  }

  function update() {
    const { total, count } = chosen();
    if (totalEl) totalEl.textContent = money(total);
    if (customField) customField.hidden = !amounts.some((r) => r.checked && r.value === 'custom');
    if (cta) cta.disabled = !(count > 0 && accept && accept.checked);
  }

  // A radio cannot be unchecked natively: tapping the chosen amount again clears it.
  amounts.forEach((radio) => {
    let wasChecked = false;
    radio.addEventListener('pointerdown', () => { wasChecked = radio.checked; });
    radio.addEventListener('click', () => {
      if (wasChecked) radio.checked = false;
      wasChecked = false;
      update();
    });
  });

  form.addEventListener('input', update);
  form.addEventListener('change', update);
  update();
})();
