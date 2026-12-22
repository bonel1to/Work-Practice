// Local Windows launcher. Database files and secrets stay outside the repository.
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const {spawn, spawnSync} = require('node:child_process');
const net = require('node:net');
const sleep = require('node:timers/promises').setTimeout;
const root = path.resolve(__dirname, '..');
const app = path.join(root, 'src', 'Shop.App');
const home = path.join(process.env.LOCALAPPDATA, 'WorkPractice-Shop14');
const pg = path.join(home, 'node_modules', '@embedded-postgres', 'windows-x64', 'native', 'bin');
const data = path.join(home, 'pg15');
const pw = path.join(home, 'password');
let url = 'http://127.0.0.1:5140';
const control = path.join(pg, 'pg_ctl.exe');
const check = process.argv.includes('--check');
let child, started = false, closing = false;

function run(file, args) {
    const p = spawnSync(file, args, {cwd:home, stdio:'inherit', windowsHide:true});
    if (p.error) throw p.error;
    if (p.status !== 0) throw Error(path.basename(file) + ' — код ' + p.status);
}
function stop() {
    if (closing) return;
    closing = true;
    if (child && child.exitCode === null) child.kill();
    if (started) run(control, ['-D',data,'-m','fast','-w','stop']);
}
function finish(code) {
    try {stop()} catch(e) {console.error(e.message); code=1}
    process.exit(code);
}
function available(port) {
    return new Promise((resolve,reject)=>{
        const server=net.createServer();
        server.once('error',()=>reject(Error('Порт '+port+' уже занят. Проверьте, не запущен ли магазин.')));
        server.listen(port,'127.0.0.1',()=>server.close(resolve));
    });
}
async function main() {
    try { await available(5140); }
    catch {
        await available(5142);
        url = 'http://127.0.0.1:5142';
    }
    fs.mkdirSync(home,{recursive:true});
    if (!fs.existsSync(control)) {
        console.log('Подготовка PostgreSQL…');
        run('cmd.exe',['/d','/c','npm.cmd install --prefix . --ignore-scripts --no-save --no-audit --no-fund @embedded-postgres/windows-x64@15.20.0-beta.19']);
    }
    console.log('Сборка магазина…');
    run('dotnet',['build',path.join(app,'Shop.App.csproj'),'-c','Release','--nologo','-p:NuGetAudit=false']);
    if (!fs.existsSync(path.join(data,'PG_VERSION'))) {
        if (!fs.existsSync(pw)) fs.writeFileSync(pw,crypto.randomBytes(32).toString('hex'),{flag:'wx'});
        run(path.join(pg,'initdb.exe'),['-D',data,'-U','shop','-A','scram-sha-256','--pwfile='+pw,'--locale=C','-E','UTF8']);
    }
    const password=fs.readFileSync(pw,'utf8').trim();
    if (spawnSync(control,['-D',data,'status'],{stdio:'ignore',windowsHide:true}).status !== 0) {
        await available(55414);
        run(control,['-D',data,'-l',path.join(home,'postgres.log'),'-o','-h 127.0.0.1 -p 55414','-w','start']);
    }
    started=true;
    const env={...process.env,TrustedProxy:'',ASPNETCORE_ENVIRONMENT:'Production',
        ConnectionStrings__DefaultConnection:'Host=127.0.0.1;Port=55414;Username=shop;Database=shop14;Password='+password,
        Logging__LogLevel__Default:'Warning'};
    child=spawn('dotnet',['bin/Release/net10.0/Shop.App.dll','--urls',url],{cwd:app,env,stdio:['ignore','inherit','inherit']});
    child.once('error',e=>{console.error(e.message);finish(1)});
    child.once('exit',code=>{if(!closing) finish(code||1)});
    let products;
    for(let i=0;i<80;i++){
        await sleep(350);
        const res=await fetch(url+'/api/client/catalog',{signal:AbortSignal.timeout(3000)}).catch(()=>null);
        if(res?.ok){products=await res.json();break}
    }
    if(!products) throw Error('Магазин не ответил. Проверьте сообщения выше.');
    if(!products.length){
        const book=path.join(root,'data','Вариант-14-Магазин.xlsx');
        if(fs.existsSync(book)){
            const form=new FormData();
            form.append('file',new Blob([fs.readFileSync(book)]),'catalog.xlsx');
            const res=await fetch(url+'/api/admin/import',{method:'POST',body:form});
            if(!res.ok) throw Error('Ошибка импорта Excel: '+res.status);
            console.log('Загружено товаров:',(await res.json())['Каталог'].accepted);
        }
    }
    const page=await fetch(url);
    if(!page.ok) throw Error('Ошибка страницы магазина: '+page.status);
    console.log('Магазин запущен: '+url);
    if(check){
        console.log('Товаров в каталоге:',(await (await fetch(url+'/api/client/catalog')).json()).length);
        finish(0);
    }
    spawn('rundll32.exe',['url.dll,FileProtocolHandler',url],{windowsHide:true,stdio:'ignore'}).unref();
    console.log('Оставьте окно открытым. Для остановки нажмите Enter.');
    process.stdin.once('data',()=>finish(0));
}
for(const event of ['SIGINT','SIGTERM','SIGHUP']) process.on(event,()=>finish(0));
main().catch(e=>{console.error(e.message);finish(1)});

