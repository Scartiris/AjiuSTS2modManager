'use strict';
const $=s=>document.querySelector(s), $$=s=>[...document.querySelectorAll(s)];
const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const paths={
 globe:'M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0ZM2 12h20M12 2C5.8 7.3 5.8 16.7 12 22c6.2-5.3 6.2-14.7 0-20Z',
 plus:'M5 12h14M12 5v14',minus:'M5 12h14',up:'M12 20V4m-7 7 7-7 7 7',down:'M12 4v16m-7-7 7 7 7-7',play:'M6 4v16l14-8Z',close:'M6 6l12 12M6 18 18 6',
 save:'M5 3H16L21 8V20a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h1ZM7 3v6h9V3M7 21v-8h10v8',
 more:'M5 11a1 1 0 1 0 0 2 1 1 0 1 0 0-2M12 11a1 1 0 1 0 0 2 1 1 0 1 0 0-2M19 11a1 1 0 1 0 0 2 1 1 0 1 0 0-2',
 exchange:'M3 7h17l-4-4m4 4-4 4m5 6H4l4 4m-4-4 4-4',
 gear:'M9.5 4 10 2h4l.6 2.2 2.4 1.3 2.2-.6 2 3.5-1.6 1.8V14l1.6 1.7-2 3.5-2.2-.7-2.5 1.4L14 22h-4l-.6-2.2L7 18.4l-2.3.7-2-3.4L4.4 14v-3.8L2.7 8.4l2-3.5L7 5.6 9.5 4ZM12 8a4 4 0 1 0 0 8 4 4 0 1 0 0-8',
 folder:'M2 6a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2ZM2 10h20',
 steam:'M3 8a10 10 0 1 1-.3 7m-.2-3 5.8 2.5 4-5.3A4 4 0 1 1 16 13l-5.1 3.5a3 3 0 0 1-5.6.8L2 16m4-3 2.8 1.6M16 7a2 2 0 1 0 .1 4 2 2 0 0 0-.1-4',
 reload:'M20 10a8.2 8.2 0 0 0-14-4L3 9m0-6v6h6m-5 5a8.2 8.2 0 0 0 14 4l3-3m0 6v-6h-6',
 history:'M3 12a9 9 0 1 0 2-5.7L3 9M3 3v6h6m3-2v6l3 2',check:'M4 12l5 5L20 6',ok:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M8 12l3 3 5-6',
 search:'M18 10.5a7.5 7.5 0 1 1-15 0 7.5 7.5 0 1 1 15 0M16 16l5 5',
 sort:'M3 5h10M3 11h7M3 17h4M17 4v16m-4-4 4 4 4-4',
 layers:'m2 7 10-5 10 5-10 5ZM2 12l10 5 10-5M2 17l10 5 10-5',
 list:'M10 5h11M10 12h11M10 19h11M3 4l3 1-3 1m0 5 3 1-3 1m0 5 3 1-3 1',
 wand:'m3 18 12-12 3 3L6 21Zm9-9 3 3M5 3v5M2.5 5.5h5M19 14v6m-3-3h6M19 2v4m-2-2h4',
 warn:'M10 4q2-3 4 0l8 14q1 3-2 3H4q-3 0-2-3ZM12 9v5m0 3v.2',back:'M3 11h12a6 6 0 0 1 0 12h-4M3 11l6-6m-6 6 6 6',link:'M14 3h7v7M21 3 10 14M18 13v6q0 2-2 2H5q-2 0-2-2V8q0-2 2-2h6',
 copy:'M9 9h12v12H9ZM5 15H3V3h12v2',downfile:'M12 2v13m-6-6 6 6 6-6M3 16v5h18v-5',upfile:'M12 16V3M6 9l6-6 6 6M3 16v5h18v-5',
 book:'M12 6c-3-2-6-2-10-1v14c3-1 7-1 10 1 3-2 7-2 10-1V5c-4-1-7-1-10 1v14',
 info:'M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0M12 16v-5m0-3v-.2',flask:'M9 3h6m-5 0v6l-5 9q-1 3 2 3h10q3 0 2-3l-5-9V3m-5 9h8',diamond:'M12 2 21 12 12 22 3 12ZM12 7l3 5-3 5-3-5Z',
};
function icon(name,size=16){return '<svg width="'+size+'" height="'+size+'" viewBox="0 0 24 24" aria-hidden="true" fill="'+(name==='play'?'currentColor':'none')+'" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="'+paths[name]+'"/></svg>'}
function btn(action,label,ic='',cls='',title='',extra=''){return '<button data-do="'+action+'" class="'+cls+'" '+(title?'title="'+esc(title)+'" aria-label="'+esc(title)+'"':'')+' '+extra+'>'+(ic?icon(ic):'')+esc(label)+'</button>'}
let requests=new Map(),seq=0;
function api(op,data={}){
 if(layoutWrite&&!['gameStatus','workshopInfo','covers','workshopDisk','workshopStop','applyFast'].includes(op))
   return layoutWrite.catch(()=>{}).then(()=>api(op,data));
 const request=new Promise((resolve,reject)=>{let id=String(++seq);requests.set(id,{op,resolve,reject});window.chrome.webview.postMessage({id,op,data})});
 return op==='open'?request.then(openResult):request
}
async function openResult(result){
 if(result?.copyUrl){
   const url=result.copyUrl;
   const a=await box(uiT('未能打开默认浏览器'),'<p>'+uiT('请复制网址，在浏览器中打开。管理器不会自动启动 Steam。')+'</p><div class="path">'+esc(url)+'</div>',[['close',uiT('关闭')],['copy',uiT('复制工坊链接'),'gold']]);
   if(a==='copy')await copyText(url,uiT('工坊链接'))
 }
 return result
}
window.chrome.webview.addEventListener('message',e=>{let {id,data,error}=e.data,q=requests.get(id);if(q){requests.delete(id);error?q.reject(Object.assign(Error(uiNative(error)),{native:error,details:data})):q.resolve(data)}});
function dirty(value){window.chrome.webview.postMessage({id:'',op:'dirty',data:{value,auto:autoApplyOn()}})}
let toastTimer;
function notify(msg,bad=false,duration=3000){let el=$('#toast');el.textContent=msg;el.className=bad?'show bad':'show';clearTimeout(toastTimer);toastTimer=setTimeout(()=>el.className='',bad?6500:duration)}
function report(e){$('#veil').hidden=true;notify(e?.message||String(e),true)}
window.onunhandledrejection=e=>report(e.reason);
window.onerror=(s,_,n)=>report(s+uiT('  (行 ')+n+')');
let prefs={},favs=[],labels={},pins=[],rules=[],redo=[],state,M=[],order=[],master=true,profiles=[],hidden=[],active=-1,selected=-1,issues=[],warnings=[],newItems=[],missing=[],undo=[],baseline='',mode='name',drag=-1;
const modKey=m=>m.source+'|'+m.id;
const current=()=>JSON.stringify([master,...order]);
const live=()=>JSON.stringify([state.config.enabled,...indexList(state.config.items.filter(x=>x.enabled))]);
const changed=()=>current()!==live();
const byId=id=>order.find(i=>M[i]?.id===id)??M.findIndex(m=>m.id===id);
function indexList(items){return [...new Set(items.map(x=>M.findIndex(m=>m.id===x.id&&m.source===x.source&&(!(x.workshop||x.workshopId)||(x.workshop||x.workshopId)===m.workshop))).filter(i=>i>=0))]}
const hasMLM=()=>order.some(i=>M[i].id==='ModLaunchManager');
function pin(list){let n=list.findIndex(i=>M[i].id==='ModLaunchManager');if(n>0)list.unshift(list.splice(n,1)[0]);return list}
function change(list,on=master){
 list=pin([...new Set(list)]);
 if(JSON.stringify([on,...list])===current())return;
 resetSelection();undo.push([master,order.slice()]);if(undo.length>100)undo.shift();redo=[];
 master=on;order=list;draw();scheduleLayout()
}
function compare(a,b){
 const A=String(a||'').match(/\d+(\.\d+)*/)?.[0].split('.'),B=String(b||'').match(/\d+(\.\d+)*/)?.[0].split('.');
 if(!A||!B)return 0;
 for(let i=0;i<Math.max(A.length,B.length);i++){let d=(+A[i]||0)-(+B[i]||0);if(d)return d}return 0
}
function validate(){
 resetCompatibility();issues=[];const problems=new Set(),seen=new Set();
 for(let i of order){
  let m=M[i], add=s=>{issues.push({i,s});problems.add(i)};
  if(seen.has(m.id))add(uiT('同时启用了相同 ID 的 MOD'));seen.add(m.id);
  for(let s of modWarnings(m))add(s);
  for(const s of compatibilityNotice(m)){issues.push({i,s,edition:true});problems.add(i)}
  for(let d of m.deps){
   let j=order.find(k=>M[k].id===d.id);
   if(j===undefined){if(!d.optional)add(d.id+(byId(d.id)<0?uiT(' 尚未安装'):uiT(' 未启用')));continue}
   if(order.indexOf(j)>=order.indexOf(i)&&!d.optional)add(uiF('应排在 {0} 之后',d.id));
   if(compare(M[j].version,d.min)<0)add(d.id+uiT(' 至少需要 ')+d.min);
   if(compare(M[j].version,d.max)>0)add(d.id+uiT(' 不能高于 ')+d.max);
  }
 }
 verifyMore(problems);
 return problems
}
function sorted(input,include=false){
 const ahead=Object.create(null);
 for(let j of input)for(let id of M[j].before||[])(ahead[id]??=[]).push(j);

 let out=[],seen=new Set(),visiting=new Set(),loops=false;
 function visit(i){
  if(visiting.has(i)){loops=true;return}if(seen.has(i))return;
  visiting.add(i);let m=M[i];
  for(let d of m.deps.filter(d=>!d.optional)){
    let j=input.find(n=>M[n].id===d.id);if(j===undefined&&include)j=byId(d.id);
    if(j>=0)visit(j)
  }
  for(let k of ahead[m.id]||[])visit(k);
  for(let k of pinnedBefore(i,input))visit(k);
  for(let id of m.after||[]){let k=input.find(n=>M[n].id===id);if(k!==undefined)visit(k)}
  out.push(i);seen.add(i);visiting.delete(i)
 }
 input.forEach(visit);
 if(loops)throw Error(uiT('检测到循环依赖，已保留原顺序。请查看相关 MOD 的前置要求。'));
 return pin(out)
}
function depsFor(i,list=order){
 let set=new Set(),missing=new Set();
 function check(n){if(set.has(n))return;set.add(n);for(let d of M[n].deps)if(!d.optional&&!list.some(k=>M[k].id===d.id)){let j=byId(d.id);j<0?missing.add(d.id):check(j)}}
 check(i);return {extra:[...set].filter(n=>n!==i),missing:[...missing]}
}
function requiredBy(i,all=false){
 let ids=new Set([M[i].id]),out=[];
 do{let prev=out.length;
 for(let n of order)if(i!==n&&!out.includes(n)&&M[n].deps.some(d=>!d.optional&&ids.has(d.id))){out.push(n);if(all)ids.add(M[n].id)}
 if(prev===out.length)break}while(all);
 return out
}
const names=list=>list.map(i=>esc(M[i].name)).join(uiT('、'));
async function toggle(i){
 if(!M[i])return;
 if(i!==selected)focusRow(i);
 if(!order.includes(i)){
   let {extra,missing}=depsFor(i);
   if(missing.length)throw Error(uiT('缺少前置 MOD，请先安装 ')+missing.join(uiT('、')));
   if(extra.length && !await confirmBox(uiT('同时启用前置 MOD？'),uiT('此 MOD 还需要 ')+names(extra)+uiT('。'),uiT('一起启用')))return;
   let insert=sorted([...extra,i]).filter(n=>!order.includes(n));
   if(!await precheck(insert))return;
   change([...order,...insert]);
   $('#on .scroll').scrollTop=i===order[0]?0:1e7;
 }else{
   let remove=requiredBy(i,true);
   if(remove.length&&!await confirmBox(uiT('一起停用关联 MOD？'),uiT('以下 MOD 需要该前置，继续将同时停用它们。<p>')+names(remove)+'</p>',uiT('一起停用')))return;
   let next=order.filter(n=>i!==n&&!remove.includes(n));if(await protect(next))change(next)
 }
}
function place(i,pos){
 if(M[i].id==='ModLaunchManager'&&hasMLM()){notify(uiT('Mod Launch Manager 启用时固定排在首位'));return}
 let next=order.filter(n=>n!==i);next.splice(Math.max(0,pos),0,i);selected=i;change(next);reveal(i)
}
function reveal(i){$('.row[data-i="'+i+'"]')?.scrollIntoView({block:'nearest'})}
function filters(which){
 const opts=[['all',uiT('全部')],['steam',uiT('创意工坊')],['local',uiT('本地')],['duplicates',uiT('重复安装')],['detached',uiT('已退订')],...editionFilters(),['play',uiT('影响玩法')],['other',uiT('不影响玩法')],['new',uiT('新增')],['changes',uiT('最近变动')],['fav',uiT('收藏')],['pin',uiT('已锁定')],['error',uiT('有提示')],['risk',uiT('覆盖风险')]];
 if(which==='off')opts.push(['hidden',uiT('已隐藏')]);
 $('#'+which).innerHTML='<div class="heading">'+icon(which==='off'?'layers':'list',20)+'<h2>'+(which==='off'?uiT('未启用 MOD'):uiT('已启用 MOD'))+'</h2><b class="count"></b><span class="grow"></span>'+
 (which==='off'?btn('gallery','','image','plain galleryBtn',uiT('工坊图库 · 查看 MOD 封面、补图与缓存设置'))+btn('batch',uiT('批量'),'','plain'):btn('sort',uiT('依赖排序'),'wand','plain',uiT('按前置依赖和自定义规则调整加载顺序')))+btn(which+'Menu','','more','plain',uiT('更多操作'))+'</div>'+
  uiT('<div class="filters"><select aria-label="筛选" title="按状态筛选">')+opts.map(x=>'<option value="'+x[0]+'">'+x[1]+'</option>').join('')+uiT('</select><select class="types" title="按 MOD 类型筛选" aria-label="按类型筛选"><option value="">全部类型</option>')+typeNames.map(t=>'<option value="'+t+'">'+uiT(t)+'</option>').join('')+'</select><div class="search">'+icon('search')+uiT('<input type="search" placeholder="搜索 MOD、作者、备注" aria-label="搜索 MOD"></div>')+
 btn('order','','sort','displaySort',uiT('列表显示排序'))+'</div><div class="scroll" data-side="'+which+'"></div>';
}
function visible(which){
 const off=which==='off',panel=$('#'+which),term=panel.querySelector('input').value.toLowerCase().trim(),f=panel.querySelector('select').value;
 let all=off?M.map((m,i)=>i).filter(i=>!order.includes(i)):order;
 let list=all.filter(i=>{
   let m=M[i];
   if(panel.querySelector('.types').value&&!m.kinds.includes(panel.querySelector('.types').value))return false;
   if(off&&!['duplicates','detached','compat','unmatched','expired','outdated','beta','stable','dual','unlisted'].includes(f)&&hidden.includes(modKey(m))!==(f==='hidden'))return false;
   if(f.startsWith('folder:')&&!folders()[+f.slice(7)]?.items.includes(modKey(m)))return false;
   if(term&&!term.split(/\s+/).every(t=>(m.search+' '+String(labels[modKey(m)]||'').toLowerCase()).includes(t)))return false;
   if(['compat','expired','outdated','unmatched','beta','stable','dual','unlisted'].includes(f))return matchesEdition(m,f);
   if(f==='duplicates')return isCopy(i);
   if(f==='detached')return isUnsubscribed(m);
   if(f==='changes')return !!latestChange(i);if(f==='fav')return favs.includes(modKey(m));if(f==='pin')return pins.includes(modKey(m));if(f==='risk')return related(i).some(x=>order.includes(x.a===i?x.b:x.a));
   return f==='steam'?!!m.workshop:f==='local'?!m.workshop:f==='play'?m.gameplay===true:f==='other'?m.gameplay===false:f==='new'?newItems.includes(i):f==='error'?!!(m.warnings.length||compatibility(m).warn||issues.some(x=>x.i===i)):true
 });
 for(let opt of panel.querySelector('.types').options)if(opt.value)opt.textContent=uiT(opt.value)+' · '+all.filter(i=>M[i].kinds.includes(opt.value)).length;
 sortList(list,which);
 let sortButton=panel.querySelector('.displaySort'),sd=displaySort(which);
 sortButton.classList.toggle('sortActive',!atPriority(which));
 sortButton.title=uiT('列表显示排序 · ')+uiT(sortFields[sd.field])+' '+(sd.desc?uiT('降序'):uiT('升序'));
 sortButton.setAttribute('aria-label',sortButton.title);
 panel.querySelector('.count').textContent=list.length===all.length?all.length:list.length+' / '+all.length;
 return list
}
// Original cut-gem emblems for installations without preview art.
const motifs=[
 'M32 5 39 17 45 14 49 21 43 25 43 39 50 47 35 44 32 27 29 44 14 47 21 39 21 25 15 21 19 14 25 17Z M32 45 37 51 32 58 27 51Z',
 'M8 14 16 10 29 15 32 19 37 14 50 10 56 14 54 46 42 47 32 54 22 47 10 46ZM14 17 15 41 25 43 30 47 29 22 24 18ZM50 17 40 18 35 22 34 47 39 43 49 41ZM18 23 26 26 26 29 18 26ZM18 30 26 33 26 36 18 33ZM38 26 46 23 46 26 38 29Z',
 'M38 5 13 36 27 36 22 59 53 24 37 25 46 8ZM14 10 16 15 21 17 16 19 14 24 12 19 7 17 12 15Z M46 40 48 45 53 47 48 49 46 54 44 49 39 47 44 45Z',
 'M7 14 21 27 32 8 43 27 57 14 49 43 15 43ZM32 23 27 32 32 39 37 32ZM15 46H49L46 52H18Z',
 'M21 13 51 20 43 55 13 48ZM32 21 21 31 27 46 42 34ZM8 24 17 17 11 48Z M29 28 27 36 34 33Z',
 'M32 6 37 14 47 11 46 20 57 23 50 32 57 41 46 44 47 53 37 50 32 58 27 50 17 53 18 44 7 41 14 32 7 23 18 20 17 11 27 14ZM32 16 18 25 18 39 32 48 46 39 46 25ZM32 23 40 28 40 36 32 41 24 36 24 28Z',
 'M8 29 19 17 29 21 17 26 14 32 20 38 26 38 34 31 40 34 29 44 17 45 8 36ZM56 35 45 47 35 43 47 38 50 32 44 26 38 26 30 33 24 30 35 20 47 19 56 28ZM32 5 35 11 32 17 29 11ZM32 47 35 53 32 59 29 53Z',
 'M32 7 53 15 49 38 41 49 32 56 23 49 15 38 11 15ZM32 14 18 20 21 36 26 43 32 48 38 43 43 36 46 20ZM32 18 37 30 32 43 27 30Z',
 'M32 7 55 31 32 57 9 31ZM32 16 18 31 32 48 46 31ZM32 21 40 31 32 41 24 31Z',
 'M8 16 26 21 32 28 38 21 56 16 53 39 40 49 32 44 24 49 11 39ZM15 26 19 35 28 36 25 30ZM49 26 39 30 36 36 45 35Z M28 11 32 6 36 11 32 19Z',
 'M10 17 20 12 26 16 32 26 38 16 44 12 54 17 51 28 41 34 49 37 48 46 40 51 34 43 32 54 30 43 24 51 16 46 15 37 23 34 13 28ZM18 19 21 26 29 31 23 21ZM46 19 41 21 35 31 43 26Z',
 'M9 44H17V51H9ZM22 29H30V51H22ZM35 21H43V51H35ZM48 9H56V51H48ZM10 33 9 27 27 11 18 11 18 7 34 7 34 23 30 23 30 15Z'
];
function thumb(m){
 if(m.image)return uiT('<img class="tile" alt="" decoding="async" draggable="false" title="单击选中，双击查看大图" src="')+esc(m.image)+'">';
 let hash=[...m.id].reduce((a,b)=>(a*31+b.charCodeAt(0))>>>0,0);
 let k=/ModLaunchManager/.test(m.id)?0:/lib|translat/i.test(m.id)?1:/FX|Anim/i.test(m.id)?2:/Regent/i.test(m.id)?3:/Card/i.test(m.id)?4:/Config/i.test(m.id)?5:/Link|multiplayer/i.test(m.id)?6:/Compat|Ironclad/i.test(m.id)?7:/DamageMeter/i.test(m.id)?11:hash%12;
 if(!/ModLaunchManager|DamageMeter|ModConfig|CompatLayer/i.test(m.id))k=typeIcon[m.kind]??k;
 let hue=(typeColor[m.kind]+(hash%7-3)*4+360)%360;
 return '<div class="tile emblem" style="--h:'+hue+'"><svg viewBox="0 0 64 64"><circle cx="32" cy="32" r="26" fill="none" stroke="currentColor" stroke-opacity=".34" stroke-dasharray="28 3 2 3 2 3"/><path d="'+motifs[k]+'" fill-rule="evenodd" fill="currentColor"/><path d="M4 12V4H12M52 4H60V12M4 52V60H12M52 60H60V52" stroke="currentColor" opacity=".8" fill="none"/></svg></div>'
}
const version=m=>m.version?(/^v/i.test(m.version)?'':'v')+esc(m.version):'';
function row(i,on,err){
 const m=M[i],n=order.indexOf(i),lock=on&&M[i].id==='ModLaunchManager';
 let action=(on?btn('up','','up','move',uiT('上移一位，按住 Shift 置顶'),n<=+hasMLM()?'disabled':'')+btn('down','','down','move',uiT('下移一位，按住 Shift 置底'),lock||n===order.length-1?'disabled':''):'')+btn('toggle','',on?'minus':'plus','toggle',on?uiT('停用'):uiT('启用'));
 const c=compatibility(m),hint=lock?uiT('Mod Launch Manager 启用时固定排在首位'):uiT('拖动排序，Ctrl 多选，Shift 连选，右键更多操作');
 return '<div tabindex="0" title="'+esc(hint)+'" data-i="'+i+'" class="row '+(lock?'anchored ':'')+(selected===i?'selected ':'')+(isCopy(i)?'duplicateRow ':'')+(isUnsubscribed(m)?'wsRetired ':'')+(err?'error ':'')+(c.warn?'compatRow '+(c.hard?'danger ':'caution ')+c.kind:'')+'" draggable="false">'+
 dragGrip(lock,on,n)+thumb(m)+'<div class="desc">'+
 '<div class="name" title="'+esc([displayModName(m),m.name].filter((v,i,a)=>i===a.indexOf(v)).join(' · '))+'">'+(favs.includes(modKey(m))?icon('star',13):'')+(pins.includes(modKey(m))?icon('pin',13):'')+esc(displayModName(m))+'</div><div class="id" title="'+esc(m.id)+'">'+esc(m.id)+(m.version?' · '+version(m):'')+'</div>'+
 '<div class="tags">'+compatibilityBadge(m)+detachedBadge(m)+duplicateBadge(i)+workshopBadge(m)+tag(m,m.kinds[0])+(m.workshop?state.localOnly?'<span class="source">'+uiT('工坊')+'</span>':btn('item',uiT('工坊'),'steam','wsShort',uiT('打开此 MOD 的创意工坊页面')):uiT('<span class="source">本地</span>'))+(newItems.includes(i)?uiT('<span class="new">新增</span>'):'')+(err&&!isCopy(i)&&(!c.warn||m.warnings.length||issues.some(x=>x.i===i&&!x.edition))?uiT('<span class="issue">请检查</span>'):on&&related(i).some(x=>!mutedPair(x)&&x.level===2&&order.includes(x.a)&&order.includes(x.b))?uiT('<span class="gameplay">覆盖</span>'):'')+sortHint(i,on?'on':'off')+'<small>'+esc(m.author||uiT('作者未注明'))+'</small></div></div><div class="controls">'+action+'</div></div>'
}
function drawDeck(side,problems){
 let list=visible(side),on=side==='on',sc=$('#'+side+' .scroll');
 let empty=M.length===0?uiT('未找到 MOD'):on&&!order.length?uiT('从中间列表添加 MOD'):!on&&order.length===M.length?uiT('所有 MOD 都已启用'):uiT('没有匹配的 MOD');
 sc.innerHTML=list.length?list.map(i=>row(i,on,problems.has(i)||M[i].warnings.length)).join(''):'<div class="empty"><span class="hubCat"></span>'+'<h3>'+empty+'</h3>'+(M.length?btn('reset',uiT('清除筛选')):btn('settings',uiT('打开设置')))+'</div>'
}
function focusRow(i){
 selected=M[i]?i:-1;$$('.row.selected').forEach(el=>el.classList.remove('selected'));$('.row[data-i="'+i+'"]')?.classList.add('selected');details()
}
function clearFocus(){
 resetSelection();
 if(selected!==-1||!$('#detail .roomCover'))focusRow(-1)
}
function roomHome(){
 const hero=uiT('<button type="button" class="hero roomCover" data-do="viewArt" title="放大书房封面" aria-label="放大书房封面"><span class="zoomArt">')+icon('search',15)+uiT('查看大图</span></button>');
 if(!M.length)return hero+uiT('<div class="inset"><h3>尚未发现 MOD</h3><p>')+esc(warnings.join('\n')||uiT('订阅创意工坊 MOD 或将本地 MOD 放入游戏的 Mods 目录后，点击重新扫描。'))+'</p>'+btn('settings',uiT('检查路径'),'gear')+'</div>';
 const s=coverStats(),activeTitle=active===-2?uiT('启动器方案'):profiles[active]?.name||uiT('当前游戏配置');
 const row=(k,ic,t,v,cls='')=>'<button class="roomLink" data-do="'+k+'">'+icon(ic,16)+'<span>'+esc(t)+'</span><b class="'+cls+'">'+esc(v)+'</b><i>›</i></button>';
 let risk=activePairs().filter(x=>x.level===2).length;
 const status=issues.length?issues.length+uiT(' 项提示'):risk?risk+uiT(' 组覆盖'):warnings.length?warnings.length+uiT(' 项扫描提示'):uiT('通过');
 return hero+uiT('<div class="inset homeInset"><div class="detailTop"><div class="kicker">杀戮尖塔 2　')+esc(state.version)+'</div><span class="pill '+(master?'green':'')+'"><i></i>'+(master?uiT('MOD 已开启'):uiT('总开关已关闭'))+'</span></div>'+
 '<h2 class="modTitle" title="'+esc(activeTitle)+'">'+esc(activeTitle)+'</h2>'+
 '<div class="homeCounts"><div><b>'+M.length+uiT('</b>全部 MOD</div><div><b>')+order.length+uiT('</b>已选</div><div><b>')+(M.length-order.length)+uiT('</b>未选</div></div>')+
 '<div class="homeRows">'+row('editions',gameTrack()==='test'?'flask':'diamond',uiT('游戏版本与分支'),trackLabel(gameTrack())+(M.some(m=>compatibility(m).warn)?' · '+M.filter(m=>compatibility(m).warn).length:''),M.some(m=>compatibility(m).warn)?'amber':gameTrack()==='stable'?'green':'')+
 row('gallery','image',uiT('工坊封面'),s.online+' / '+s.all,s.missing?'amber':'green')+
 row('workshopUpdates','downfile',uiT('工坊 MOD 更新'),workshopSummary(),workshopTint())+
 row('audit','shield',uiT('冲突与依赖'),status,issues.length?'red':risk||warnings.length?'amber':'green')+
 (sharedInstalls.size?row('allCopies','copy',uiT('本地与工坊重复'),sharedInstalls.size,'red'):'')+
 row('changedMods','history',uiT('更新与安装记录'),state.changes?.history?.length?state.changes.history[0].total+uiT(' 项变动'):uiT('查看'))+'</div>'+
 (s.missing&&!state.localOnly?'<div class="clientArtTip" '+(coverMeter||clientArtBusy?'hidden':'')+uiT('><span>还缺 ')+s.missing+uiT(' 张工坊图</span>')+btn('clientArtAll',uiT('客户端补图'),'steam','small')+'</div>':'')+
 uiT('<p class="homeTip">单击任意 MOD 查看封面与详情，按 <kbd>Esc</kbd> 回到书房。</p></div>')+
 '<div class="detailFoot homeFoot">'+btn('sets',uiT('我的播放集'),'layers')+btn('ready',uiT('联机前体检'),'friends','gold')+'</div>'
}
function details(){
 let m=M[selected],el=$('#detail');
 if(!m){el.innerHTML=roomHome();return}
 const on=order.includes(selected),alerts=[...modWarnings(m),...issues.filter(x=>x.i===selected&&!x.edition).map(x=>x.s)];
 const pair=(name,val)=>'<div><dt>'+name+'</dt><dd title="'+esc(val)+'">'+esc(val||uiT('未注明'))+'</dd></div>';
 const links=m.deps.map(d=>{let j=byId(d.id),s=d.id+(d.min?' ≥ '+d.min:'')+(d.max?' ≤ '+d.max:'')+(d.optional?uiT('（可选）'):'');return btn('goto',s,j<0?'warn':order.includes(j)?'check':'info',j<0?'red':'',j<0?uiT('未安装'):uiT('查看前置'),'data-index="'+j+'" '+(j<0?'disabled':''))}).join('');
 let dependents=requiredBy(selected);
 el.innerHTML='<div class="selectedArt">'+modHero(selected)+btn('clearFocus',uiT('取消选中'),'close','clearFocus',uiT('取消选中，回到书房 (Esc)'))+'</div>'+
 '<div class="inset"><div class="detailTop"><div class="kicker">'+(m.workshop?uiT('STEAM 创意工坊'):uiT('本地 MOD'))+'</div><span class="pill '+(on?'green':'')+'"><i></i>'+(on?uiF('已启用 · 第 {0} 位',order.indexOf(selected)+1):newItems.includes(selected)?uiT('新增 · 未写入配置'):uiT('未启用'))+'</span></div>'+
 '<h2 class="modTitle" title="'+esc(m.name)+'">'+esc(displayModName(m))+'</h2><div class="identity">'+esc(m.id)+'</div>'+workshopDates(m)+detachedDetails(m)+duplicateDetails(selected)+compatibilityDetails(m)+decorate(m,selected)+
 '<dl>'+pair(uiT('作者'),m.author)+pair(uiT('版本'),m.version)+pair(uiT('影响玩法'),m.gameplay==null?uiT('未注明'):m.gameplay?uiT('是'):uiT('否'))+pair(m.workshop?uiT('创意工坊 ID'):uiT('安装来源'),m.workshop||uiT('本地目录'))+'</dl>'+ 
 (alerts.length?'<p class="red">'+esc([...new Set(alerts)].join('\n'))+'</p>':'')+
 uiT('<h3>简介</h3><p class="description">')+esc(m.description||uiT('作者没有提供简介。'))+'</p>'+
 (m.workshop&&(m.online?.title||subscription(m)?.title||workshopFacts.has(m.workshop))?uiT('<details><summary>创意工坊详情</summary><h3>')+esc(itemTitle(m))+'</h3><p>'+esc(m.online?.description||'')+'</p></details>':'')+
 uiT('<h3>前置 MOD <small>')+m.deps.length+'</small></h3><div class="chips">'+(links||uiT('<span class="sub">无前置要求</span>'))+'</div>'+
 (dependents.length?uiT('<h3>依赖此 MOD <small>')+dependents.length+'</small></h3><div class="chips">'+dependents.map(n=>btn('goto',M[n].name,'','','','data-index="'+n+'"')).join('')+'</div>':'')+
 (groupsOf(m).length?uiT('<h3>文件夹</h3><p>')+esc(groupsOf(m).map(g=>g.name).join(uiT('、')))+'</p>':'')+
 uiT('<h3>本地位置</h3><p class="path">')+esc(m.path)+uiT('</p><div class="sub">文件更新于 ')+esc(m.updated)+'　·　'+humanBytes(m.bytes)+'</div></div>'+
 '<div class="detailFoot">'+btn('dir',uiT('目录'),'folder')+(state.localOnly?'':m.workshop?btn('item',uiT('Steam 工坊'),'link','',uiT('在浏览器中打开此 MOD 的创意工坊页面（Shift + W）')):btn('shopSearch',uiT('工坊搜索'),'search'))+btn('toggle',on?uiT('停用'):uiT('启用'),on?'minus':'plus',on?'':'gold')+'</div>';
 watchHero(selected);if(!m.image)showProgress()
}
function draw(){
 paintGameAction();
 let problems=validate();
 $('#playlist').innerHTML=uiT('<option value="-1">当前游戏配置</option>')+(state.config.hasPlan?uiT('<option value="-2">启动器方案</option>'):'')+setOrder().map(i=>'<option value="'+i+'">'+(profiles[i].favorite?'★ ':'')+esc(profiles[i].name)+'</option>').join('');
 $('#playlist').value=active;
 $('#metrics').textContent=M.length+uiT(' 个 MOD  ·  ')+order.length+uiT(' 个已选');
 $('#metrics').title=uiT('杀戮尖塔 2  ')+releaseCaption();paintEdition();
 drawDeck('off',problems);drawDeck('on',problems);
 if(selected>=0&&!$('.row[data-i="'+selected+'"]')){resetSelection();selected=-1}
 highlightSelection();details();
 const c=changed(),s=$('#status'),warn=issues.length+warnings.length;
 let hi=activePairs().filter(p=>p.level===2).length;
 s.className=warn||sharedInstalls.size?'red':hi?'amber':'green';
 s.innerHTML=icon(warn||hi||sharedInstalls.size?'shield':'ok',18)+uiT('冲突检查 <b>')+(sharedInstalls.size?uiT('重复')+' '+sharedInstalls.size:warn?language==='en'&&warn===1?'1 alert':warn+uiT(' 项提示'):hi?hi+uiT(' 组覆盖'):uiT('正常'))+'</b>';
 s.title=uiT('检查冲突、依赖和资源覆盖 · ')+M.length+uiT(' 个 MOD');
 $('#playlist').classList.toggle('edited',current()!==baseline&&c);
 $('#save').classList.toggle('unsaved',current()!==baseline&&c);
 $('#master').className=master?'enabled':'';$('#master').setAttribute('aria-checked',master);
 $('#master').innerHTML=uiT('<span></span>MOD 总开关');
 $('#save').title=active<0?uiT('另存当前配置为播放集 (Ctrl+S)'):uiT('更新当前播放集 (Ctrl+S)');
 paintLayout()
}
function adopt(data){
 clearTimeout(layoutTimer);layoutError='';
 const sameGame=state?.game===data.game&&state?.settings===data.settings;
 const priorMod=sameGame&&M[selected]?identity(M[selected]):'';
 resetSelection();state=data;M=data.mods;workshopDetached=new Set(data.detached||[]);
 if(data.localOnly){
    const launch=$('footer [data-do=launch]')||$('footer [data-do=startupInfo]');
    launch.dataset.do='startupInfo';launch.innerHTML=icon('info',17)+uiT('启动诊断');launch.title=uiT('本地模式');
    for(const elem of $$('footer [data-do=authoring]'))elem.hidden=true
 }
 indexDuplicates();warnings=scanNotices();setArt(data.cover);
 setCovers(data.covers);
 profiles=Array.isArray(data.prefs.profiles)?data.prefs.profiles.filter(valid):[];
 prefs=data.prefs||{};
 favs=Array.isArray(prefs.favs)?prefs.favs:[];
 labels=prefs.labels&&typeof prefs.labels==='object'?prefs.labels:{};
 pins=Array.isArray(prefs.pins)?prefs.pins:[];
 rules=Array.isArray(prefs.rules)?prefs.rules:[];
 redo=[];tagMods();
 hidden=Array.isArray(data.prefs.hidden)?data.prefs.hidden:[];
 newItems=M.map((m,i)=>i).filter(i=>!data.config.items.some(x=>modKey(x)===modKey(M[i])));
 missing=data.config.items.filter(x=>!M.some(m=>modKey(m)===modKey(x)));
 active=-1;master=data.config.enabled;order=indexList(data.config.items.filter(x=>x.enabled));
 selected=priorMod?M.findIndex(m=>identity(m)===priorMod):-1;
 undo=[];baseline=current();
 for(let side of ['on','off'])filters(side);fillGroups();
 draw();if(priorMod&&selected>=0)reveal(selected);$('#veil').hidden=true;planCovers();workshopAfterScan()
}
const modal=$('#modal'),pop=$('#popup');
function box(title,content,actions=[['close',uiT('关闭'),'']],input=false){
 if(modal.open)modal.close();
 modal.className='';
 modal.classList.toggle('roomy',content.includes('data-room'));
 modal.classList.toggle('illustrated',content.includes('data-portrait'));
 modal.innerHTML='<div class="modalTitle"><h2>'+esc(title)+uiT('</h2><button data-choice="close" aria-label="关闭">')+icon('close',20)+'</button></div><div class="modalBody">'+content+'</div><div class="modalFoot">'+actions.map(([k,l,c])=>'<button data-choice="'+k+'" class="'+(c||'')+'">'+esc(l)+'</button>').join('')+'</div>';
 return new Promise(resolve=>{
   function end(v){modal.onclick=modal.oncancel=modal.onkeydown=null;modal.close();resolve(v)}
   modal.onclick=e=>{let b=e.target.closest('[data-choice]');if(b&&!b.disabled)end(b.dataset.choice)};
   modal.oncancel=e=>{e.preventDefault();end('close')};
   modal.onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing&&input&&e.target.tagName==='INPUT'){e.preventDefault();end('yes')}};
   if(modal.querySelector('.categories')){
    let n=1000;
    for(let c of modal.querySelectorAll('.categories input'))c.onchange=()=>{if(c.checked)c.dataset.added=String(++n)}
   }
   modal.showModal();modal.querySelector('.modalBody').scrollTop=0;if(input){let el=$('#field');el.focus();el.select()}
 })
}
async function confirmBox(title,html,ok=uiT('确定')){
 const mood=/放弃|删除|停用|还原|缺|失败|冲突|危险|移出|忽略|discard|delete|disable|restore|missing|fail|conflict|risk|remove|ignore|破棄|削除|無効|復元|不足|失敗|競合|危険|除外|無視/i.test(title)?'fierce':'shy';
 return (await box(title,'<div class="confirmation" data-portrait><div class="face '+mood+'"></div><div>'+html+'</div></div>', [['close',uiT('取消')],['yes',ok,'primary']]))==='yes'}
async function ask(title,value){
 let result=await box(title,uiT('<label>播放集名称<input id="field" maxlength="48" placeholder="输入名称" value="')+esc(value)+'"></label>',[['close',uiT('取消')],['yes',uiT('保存'),'gold']],true);
 if(result!=='yes')return null;
 let name=$('#field').value.trim();
 if(!name||reservedTitle(name))throw Error(uiT('请填写有效的播放集名称'));
 return name
}
function menu(el,options,ev=null){
 if(state?.localOnly)options=options.filter(x=>!x||!['managerUpdates','workshopUpdates','authoring','subs','covers'].includes(x[0]));
 pop.innerHTML=options.map(x=>x?btn(x[0],x[1],x[2]||'',x[3]||''):'<hr>').join('');
 pop.hidden=false;
 let r=el.getBoundingClientRect(),x=ev?.clientX??r.left,y=ev?.clientY??r.bottom+6;
 if(y+pop.offsetHeight>innerHeight-6)y=(ev?.clientY??r.top)-pop.offsetHeight-6;
 pop.style.cssText='top:'+Math.max(6,y)+'px;left:'+Math.min(x,innerWidth-pop.offsetWidth-8)+'px'
}

async function settingsBox(){
 let lines=[[uiT('游戏目录'),state.game,'game'],[uiT('游戏配置'),state.settings,'settings'],[uiT('工坊目录'),state.workshops.join('\n')],[uiT('管理器数据'),state.home,'home']];
 let ans=await box(uiT('设置'),'<div class="sub">阿九的尖塔Mod管理器 v'+esc(MANAGER_VERSION)+'　·　'+uiT('杀戮尖塔 2')+' '+esc(releaseCaption())+'</div>'+(state.alternateData?'<p class="amber">'+uiT('原数据目录不可写，已使用备用数据目录。原目录中的资料保持原样。')+'</p>':state.alternateLoader||state.alternateView?'<p class="sub">'+uiT('已自动切换界面缓存目录，管理器资料仍在原处。')+'</p>':'')+autoApplySetting()+startupChoice()+(state.localOnly?'':updateSettingRow()+workshopSetting())+'<div class="setting"><div><h3>'+uiT('界面语言')+'</h3></div>'+choice('language',languages[language],'','globe')+'</div>'+lines.map(([l,v,k])=>'<div class="setting"><div><h3>'+l+'</h3><div class="path">'+esc(v||uiT('未找到'))+'</div></div>'+(k?'<button data-choice="'+k+'">'+(k==='home'?uiT('打开'):uiT('更改'))+'</button>':'')+'</div>').join('')+
 (state.localOnly?'':uiT('<div class="setting"><div><b>后台读取工坊资料</b><p class="sub">按编号读取公开名称、时间、封面和标签。通常 12 小时后刷新，关闭后仍可手动读取。</p></div>')+choice('autoCovers',prefs.autoCovers===false?uiT('已关闭'):uiT('已开启'),prefs.autoCovers===false?'':'gold')+'</div>'+
 uiT('<div class="setting"><div><b>连接 Steam 后自动补全缺图</b><p class="sub">先用公开资料和缓存。连接客户端后再查询缺图，Steam 可能短暂显示游戏运行中。</p></div>')+choice('clientAuto',prefs.clientAuto===true&&prefs.autoCovers!==false?uiT('已开启'):uiT('已关闭'),prefs.clientAuto===true&&prefs.autoCovers!==false?'gold':'')+'</div>')+uiT('<p class="sub">游戏配置请选对应账号的 settings.save。按 F5 重新扫描，Ctrl+S 保存播放集，Ctrl+Z 撤销，按住 Shift 点击排序箭头可置顶或置底。</p>'),[['art',uiT('更换封面')],['auto',uiT('恢复自动检测')],['close',uiT('完成'),'gold']]);
 if(state.localOnly&&['autoCovers','clientAuto'].includes(ans))return startupReport();
 if(ans==='startupInfo')return startupReport();
 if(ans==='managerLocation')return api('managerLocation');
 if(ans==='manager'){await managerUpdates();return}
 if(ans==='workshopUpdates'){await workshopPanel();return}
 if(ans==='language'){await selectLanguage();return settingsBox()}
 if(ans==='autoApply'){
    clearTimeout(layoutTimer);
    if(layoutTask)await layoutTask;
    await persist(profiles,hidden,{autoApply:!autoApplyOn()});
    paintLayout();if(autoApplyOn()&&changed())scheduleLayout();
    return settingsBox()
 }
 if(ans==='autoCovers'){await persist(profiles,hidden,{autoCovers:prefs.autoCovers===false,clientAuto:false});planCovers();return settingsBox()}
 if(ans==='clientAuto'){
   const enable=prefs.clientAuto!==true||prefs.autoCovers===false;
   await persist(profiles,hidden,{clientAuto:enable,...(enable?{autoCovers:true}:{})});
   if(enable&&coverStats().missing){clearTimeout(autoTimer);await clientArtwork('',true,false,true);if(coverMessage)notify(coverMessage,true)}
   return settingsBox()
 }
 if(ans==='art')return artwork();if(ans==='home')return openFolder('home');
 if(ans==='close'||!await mayLeave())return;
 let data=await api('browse',{kind:ans});if(data)adopt(data)
}
async function history(){
 let list=await api('history');
 let content=uiT('<p class="sub">每次应用或还原前会自动备份。还原时仅替换 MOD 配置和已备份的启动器方案，保留当前画面、音量和按键设置。</p>');
 content+=list.map((m,i)=>'<div class="setting"><div><b>'+esc(m.time)+'</b><br><small>'+(m.enabled?uiT('已启用 ')+m.count+' / '+m.total:uiT('总开关关闭'))+(m.hasPlan?uiT('　含启动器方案'):'')+'</small></div><button data-choice="'+i+uiT('">还原</button></div>')).join('')||uiT('<p>还没有备份。</p>');
 let a=await box(uiT('备份与还原'),content,[['dir',uiT('打开备份目录')],['close',uiT('关闭'),'gold']]);
 if(a==='dir')return openFolder('backups');
 if(!list[a])return;
 if(await confirmBox(uiT('还原 MOD 配置？'),uiT('将还原至 ')+esc(list[a].time)+uiT('，未保存的调整会被放弃。'),uiT('确认还原'))){
  adopt(await api('restore',{revision:state.config.revision,key:list[a].key}));notify(uiT('已还原 MOD 配置'))
 }
}

let gamePoll=0,gameProbe=false,gameTransition='',gameDeadline=0,launchRequested=false;
function paintGameAction(){
 const el=$('#gameAction');if(!el||!state||state.localOnly)return;
 const stopping=gameTransition==='closing',pending=!!gameTransition||launchRequested;
 const text=uiT(stopping?'等待退出':pending?'正在启动':state.running?'关闭游戏':'启动游戏');
 el.dataset.do=state.running?'closeGame':'launch';
 el.disabled=pending;
 el.classList.toggle('closingGame',!!state.running);
 el.innerHTML=icon(state.running?'close':'play',17)+esc(text);
 el.title=state.running?uiT('请求当前游戏正常退出，不会关闭 Steam。'):text;
 el.setAttribute('aria-label',text)
}
function gameStatus(running){
 if(!state||state.localOnly)return;
 const prior=state.running;state.running=!!running;
 if(gameTransition&&((gameTransition==='closing')!==state.running||Date.now()>=gameDeadline)){
   if(gameTransition==='closing')notify(state.running?uiT('游戏仍在运行，请在游戏窗口确认退出。'):uiT('游戏已退出。'),state.running);
   else if(!state.running)notify(uiT('还未检测到游戏进程，请检查 Steam 的启动提示。'),true);
   gameTransition=''
 }
 if(prior!==state.running||$('#gameAction').disabled!==!!gameTransition)paintGameAction();
 if(prior!==state.running){
   paintLayout();
   if(!state.running&&changed())scheduleLayout()
 }
}
// Independent of Workshop sync, including when automatic checks are switched off.
async function pollGame(){
 clearTimeout(gamePoll);
 if(gameProbe)return;
 if(state&&!state.localOnly&&state.game&&(!document.hidden||gameTransition)){
  gameProbe=true;const snapshot=state,transition=gameTransition;
  try{let running=await api('gameStatus');if(snapshot===state&&transition===gameTransition&&typeof running==='boolean')gameStatus(running)}
  catch{}finally{gameProbe=false}
 }
 gamePoll=setTimeout(pollGame,gameTransition?1000:3500)
}
async function startGame(){
 await api('launch');
 gameTransition='starting';gameDeadline=Date.now()+25000;
 paintGameAction();pollGame();notify(uiT('启动请求已发送至 Steam'))
}
async function closeRunningGame(){
 if(gameTransition)return;
 const token=await api('gameWindow');
 if(!token){gameStatus(false);return notify(uiT('游戏已退出。'))}
 if(!await confirmBox(uiT('关闭《杀戮尖塔 2》？'),uiT('<p>请先保存进度。联机时退出会断开连接。管理器只请求游戏正常退出，不会强制结束进程或关闭 Steam。</p>'),uiT('关闭游戏')))return;
 if(!await api('closeGame',{token,confirm:true})){gameStatus(false);return notify(uiT('游戏已退出。'))}
 gameTransition='closing';gameDeadline=Date.now()+13000;
 paintGameAction();pollGame();notify(uiT('已请求关闭，请留意游戏内的退出提示。'))
}
async function apply(launch=false){
 if(autoApplyOn()){
    if(await flushLayout(true)&&launch)await startGame();
    return
 }
 if(!state.config.revision||!state.game||!M.length){if(launch&&!changed())return startGame();return settingsBox()}
 const sync=master&&hasMLM()&&state.config.hasPlan;
 let extra=newItems.filter(i=>!order.includes(i)),before=indexList(state.config.items.filter(x=>x.enabled)),enable=order.filter(i=>!before.includes(i)),disable=before.filter(i=>!order.includes(i));
 let html='<strong>'+(master?uiT('启用 ')+order.length+uiT(' 个 MOD · 停用 ')+(M.length-order.length)+uiT(' 个'):uiT('关闭 MOD 总开关，保留所选列表'))+'</strong>'+
 (enable.length?uiT('<p>将启用　')+names(enable)+'</p>':'')+(disable.length?uiT('<p>将停用　')+names(disable)+'</p>':'')+
 (extra.length?uiT('<p class="amber">以下新增项目将记为未启用<br>')+names(extra)+'</p>':'')+
 uiT('<p>将按右侧顺序更新游戏的 MOD 配置')+(sync?uiT('，并同步 Mod Launch Manager 的启动方案'):'')+uiT('。写入前会自动备份。</p>')+
 (issues.length?uiT('<p class="red">发现 ')+issues.length+uiT(' 项依赖、版本或文件提示，请先检查。</p>')+reportHtml():'');
 let severe=activePairs().filter(p=>p.level>=2);
 if(severe.length)html+=uiT('<p class="amber">有 ')+severe.length+uiT(' 组资源覆盖风险。可在“冲突检查”中查看文件明细。</p>');
 if(!await confirmBox(uiT('确认应用更改'),html,launch?uiT('应用并启动'):uiT('确认应用')))return;
 let keep=active;
 let data=await api('apply',{revision:state.config.revision,enabled:master,order});
 adopt(data);
 let saved=keep>=0&&profiles[keep];
 if(saved&&JSON.stringify([saved.enabled,...pin(available(saved))])===current()){active=keep;draw()}
 notify(uiT('配置已应用，原配置已备份')+(saved&&active<0?uiT('。原播放集未覆盖'):''));
 if(launch)await startGame()
}
function jump(i){
 if(!M[i])return;
 let s=order.includes(i)?'on':'off';$('#'+s+' input').value='';$('#'+s+' .types').value='';$('#'+s+' select').value=s==='off'&&hidden.includes(modKey(M[i]))?'hidden':'all';drawDeck(s,validate());focusRow(i);reveal(i)
}
async function act(a,el,e={}){
 if(state?.localOnly&&['client','shopSearch','launch','item','authoring','clientArt','clientArtAll','fetchArt','resubscribe','covers','subs'].includes(a))return startupReport();
 let row=el.closest('.row'),i=row?+row.dataset.i:selected;
 switch(a){
 case 'toggle':resetSelection();return toggle(i);
 case 'up':case 'down':resetSelection();return place(i,e.shiftKey?(a==='up'?0:order.length):order.indexOf(i)+(a==='up'?-1:1));
 case 'first':case 'last':return place(i,a==='first'?0:order.length);
 case 'goto':return jump(+el.dataset.index);
 case 'language':return selectLanguage();
 case 'settings':return settingsBox();
 case 'startupInfo':return startupReport();
 case 'managerUpdates':return managerUpdates();
 case 'editions':return editionPanel();
 case 'workshopUpdates':return workshopPanel();
 case 'resubscribe':if(M[i]?.workshop)return steamItem('subscribe',[M[i].workshop]);return;
 case 'covers':return refreshCovers();
 case 'copies':return duplicateBox(i);
 case 'allCopies':return duplicateBox();
 case 'gallery':return gallery();
 case 'dir':return openFolder('mod');
 case 'client':return api('open',{kind:a,index:i});
 case 'shopSearch':return api('open',{kind:'shopSearch',index:i});
 case 'item':return api('open',{kind:'workshop',index:i});
 case 'share':return sharing();
 case 'quickShare':return quickShare();
 case 'sets':return library();
 case 'save':case 'new':case 'rename':return writeProfile(a==='new',a==='rename');
 case 'more':return menu(el,[['sets',uiT('管理我的播放集'),'layers'],['new',uiT('另存为新播放集'),'plus'],...(active>=0?[['rename',uiT('重命名')],['delete',uiT('删除播放集'),'','red']]:[]),null,['undo',uiT('撤销上次调整'),'back'],['redo',uiT('重做'),'reload'],['revert',uiT('回到游戏配置'),'reload']]);
 case 'delete':
   if(active<0||!await confirmBox(uiT('删除播放集？'),uiT('仅删除本机播放集“')+esc(profiles[active].name)+uiT('”，不改动游戏文件。'),uiT('删除')))return;
   await persist(profiles.filter((_,n)=>n!==active));active=-1;baseline=live();draw();return;
 case 'revert':return useProfile(-1);
 case 'master':change(order,!master);return;
 case 'apply':return apply();
 case 'closeGame':return closeRunningGame();
 case 'launch':
  if(gameTransition||launchRequested)return;
  launchRequested=true;paintGameAction();
  try{
  if(await api('gameStatus')===true){gameStatus(true);return notify(uiT('游戏正在运行，可点击「关闭游戏」。'))}
  if(!await workshopBeforeLaunch())return;
  if(autoApplyOn()){
   if(!await flushLayout(true))return
  }else if(changed()||newItems.length||hasMLM()&&state.config.planDiff){
   let ans=await box(uiT('启动游戏'),changed()?uiT('当前调整尚未应用。选择直接启动时，游戏沿用磁盘中的配置。'):uiT('检测到新增 MOD 或启动器方案差异。直接启动将由游戏和已有启动器处理。'),[['close',uiT('取消')],['now',uiT('直接启动')],['sync',uiT('应用并启动'),'primary']]);
   if(ans==='sync')return await apply(true);if(ans!=='now')return
  }
  if(!changed()&&master&&issues.some(x=>x.edition)&&!await confirmBox(uiT('已启用的 MOD 有版本冲突'),issues.filter(x=>x.edition).map(x=>'<p>'+esc(M[x.i].name)+' · '+esc(x.s)+'</p>').join(''),uiT('直接启动')))return;
  return await startGame();
  }finally{launchRequested=false;paintGameAction()}
 case 'history':return history();
 case 'status':case 'audit':return reportBox();
 case 'files':return menu(el,[['open-game',uiT('游戏目录'),'folder'],['open-mods',uiT('本地 MOD 目录'),'folder'],['open-settings',uiT('游戏配置目录'),'folder'],['open-logs',uiT('游戏日志'),'folder'],['open-home',uiT('管理器数据'),'folder']]);
 case 'refresh':return refreshWithEdits();
 case 'order':return sortMenu(el);
 case 'clearFocus':return clearFocus();
 case 'viewArt':return viewArt();
 case 'fetchArt':if(M[i]?.workshop)return refreshCovers(M[i].workshop);return;
 case 'refreshDates':return refreshDates(i,el);
 case 'clientArt':if(M[i]?.workshop)return clientArtwork(M[i].workshop);return;
 case 'clientArtAll':return clientArtwork();
 case 'modPhoto':return seeModImage(i);
 case 'multiMenu':return selectionMenu(el);
 case 'changedMods':return changesBox();
 case 'diagnosis':return diagnose();
 case 'priorities':return sortRulesBox();
 case 'selectOff':return selectVisible('off');
 case 'selectOn':return selectVisible('on');
 case 'art':return artwork();
 case 'groups':return editGroups();
 case 'authoring':return creator(-1);
 case 'localList':return folderScan('local');
 case 'subs':return refreshSubscriptions();
 case 'offMenu':return menu(el,[['gallery',uiT('工坊图库'),'image'],['hideView',uiT('查看已隐藏的 MOD')],['hiddenReset',uiT('取消全部隐藏')],['resetOff',uiT('清除搜索和筛选')]]);
 case 'onMenu':return menu(el,[['selectOn',uiT('全选筛选结果'),'check'],['diagnosis',uiT('故障排查'),'search'],['undo',uiT('撤销上次调整'),'back'],['redo',uiT('重做'),'reload'],['sort',uiT('按依赖排序'),'wand'],['priorities',uiT('自定义加载顺序'),'sort'],['check',uiT('冲突与依赖检查'),'ok'],['fix',uiT('补齐前置并排序'),'wand'],['ready',uiT('联机前体检'),'friends'],['multi',uiT('生成联机播放集'),'link'],null,['disableAll',uiT('全部停用'),'minus'],['disableView',uiT('停用筛选结果'),'minus']]);
 case 'check':return reportBox();
 case 'batch':return menu(el,[['selectOff',uiT('全选筛选结果'),'check'],['groups',uiT('文件夹管理'),'folder'],['enableView',uiT('启用筛选结果'),'plus'],['hideViewAll',uiT('隐藏筛选结果')],['hiddenReset',uiT('取消全部隐藏')]]);
 case 'reset':case 'resetOff':{let panel=el.closest('.deck')||$('#off');panel.querySelector('select').value='all';panel.querySelector('input').value='';panel.querySelector('.types').value='';draw();return}
 case 'hideView':$('#off select').value='hidden';$('#off .types').value='';$('#off input').value='';draw();return;
 case 'hide':{let k=modKey(M[i]);await persist(profiles,hidden.includes(k)?hidden.filter(t=>t!==k):[...hidden,k]);draw();return}
 case 'hideViewAll':await persist(profiles,[...new Set([...hidden,...visible('off').map(i=>modKey(M[i]))])]);draw();return;
 case 'hiddenReset':await persist(profiles,[]);$('#off select').value='all';draw();return;
 case 'sort':{
    let next=sorted(order);
    if(next.join()===order.join())return notify(uiT('当前顺序已满足已安装的前置顺序'));
    change(next);notify(uiT('已按前置要求和顺序规则调整，可按 Ctrl+Z 撤销'));return
 }
 case 'disableAll':case 'disableView':{
    let remove=new Set(a==='disableAll'?order:visible('on'));
    for(let i of [...remove])for(let n of requiredBy(i,true))remove.add(n);
    if(remove.size&&await protect(order.filter(n=>!remove.has(n)))&&await confirmBox(uiT('批量停用'),uiT('将停用 ')+remove.size+uiT(' 个 MOD，包括依赖这些项目的已启用 MOD。'),uiT('停用')))change(order.filter(i=>!remove.has(i)));return
 }
 case 'enableView':return toggleBatch(visible('off'),true);
 case 'undo':case 'redo':return stepHistory(a==='undo');
 default:
   if(a.startsWith('open-'))return openFolder(a.slice(5));
   if(a.startsWith('sort-')){mode=a.slice(5);drawDeck('off',validate());return}
   return extraAction(a,el,e,i)
 }
}
function boot(){
 setLanguageLabels();
 window.addEventListener('focus',pollGame);
 document.addEventListener('visibilitychange',pollGame);
 gamePoll=setTimeout(pollGame,1800);
 $$('[data-icon]').forEach(el=>el.insertAdjacentHTML('afterbegin',icon(el.dataset.icon,17)));
 document.addEventListener('click',e=>{
   const button=e.target.closest('[data-do]'),row=e.target.closest('.row');
   pop.hidden=true;
   if(button){act(button.dataset.do,button,e).catch(report);return}
   if(row){if(e.ctrlKey||e.shiftKey)return pickRow(+row.dataset.i,row.closest('.deck').id,e.shiftKey);resetSelection();focusRow(+row.dataset.i);return}
   if(e.target.matches('.scroll,.deck .empty,.deck .heading,.heading .grow'))clearFocus()
 });
 document.addEventListener('contextmenu',e=>{
   e.preventDefault();
   let r=e.target.closest('.row');if(!r)return;
   let i=+r.dataset.i;focusRow(i);
   if(selection.has(i)&&selection.size>1)return selectionMenu(r,e);
   resetSelection();rowMenu(r,i,e)
 });
 $('.brand').onkeydown=e=>{if(e.key==='Enter'||e.key===' ')act('about',$('.brand'))};
 $('#playlist').onchange=e=>useProfile(+e.target.value);
 document.addEventListener('input',e=>{
   let deck=e.target.closest('.deck');if(!deck)return;
   resetSelection();drawDeck(deck.id,validate());deck.querySelector('.scroll').scrollTop=0;
   if(selected>=0&&!$('.row[data-i="'+selected+'"]'))clearFocus()
 });
 document.addEventListener('dblclick',e=>{let r=e.target.closest('.row');if(!r||e.ctrlKey||e.shiftKey||e.target.closest('button'))return;if(e.target.matches('img.tile'))return seeModImage(+r.dataset.i).catch(report);toggle(+r.dataset.i)});
 document.addEventListener('keydown',e=>{
   if(modal.open||!state||!$('#veil').hidden||e.defaultPrevented||!(e.target instanceof Element))return;
   if(e.key==='Escape'&&!e.isComposing){
    if(e.target.matches('input,textarea')&&e.target.value)return;
    e.preventDefault();clearFocus();return
   }
   let r=e.target.closest('.row');
   if(r&&e.key==='Enter'&&!e.target.closest('button'))return toggle(+r.dataset.i);
   if(r&&!e.ctrlKey&&!e.altKey&&!e.shiftKey&&['ArrowUp','ArrowDown'].includes(e.key)){
     e.preventDefault();const target=e.key==='ArrowUp'?r.previousElementSibling:r.nextElementSibling;
     if(target?.matches('.row')){resetSelection();target.focus({preventScroll:true});focusRow(+target.dataset.i);reveal(selected)}
     return
   }
   if(e.key==='F5'){e.preventDefault();return act('refresh',$('header'))}
   if(e.ctrlKey){let k=e.key.toLowerCase();
     if(k==='f'){e.preventDefault();$('#off input').focus()}
     if(k==='s'){e.preventDefault();writeProfile(false)}
     if(['y','z'].includes(k)&&!e.target.matches('input')){e.preventDefault();act(k==='y'||e.shiftKey?'redo':'undo',$('header'))}
   }
 });
 bindModDrag();
 api('scan').then(data=>{adopt(data);showLocationAdvice(data.integrity);if(data.alternateData)notify(uiT('原数据目录不可写，已使用备用数据目录。原目录中的资料保持原样。'),false,7600);startManagerChecks().catch(()=>{})}).catch(report)
}

