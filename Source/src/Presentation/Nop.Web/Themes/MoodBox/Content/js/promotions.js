document.addEventListener('click', async function (event) {
    const button = event.target.closest('[data-copy-coupon]');
    if (!button) return;
    const status = button.closest('.mb-offer').querySelector('.mb-copy-status');
    try {
        await navigator.clipboard.writeText(button.dataset.copyCoupon);
        status.textContent = button.dataset.copied;
    } catch {
        status.textContent = button.dataset.failed;
    }
});
