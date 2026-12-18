'use strict';
const $=id=>document.getElementById(id);
const esc=x=>String(x??'').replace(/[&<>"']/g,a=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[a]));
const glyphs={folder:'M3 7V4h6l2 2h10v13H3V7h18',info:'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0 M12 11v6 M12 7v.4',
 key:'M14 13a5.5 5.5 0 1 0-3-3L3 18v3h4v-3h3v-3h2L14 13 M17 7h.1',history:'M3 4v6h6 M4 9a9 9 0 1 1 1 9 M12 7v6l3 2',copy:'M9 9h11v12H9z M6 16H4V3h11v2',check:'M5 12l4 4L19 6',shield:'M12 2l8 4v5q0 7-8 11Q4 18 4 11V6z M8 11l3 3 5-5',layers:'M2 7l10-5 10 5-10 5z M2 12l10 5 10-5 M2 17l10 5 10-5',link:'M17 4H5v15h15V8 M13 3h8v8 M21 3L11 13'};
const svg=(k,n=17)=>'<svg xmlns="http://www.w3.org/2000/svg" width="'+n+'" height="'+n+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="'+glyphs[k]+'"/></svg>';
const btn=(k,l,c='',i='')=>'<button data-item="'+k+'" class="'+c+'">'+(i?'<i>'+svg(i)+'</i>':'')+esc(l)+'</button>';
const line=(name,value)=>'<div class="summaryLine"><span>'+esc(name)+'</span><b>'+esc(value)+'</b></div>';
const size=n=>n>=1048576?(n/1048576).toFixed(2)+' MB':n>=1024?Math.ceil(n/1024)+' KB':n+' B';
const git=s=>/^https:\/\/github\.com\//i.test(s),repository=s=>/^https:\/\/(github|gitee)\.com\//i.test(s);
const short=path=>String(path||'').split('\\').pop();
let serial=0,online=false,state={},result=null,prior=null,pending=new Map(),timer;
for(const i of document.querySelectorAll('[data-svg]'))i.innerHTML=svg(i.dataset.svg);
function request(op,data={}){
 return new Promise((resolve,reject)=>{
   const id=String(++serial);pending.set(id,{resolve,reject});window.chrome.webview.postMessage({op,id,...data})
 })
}
window.chrome.webview.addEventListener('message',e=>{
 const {id,data,error}=e.data;
 if(id==='progress'){$('runText').innerText=data;return}
 const h=pending.get(id);if(h){pending.delete(id);error?h.reject(Error(error)):h.resolve(data)}
});
function toast(msg){
 $('toast').textContent=msg;$('toast').hidden=false;clearTimeout(timer);
 timer=setTimeout(()=>$('toast').hidden=true,3600)
}
function box(title,html,actions=[['close','知道了','gold']]){
 const d=$('dialog');
 if(d.open)d.close();
 d.innerHTML='<h2>'+esc(title)+'</h2><div class="body">'+html+'</div><div class="bottom">'+actions.map(a=>btn(...a)).join('')+'</div>';
 return new Promise(resolve=>{
  function end(value){d.close();d.oncancel=d.onclick=null;resolve(value)}
  d.oncancel=e=>{e.preventDefault();end('close')};
  d.onclick=e=>{let b=e.target.closest('button[data-item]');if(b)end(b.dataset.item)};
  d.showModal()
 })
}
function report(e){return box('操作未完成','<p>'+esc(e.message||e)+'</p>')}
async function job(msg,fn){
 $('runText').textContent=msg;$('wait').hidden=false;
 try{return await fn()}finally{$('wait').hidden=true}
}
function values(){return {source:online?$('source').value.trim():'',mirror:online?$('mirror').value.trim():'',notes:$('notes').value.trim()}}
function item(title,caption){return '<div class="planItem"><i>'+svg('check')+'</i><div><b>'+esc(title)+'</b><small>'+esc(caption)+'</small></div></div>'}
const authText=f=>({verified:'Windows 代码签名已通过本机验证',unsigned:'EXE 未签名，可能出现 Windows 运行提示',invalid:'Windows 代码签名未通过验证'})[f?.auth]||'选择程序后检查 Windows 代码签名';
function refresh(){
 const put=(id,s,tip='')=>{const e=$(id);e.textContent=s;e.title=tip||s};
 const ok=state.keyState==='ready',v=values();
 $('keyState').classList.toggle('warn',!ok);
 $('keyState').innerHTML='<i>'+svg('shield',18)+'</i>'+(ok?'本机更新密钥已就绪':state.keyState==='missing'?'本机没有密钥，请先恢复':'本机密钥与公钥不匹配');
 $('fingerprint').textContent=state.key||'—';
 $('online').setAttribute('aria-pressed',online);
 $('local').setAttribute('aria-pressed',!online);
 $('onlineInfo').hidden=!online;$('localInfo').hidden=online;
 $('makeCode').disabled=!online||!ok||!v.source;
 put('windowsSigner',authText(state.program));
 $('windowsSigner').classList.toggle('warn',state.program?.auth!=='verified');
 put('version',state.program?'v'+state.program.version:'');
 put('currentText',state.program?state.program.kind+' · '+short(state.program.path)+' · '+size(state.program.size):'选择阿九的尖塔Mod管理器.exe',state.program?.path);
 put('oldText',prior?prior.kind+' v'+prior.version+' · '+short(prior.path):'可选，默认从上次发版目录自动读取',prior?.path);
 $('clearOld').hidden=!prior;
 put('outText',state.folder||'请选择专用空目录，或上次使用的发版目录');
 put('chars',$('notes').value.length+' / 4000');
 $('summary').textContent=result?'发行文件已核对':'本次将生成';
 $('plan').innerHTML=item('签名更新清单','玩家用它验证版本和文件')+item('完整更新包',result?size(result.full):'适合跨版本更新或首次分发')+
   (result?(result.delta?item('增量包 · v'+result.from,size(result.delta)+'，节省 '+Math.floor(100*(1-result.delta/result.full))+'%'):''):item('增量包 · 按需','有对应旧版且差量更小时生成'))+
   ((result?result.hasCode:online)?item('首次安装包和更新码','新玩家自动连接，已有玩家粘贴一次'):'');
 $('instruction').textContent=result?'请核对两种版本的附件。密钥备份和发版助手请自己留存。':online?'本地生成后，添加附件到同一个正式版本。备用站也要上传这组相同的文件。':'此工具不向 Steam 上传程序。同步盘可以直接用作发布目录，联网发布时请切换到在线发布。';
 $('build').disabled=!result&&(!ok||!state.program||state.program.auth==='invalid'||!state.folder||!v.notes||online&&!v.source);
 $('status').textContent=result?'已核对签名与全部更新文件':!ok?'请先恢复签名密钥':!state.program?'请选择新版管理器程序':!state.folder?'请选择发版文件夹':online&&!v.source?'请填写公开的主更新源':!v.notes?'请填写更新说明':'只写入选定的发版目录';
 $('build').innerHTML='<i>'+svg(result?'folder':'layers')+'</i>'+(result?'打开发版目录':'核对并生成')
}
function displayResult(r){
 result=r;$('form').hidden=true;$('done').hidden=false;
 const primary=repository(r.source),secondary=repository(r.mirror),canDraft=r.github&&(git(r.source)||git(r.mirror));
 let rows=r.files.map(f=>'<div class="summaryLine"><code>'+esc(f.name)+'</code><span class="'+(f.starter?'starter':'')+'">'+(f.starter?'发给新玩家 · ':'')+size(f.size)+'</span></div>').join('');
 let how=r.hasCode?(primary||secondary?'在仓库新建正式发行版，使用标签 v'+r.version+'。把上面列出的附件一起上传，最后发布。两个仓库使用同一组附件和相同标签。':'将这些文件放到指定 HTTPS 目录。先上传版本包，最后替换对应的签名清单。')+
    ' 已有玩家粘贴一次更新码，新玩家解压首次安装包后自动连接。':'让使用者将此目录同步到自己的电脑，然后在管理器的更新页选择该目录。只支持本机目录时，也可以稍后签发在线更新码。';
 how=(r.pair?'已合并同版本的完整版和兼容版。':'本次只有一个更新通道。若要同步支持另一种版本，先在同一目录生成它的同版本发行文件，再一起发布。')+how;
 $('done').innerHTML='<div class="result"><h2><span class="ok">'+svg('check',22)+'</span>v'+esc(r.version)+' 已生成</h2><p class="muted">'+esc(r.folder)+'</p>'+rows+
    '<div class="actions">'+btn('tag','复制标签','','copy')+btn('notes','复制说明','','copy')+(r.hasCode?btn('copy','复制更新码','gold','copy'):'')+'</div></div>'+
    '<div class="result"><h2>下一步</h2><p>'+esc(how)+'</p><div class="note">只有使用已连接更新源的玩家才会收到新版。'+(r.hasCode?'首次分发请用 '+esc(r.player)+'。':'本地打包不会自动向公网发布。')+'</div>'+
    '<div class="actions">'+(primary?btn('mainSite','主站发布页','','link'):'')+(secondary?btn('mirrorSite','备用发布页','','link'):'')+(canDraft?btn('github','上传 GitHub 草稿','gold','layers'):'')+'</div>'+
    (r.warning?'<p class="warn">'+esc(r.warning)+'</p>':'')+'<details><summary>核对程序 SHA-256</summary><code>'+esc(r.sha)+'</code></details><div class="actions">'+btn('back','返回发版设置','link')+'</div></div>';
 document.querySelector('main').scrollTop=0;refresh()
}
async function handle(key){
 if(key==='signatureHelp'){
   return box('Windows 代码签名',line('当前程序',authText(state.program))+'<p>更新清单由本机的更新密钥签名，供管理器核对版本和文件。Windows 识别程序发布者时使用另一种签名，需要受信任的代码签名证书。</p><p>准备新版 EXE 后，先使用证书和可信时间戳签名，再选择签名后的 EXE 生成更新。源码包附有 Sign-Release.ps1，支持在本机证书存储区选择指定证书。未签名也可生成更新。</p><div class="note">签名后文件哈希会变化。已分发的版本请提高版本号，不要原地替换。即使签名有效，新文件仍可能出现 SmartScreen 提示。请勿忽略未知错误或关闭安全保护。</div>')
 }
 if(key==='help'){
   const go=await box('发版指南','<p><b>1　新版先提高版本号</b></p><p>选择编译好的管理器。使用原来的发版目录时，工具会自动读取上一版做差量。首次发版无需对比旧版。完整版与兼容版分别对比各自的旧版。两个版本使用相同的版本号和更新源，依次生成到同一目录，最后核对合并的附件。</p><p><b>2　选择发布方式</b></p><p>本地版可用同步文件夹。联网分发可填 GitHub 或 Gitee 公开仓库主页，也可填自己的 HTTPS 文件目录。两个更新源应上传完全一样的文件。</p><p><b>3　确认发行附件</b></p><p>选择在线发布后，先在本机签名，再把列出的附件上传到同名正式发行版。安装了 GitHub CLI 并已登录时，也可在结果页创建草稿，核对后自行发布。</p><p><b>4　让玩家首次连接</b></p><p>新玩家解压 Starter 包并一起保留程序和更新源文件。已经用支持更新版本的玩家只需在“设置 → 管理器更新”粘贴一次更新码。</p><div class="note">私钥由当前 Windows 账号保护。首次正式分发前，请做一份离线加密备份。请勿把密钥发给任何人。</div>',[['createGitHub','建 GitHub 仓库'],['createGitee','建 Gitee 仓库'],['close','知道了','gold']]);
   if(go!=='close')await request(go);return
 }
 if(key==='license'){await box('第三方许可','<pre>'+esc(await request('license'))+'</pre>');return}
 if(key==='key'){
   const ready=state.keyState==='ready';
   let a=await box('发布密钥',line('公钥指纹',state.key)+'<p>这台电脑的发布密钥受 Windows 当前用户加密保护。玩家版只有公钥。丢失私钥后，将无法给已分发的版本签发新更新。</p><div class="note">备份时请选择私人离线存储，并设置独立口令。不要把备份和口令放在发版目录、源码包或工坊内。</div>',[['close','关闭'],...(state.keyState==='mismatch'?[]:[[ready?'backup':'restore',ready?'加密备份…':'恢复密钥…','gold']])]);
   if(a!=='close'&&await job('请完成本机密钥操作…',()=>request(a))){if(!ready){state.keyState='ready';refresh()}toast(ready?'已写入加密备份，请保管好备份与口令。':'已恢复并核对发布密钥。')}
   return
 }
 if(result){
   if(key==='back'){result=null;$('form').hidden=false;$('done').hidden=true;refresh();return}
   if(key==='build'){await request('folderOpen');return}
   if(key==='mainSite'||key==='mirrorSite'){await request('site',{which:key==='mainSite'?'source':'mirror'});return}
   if(key==='github'){
     if(await job('正在创建 GitHub 发行草稿…',()=>request('github')))await box('已创建 GitHub 草稿','<p>请到仓库的 Releases 查看草稿，核对发行文件、更新说明和标签。发布正式版后，玩家才能检查到更新。</p>');return
   }
   if(['copy','tag','notes'].includes(key)){await request(key);toast('已复制到剪贴板。')}return
 }
 if(key==='program'||key==='prior'||key==='folder'){
   const value=await request(key);
   if(value){if(key==='prior')prior=value;else state[key]=value}
 }else if(key==='clearOld'){await request('forget');prior=null}
 else if(key==='local'||key==='online')online=key==='online';
 else if(key==='makeCode'){
   if(await request('ticket',values()))toast('已验证发布密钥，更新码已复制。')
 }else if(key==='build'){
    const v=values(),f=state.program;
    const yes=await box('核对本次发版',line('本次新版',f.kind+' v'+f.version)+line('程序',f.path)+line('Windows 签名',authText(f))+line('对比旧版',prior?'v'+prior.version:'从发版目录自动识别')+line('发版目录',state.folder)+line('更新源',v.source||'本地发版')+(v.mirror?line('备用源',v.mirror):'')+'<pre>'+esc(v.notes)+'</pre><code>SHA-256　'+esc(f.sha)+'</code><div class="note">确认后将签发更新清单并生成文件，保留 EXE 的原始签名状态。若目录已同步给玩家，他们可能马上收到这个版本。</div>',[['close','返回'],['yes','确认签名并生成','action']]);
    if(yes!=='yes')return;
    const data=await job('正在生成发行文件…',()=>request('build',{...v,confirm:true}));displayResult(data)
 }
 refresh()
}
document.addEventListener('click',e=>{
 const b=e.target.closest('button');
 if(!b||b.closest('dialog')||b.disabled||pending.size)return;
 handle(b.dataset.item||b.id).catch(report)
});
for(const k of ['notes','source','mirror'])$(k).oninput=refresh;
async function boot(){
 state=await request('init');online=!!state.source;
 for(const k of ['source','mirror','notes'])$(k).value=state[k]||'';
 refresh()
}
boot().catch(report);
