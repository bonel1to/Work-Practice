const search = document.querySelector('#search');
const category = document.querySelector('#category');
function filter() {
    let count = 0;
    const term = search.value.trim().toLowerCase();
    for (const card of document.querySelectorAll('article')) {
        card.hidden = !card.dataset.query.toLowerCase().includes(term)
            || (category.value !== '' && card.dataset.category !== category.value);
        if (!card.hidden) count++;
    }
    document.querySelector('#count').textContent = count ? count + ' поз.' : 'Ничего не найдено';
}
search.oninput = category.onchange = filter;

document.getElementById('resetFilters').onclick=()=>{
    search.value='';
    category.value='';
    filter();
    search.focus();
};
