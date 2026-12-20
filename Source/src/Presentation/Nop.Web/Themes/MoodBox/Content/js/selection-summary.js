(() => {
    const form = document.getElementById('mb-selection-form');
    if (!form) return;
    const summary = form.querySelector('.mb-selection-summary');
    const boxes = [...form.querySelectorAll('input[name="selectedIds"]')];
    const budget = form.querySelector('#mb-budget');
    const list = summary.querySelector('#mb-selected-list');
    const clear = summary.querySelector('.mb-selection-clear');
    const status = summary.querySelector('#mb-selection-status');
    const formatter = new Intl.NumberFormat(document.documentElement.lang || 'en', {
        minimumFractionDigits: 3, maximumFractionDigits: 4
    });
    const money = units => formatter.format(units / 10000) + ' JOD';
    const budgetUnits = value => {
        const match = /^(\d+)(?:\.(\d{0,4}))?$/.exec(value);
        if (!match) return null;
        const units = Number(match[1]) * 10000 + Number((match[2] || '').padEnd(4, '0'));
        return units > 0 && units <= 1000000000 ? units : null;
    };
    function render(changed) {
        if (changed) document.querySelectorAll('[data-selection-feedback]').forEach(e => e.hidden = true);
        const selected = boxes.filter(box => box.checked);
        const total = selected.reduce((sum, box) => sum + Number(box.dataset.priceUnits), 0);
        const limit = budgetUnits(budget.value);
        summary.querySelector('#mb-selected-count').textContent = selected.length;
        summary.querySelector('#mb-selected-total').textContent = money(total);
        clear.hidden = selected.length === 0;
        list.replaceChildren();
        selected.forEach(box => {
            const li = document.createElement('li');
            const text = document.createElement('span');
            text.textContent = box.dataset.name + ' · ' + money(Number(box.dataset.priceUnits));
            const remove = document.createElement('button');
            remove.type = 'button';
            remove.className = 'mb-selection-remove';
            remove.textContent = summary.dataset.remove;
            remove.setAttribute('aria-label', summary.dataset.remove + ' ' + box.dataset.name);
            remove.addEventListener('click', () => { box.checked = false; render(true); clear.focus(); });
            li.append(text, remove);
            list.append(li);
        });
        status.classList.toggle('is-over', limit !== null && total > limit);
        status.textContent = !selected.length ? summary.dataset.empty
            : limit === null ? summary.dataset.budget
            : total > limit ? summary.dataset.over + ' ' + money(total - limit)
            : summary.dataset.valid + ' · ' + summary.dataset.remaining + ' ' + money(limit - total);
    }
    boxes.forEach(box => box.addEventListener('change', () => render(true)));
    budget.addEventListener('input', () => render(true));
    clear.addEventListener('click', () => { boxes.forEach(box => box.checked = false); render(true); budget.focus(); });
    window.addEventListener('pageshow', () => render(false));
    render(false);
})();
