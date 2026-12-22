const form = document.querySelector('#upload');
const button = form.querySelector('button');
const message = document.querySelector('#message');
const report = document.querySelector('#report');
const results = document.querySelector('#results');
const errors = document.querySelector('#errors');

function append(body, values) {
    const row = body.insertRow();
    for (const value of values) row.insertCell().textContent = value;
}

form.onsubmit = async event => {
    event.preventDefault();
    button.disabled = true;
    report.hidden = true;
    message.textContent = 'Проверяем книгу…';
    try {
        const response = await fetch(form.action, {method: 'POST', body: new FormData(form)});
        const data = await response.json().catch(() => null);
        if (!response.ok || !data) throw new Error(data?.error || 'Не удалось загрузить книгу. Проверьте формат и размер файла.');
        results.replaceChildren();
        errors.replaceChildren();
        for (const [sheet, r] of Object.entries(data)) {
            append(results, [sheet, r.accepted + r.rejected, r.accepted, r.rejected]);
            for (const e of r.errors) append(errors, [sheet, e.row, e.field, e.value, e.reason]);
        }
        message.textContent = errors.rows.length ? 'Проверка завершена. Причины отклонения указаны ниже.' : 'Все записи приняты.';
        report.hidden = false;
    } catch (error) {
        message.textContent = error.message;
    } finally {
        button.disabled = false;
    }
};
