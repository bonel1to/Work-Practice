(() => {
const byId = id => document.getElementById(id);
const money = x => x.toLocaleString('ru-RU',{style:'currency',currency:'RUB'});
const time = x => new Date(x).toLocaleString('ru-RU');
const notice = document.createElement('div');
notice.id = 'notice';
notice.hidden = true;
notice.setAttribute('role','status');
document.body.append(notice);
let timer;
function tell(text, bad=false) {
    clearTimeout(timer);
    notice.textContent = text;
    notice.className = bad ? 'bad' : '';
    notice.hidden = false;
    timer = setTimeout(()=>notice.hidden=true,4500);
}
async function run(fn) {
    try { await fn(); } catch(e) { tell(e.message,true); }
}
async function api(path, method='GET', body) {
    const res = await fetch('/api/'+path,{method,headers:{'Content-Type':'application/json'},body:JSON.stringify(body)});
    const data = await res.json().catch(()=>null);
    if (!res.ok) throw Error(data?.error || 'Ошибка запроса ' + res.status);
    return data;
}
function button(label, fn) {
    const b = document.createElement('button');
    b.textContent = label;
    b.onclick = () => run(async()=>{ b.disabled=true; try {await fn()} finally {b.disabled=false} });
    return b;
}
function table(id, titles, rows) {
    const el = byId(id);
    const t = document.createElement('table');
    const head = t.createTHead().insertRow();
    for (const title of titles) head.appendChild(document.createElement('th')).textContent=title;
    const body=t.createTBody();
    for (const values of rows) {
        const row = body.insertRow();
        values.forEach((value,i)=>{
            const cell=row.insertCell();
            cell.dataset.label=titles[i];
            const content=document.createElement('span');
            content.append(...[value].flat());
            cell.append(content);
        });
    }
    if (!rows.length) {
        const cell=body.insertRow().insertCell();
        cell.colSpan=titles.length;
        cell.textContent=id==='basket'?'Корзина пуста':'Нет записей';
    }
    el.replaceChildren(t);
}
function countCart(data){
    const link=document.querySelector('nav a[href="/basket"]');
    const count=data.lines.reduce((sum,line)=>sum+line.qty,0);
    if(link) link.textContent='Корзина и заказы'+(count?' · '+count:'');
}
const cart = 'client/cart';
if(byId('search')) run(async()=>countCart(await api(cart)));
const update = (sku,qty) => api(cart+'/'+encodeURIComponent(sku),'PUT',{qty});
for (const b of document.querySelectorAll('.buy')) b.onclick=()=>run(async()=>{
    b.disabled=true;
    try {
        const lines=(await api(cart)).lines;
        const qty=(lines.find(l=>l.sku===b.dataset.sku)?.qty||0)+1;
        countCart(await update(b.dataset.sku,qty));
        tell('В корзине · '+qty+' шт.');
    } finally {b.disabled=false}
});
const states={New:'Новый',Paid:'Оплачен',Cancelled:'Отменён'};
async function orders(admin) {
    const rows = await api(admin?'admin/orders':'client/orders');
    const change = async(id,state)=>{
        await api('admin/orders/'+id,'PUT',{state});
        tell('Заказ №'+id+' · '+states[state]);
        await orders(true);
    };
    table(admin?'orders':'mine',['№','Дата','Состав','Сумма','Статус',...(admin?['IP','Действия']:[])],
        rows.map(o=>[o.id,time(o.created),o.items,money(o.total),states[o.state],
        ...(admin?[o.ip,o.state==='New'?[button('Оплачен',()=>change(o.id,'Paid')),button('Отменить',()=>change(o.id,'Cancelled'))]:'—']:[])]));
    if(admin) byId('revenue').textContent=money((await api('admin/revenue')).revenue);
}
async function basket(){
    const data=await api(cart);
    countCart(data);
    const set=async(sku,n)=>{await update(sku,n);await basket()};
    table('basket',['Товар','Количество','Скидка','Стоимость',''],data.lines.map(l=>[
        l.name,[button('−',()=>set(l.sku,l.qty-1)),l.qty,button('+',()=>set(l.sku,l.qty+1))],
        l.discount+'%',money(l.amount),button('Убрать',()=>set(l.sku,0))]));
    byId('sum').textContent='Итого '+money(data.total);
    byId('order').disabled=!data.lines.length;
}
if(byId('basket')){
    run(basket);run(()=>orders(false));
    byId('order').onclick=()=>run(async()=>{
        byId('order').disabled=true;
        try {
            const o=await api('client/orders','POST');
            tell('Заказ №'+o.id+' · '+money(o.total));
            await orders(false);
        } finally {await basket()}
    });
}
function form(id,fn){
    byId(id).onsubmit=e=>{e.preventDefault();run(()=>fn(Object.fromEntries(new FormData(e.target))))};
}
async function access(){
    const data=await api('admin/access');
    table('access',['IP','Устройство','Роль','До',''],data.rules.map(r=>{
        const until=new Date(r.grantedAt).getTime()+r.ttlHours*3600000;
        return [r.ip,r.device,r.role,!r.ttlHours?'Постоянно':until<Date.now()?'Истёк':time(until),
            r.ip==='127.0.0.1'?'—':button('Удалить',async()=>{if (!confirm('Удалить привязку '+r.ip+'?')) return;
                await api('admin/access/'+r.ip,'DELETE');tell('Привязка удалена');await access()})];
    }));
    table('visits',['IP','Последний запрос','Запросы'],data.visits.map(v=>[v.ip,time(v.lastSeen),v.requests]));
}
async function audit(values={}){
    const q=new URLSearchParams(Object.entries(values).filter(([,v])=>v));
    const data=await api('admin/audit?'+q);
    table('audit',['Время','IP','Роль','Запрос','Код'],data.map(x=>[time(x.created),x.ip,x.role,x.action,x.status]));
}
async function prices(){
    const list=await api('client/catalog');
    byId('product').replaceChildren(...list.map(p=>new Option(p.name+' · '+money(p.price),p.sku)));
}
if(byId('orders')){
    async function sessions(){
        const data=await api('admin/sessions');
        table('sessionList',['Сеанс','IP','Роль','Начало','Последний запрос'],data.map(s=>[
            '№'+s.number+(s.current?' · ваш':''),s.ip,s.role,time(s.firstSeen),time(s.lastSeen)]));
    }
    byId('refreshSessions').onclick=()=>run(async()=>{await sessions();await access();tell('Список обновлён')});
    byId('denials').onclick=()=>{
        byId('filter').elements.namedItem('status').value='403';
        byId('filter').requestSubmit();
    };
    run(sessions);
    run(()=>orders(true));run(access);run(prices);run(()=>audit());
    form('filter',audit);
    form('rule',async v=>{await api('admin/access','PUT',{...v,hours:Number(v.hours)});await access();tell('Доступ обновлён')});
    form('priceForm',async()=>{
        await api('admin/prices/'+byId('product').value,'PUT',{price:Number(byId('price').value)});
        await prices();tell('Цена обновлена');
    });
}
})();
