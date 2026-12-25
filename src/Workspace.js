// Local library, sorting, collections and row commands.
const humanBytes=b=>b>=1073741824?(b/1073741824).toFixed(2)+' GB':b>=1048576?(b/1048576).toFixed(1)+' MB':b>1023?Math.ceil(b/1024)+' KB':b+' B';
const later=()=>new Promise(r=>setTimeout(r,0));
let working=false;
async function job(msg,op,data={}){
 if(working)throw Error(uiT('请等待上一项操作完成'));
 const veil=$('#veil');working=true;veil.querySelector('p').textContent=msg;veil.hidden=false;
 try{return await api(op,data)}finally{working=false;veil.hidden=true}
}
function setArt(picture){
 state.cover=picture||'';
 if(state.cover.startsWith('data:image/jpeg;base64,'))document.documentElement.style.setProperty('--illustration','url("'+state.cover+'")');
 else document.documentElement.style.removeProperty('--illustration')
}
async function artwork(){
 while(true){
 let ans=await box(uiT('书房封面'),uiT('<div data-room class="hero about"></div><p class="sub">未选中 MOD 时左侧显示书房封面，选中后自动显示对应的 MOD 封面。图片只在本机使用。支持 PNG、JPG、BMP，推荐 1920 × 1088 或相近比例，管理器会保留原图。</p>'),[['close',uiT('完成')],...(state.cover?[['reset',uiT('恢复书房封面')]]:[]),['pick',uiT('选择图片'),'gold']]);
 if(ans==='close')return;
 if(ans==='reset'&&!await confirmBox(uiT('恢复书房封面？'),uiT('移除管理器中的自定义封面副本，保留你的原图。'),uiT('恢复')))continue;
 let data=await api(ans==='pick'?'coverPicker':'resetArt');
 if(data!==null)setArt(data)
 }
}
async function viewArt(){
 if(M[selected])return seeModImage(selected);
 let res=box(uiT('阿九的书房'),'<div class="artView" data-room></div>',[['close',uiT('关闭')],['replace',uiT('管理器封面设置'),'gold']]);
 modal.classList.add('lightbox');
 if(await res==='replace')return artwork()
}
async function manageLocal(action,i){
 if(action==='install'){
  const a=await box(uiT('安装与识别本地 MOD'),uiT('<div class="intro"><span class="hubCat"></span><div><strong>选择文件来源</strong><p class="sub">扫描时只读取清单和文件信息。安装到游戏的 Mods 子目录，不覆盖已有内容。</p></div></div><div class="pickSource">')+
   choice('zip',uiT('选择单个 MOD 的 ZIP 包'),'','downfile')+choice('external',uiT('从其他文件夹识别 MOD'),'','search')+choice('local',uiT('查看游戏 Mods 文件夹 · ')+(state.localCandidates||0)+uiT(' 个待检查文件'),'','folder')+choice('vault',uiT('还原已移出的 MOD'),'','history')+'</div>',[['close',uiT('取消')]]);
  if(a==='close')return;
  if(a==='zip'){
   if(!await api('zipPicker'))return;
   return installReview(await job(uiT('正在读取 ZIP 清单…'),'previewZip'),false)
  }
  if(a==='vault')return manageLocal('vault');
  return folderScan(a)
 }
 if(action==='removeLocal'){
  let m=M[i];
  if(!m||m.source!=='mods_directory')return;
  if(order.includes(i)||state.config.items.some(x=>x.id===m.id&&x.source===m.source&&x.enabled)){
   return box(uiT('请先停用该 MOD'),uiT('为保护加载列表，请先停用并应用更改，然后再移出这个文件夹。'))
  }
  if(pins.includes(modKey(m))&&!await confirmBox(uiT('该 MOD 已锁定'),uiT('只允许本次移出，锁定标记继续保留。'),uiT('允许移出')))return;
  if(!await mayLeave()||!await confirmBox(uiT('移出本地 MOD？'),uiT('将整个独立目录连同其内部文件移至游戏目录下的 .SpireModDesk\\Removed。<p class="path">')+esc(m.path)+uiT('</p><p>可在“工具 → 已移出的本地 MOD”中还原。</p>'),uiT('移出')))return;
  adopt(await job(uiT('正在移出本地 MOD…'),'removeLocal',{index:i}));notify(uiT('已移出，可通过工具菜单还原'));return
 }
 if(action==='vault'){
  let all=await api('vault');
  let a=await box(uiT('已移出的本地 MOD'),all.map((p,j)=>'<div class="setting"><div><b>'+esc(p.name)+'</b><div class="sub">'+esc(p.time)+'</div></div>'+choice(j,uiT('还原'),'small')+'</div>').join('')||uiT('<div class="intro"><span class="hubCat"></span><div>没有移出的本地 MOD。</div></div>'));
  if(!all[a]||!await mayLeave())return;
  if(await confirmBox(uiT('还原本地 MOD？'),uiT('将 ')+esc(all[a].name)+uiT(' 放回 Mods 目录。原有启停记录仍会生效。'),uiT('还原'))){
   adopt(await job(uiT('正在还原…'),'returnLocal',{key:all[a].key}));notify(uiT('已还原并重新扫描'))
  }return
 }
}
async function folderScan(which){
 if(which==='external'&&!await api('folderPicker'))return;
 let data=await job(uiT('正在检查文件夹和清单…'),'folders',{which});
 while(true){
  let html='<div data-room class="path">'+esc(data.root||uiT('尚未找到游戏路径'))+uiT('</div><h3>完整清单 · ')+data.mods.length+'</h3>';
  const entry=(name,note,controls)=>'<div class="setting"><div class="grow"><b>'+esc(name)+'</b><div class="path sub">'+esc(note)+'</div></div>'+controls+'</div>';
  html+=data.mods.map((m,n)=>{
   let j=M.findIndex(x=>x.path.toLowerCase()===m.path.toLowerCase()&&x.id===m.id);
   return entry(m.name+'　'+(m.version||''),[m.path,...m.warnings.map(uiNative)].join('\n'),choice('dir:'+n,uiT('目录'),'small')+(j>=0?choice('jump:'+j,uiT('定位'),'small gold'):choice('install:'+n,uiT('安装'),'small gold')))
  }).join('')||uiT('<div class="sub">没有找到带有效清单的本地 MOD。</div>');
  html+=uiT('<h3>压缩包与待检查文件 · ')+data.loose.length+uiT('</h3><p class="sub">单独的 DLL 或 PCK 可能是依赖或资源。请使用作者提供的完整 MOD 与 JSON 清单，管理器不会运行或自动启用散件。</p>');
  html+=data.loose.map((f,n)=>entry(f.name+' · '+humanBytes(f.bytes),uiNative(f.status)+'\n'+f.path,choice('loose:'+n,uiT('目录'),'small')+(f.zip?choice('zip:'+n,uiT('安装'),'gold small'):''))).join('');
  html+=data.warnings.map(uiNative).map(s=>'<p class="amber">'+esc(s)+'</p>').join('');
  let [k,v]=(await box(uiT('扫描本地文件夹'),html,[['close',uiT('关闭')],['other',uiT('扫描其他文件夹'),'gold']])).split(':'),n=+v;
  if(k==='close')return;
  if(k==='other')return folderScan('external');
  if(k==='jump')return jump(n);
  if(k==='dir'||k==='loose'){await api('open',{kind:k==='dir'?'candidate':'loose',index:n});continue}
  if(k==='install'||k==='zip')return installReview(await job(uiT('核对清单与文件…'),k==='install'?'previewFolder':'candidateZip',{index:n}),k==='install')
 }
}
function fileSummary(p){
 return '<div class="intro"><span class="hubCat"></span><div><strong>'+esc(p.name||p.id)+'</strong><div class="sub">'+esc(p.id+'　'+p.version)+'<br>'+(p.count??p.files.length)+uiT(' 个文件　')+humanBytes(p.bytes)+'</div></div></div>'+
 '<div class="path">'+esc(p.target||p.root)+'</div>'+(p.excluded?uiT('<p class="amber">已排除 ')+p.excluded+uiT(' 个无关或非分发文件。</p>'):'')+
 (p.files?uiT('<details class="diffGroup"><summary>检查本次文件清单</summary><div class="fileList">')+p.files.map(f=>'<div class="diffRow"><span>'+esc(f.relative)+'</span><small>'+humanBytes(f.bytes)+'</small></div>').join('')+'</div></details>':'')
}
async function installReview(pkg,folder){
 const a=await box(uiT('确认安装本地 MOD'),fileSummary(pkg)+'<p class="amber">'+(pkg.dll?uiT('包含 DLL，游戏启动时可执行其中的代码。'):'')+uiT('只安装可信作者提供的内容。</p><p class="sub">不会主动改写游戏配置。新增项目可能被游戏自动加载，请在启动前确认启停并应用列表。</p>'),[['close',uiT('取消')],['install',uiT('安装到 Mods'),'gold']]);
 if(a!=='install'||!await mayLeave())return;
 adopt(await job(uiT('正在安装并检查文件…'),folder?'installFolder':'installZip'));
 let i=M.findIndex(m=>m.source==='mods_directory'&&m.id===pkg.id);if(i>=0)jump(i);
 notify(uiT('已安装 ')+pkg.id+uiT('，请确认启停状态'))
}
// Workshop publication timestamps are independent of the local file system.
function workshopTime(m,field){
 if(!m.workshop)return '';
 const candidates=[workshopFacts.get(m.workshop),subscription(m),m.online]
  .map(v=>v?.[field]).filter(s=>typeof s==='string'&&/^\d{4}-\d\d-\d\d \d\d:\d\d(:\d\d)?$/.test(s)).sort();
 return candidates.at(-1)||''
}
function workshopDates(m){
 if(!m.workshop)return '';
 const when=(k,label)=>'<div><span>'+uiT(label)+'</span><time>'+esc(workshopTime(m,k)||uiT('暂无资料'))+'</time></div>';
 return '<div class="workshopDates"><div class="dateHead"><span>'+icon('steam',14)+uiT('工坊时间')+'</span>'+
  (state.localOnly?'':btn('refreshDates',uiT('刷新'),'reload','small plain',uiT('刷新工坊标题与时间')))+
  '</div>'+when('created','首次上传')+when('updated','最近更新')+(subscription(m)?.subscribed?when('subscribed','订阅时间'):'')+'</div>'
}
async function refreshDates(i,el){
 const m=M[i];if(!m?.workshop||state.localOnly)return;
 el.disabled=true;
 try{
  const facts=await api('workshopInfo',{ids:[m.workshop]});
  if(!facts?.[m.workshop]?.created&&!facts?.[m.workshop]?.updated)throw Error();
  workshopFacts.set(m.workshop,facts[m.workshop]);
  if(M.includes(m)){const y=$('#detail .inset')?.scrollTop||0;tagMods();draw();if($('#detail .inset'))$('#detail .inset').scrollTop=y}
  notify(uiT('已刷新工坊资料。'))
 }catch{notify(uiT('暂时无法读取公开资料。可以在排序菜单中读取 Steam 订阅时间。'),true)}
 finally{el.disabled=false}
}
const sortFields={priority:'优先级',kind:'类型',file:'文件名',name:'模组名',id:'MOD ID',author:'作者',updated:'工坊更新时间',created:'工坊上传时间',subscribed:'订阅时间',fileUpdated:'本地修改时间',fileCreated:'本地创建时间',size:'文件大小'};
const displaySort=side=>({field:'priority',desc:false,...(prefs.sort?.[side]||{})});
const atPriority=side=>displaySort(side).field==='priority'&&!displaySort(side).desc;
const collation=new Intl.Collator('zh-CN',{sensitivity:'base',numeric:true});
function sortList(list,side){
 const s=displaySort(side),on=side==='on',key=s.field;
 const priorities=new Map((on?order:shelfOrder()).map((i,n)=>[i,n]));
 const val=i=>{
   let m=M[i],q=subscription(m);
   switch(key){
    case 'priority':return priorities.get(i)??(100000+i);
    case 'file':return m.manifest.split(/[\\/]/).at(-1);
    case 'name':return displayModName(m);
    case 'kind':return m.kind;
    case 'size':return m.bytes;
    case 'subscribed':return q?.subscribed||'';
    case 'updated':case 'created':return workshopTime(m,key);
    case 'fileUpdated':return m.updated;
    case 'fileCreated':return m.created;
    default:return String(m[key]??'')
   }
 };
 const values=new Map(list.map(i=>[i,val(i)]));
 return list.sort((a,b)=>{
  let x=values.get(a),y=values.get(b);
  if((x==='')!==(y===''))return x===''?1:-1;
  let cmp=typeof x==='number'?x-y:collation.compare(x,y);
  return cmp?(s.desc?-cmp:cmp):collation.compare(M[a].name,M[b].name)||a-b
 })
}
function sortMenu(el){
 let side=el.closest('.deck').id,s=displaySort(side);
 const keys=Object.entries(sortFields).map(([key,label])=>({name:uiT(label),ic:key===s.field?'check':'',selected:s.field===key,run:()=>setDisplay(side,{field:key})}));
 simpleMenu(el,[{heading:uiT('列表显示排序')},...keys,null,{name:s.desc?uiT('降序'):uiT('升序'),ic:s.desc?'down':'up',extra:uiT('切换'),run:()=>setDisplay(side,{desc:!s.desc})},
 ...(side==='on'&&!atPriority(side)?[{name:uiT('恢复加载顺序显示'),ic:'list',run:()=>setDisplay(side,{field:'priority',desc:false})}]:[]),
 {name:uiT('读取 Steam 订阅时间'),ic:'steam',run:()=>refreshSubscriptions()},
 ...(side==='on'?[{name:uiT('自定义加载顺序…'),ic:'exchange',run:()=>sortRulesBox()}]:[]),
 {hint:uiT('只改变列表显示，不会修改真实加载顺序。缺少日期的项目排在末尾。')}])
}
async function setDisplay(side,changes){
 const s={...displaySort(side),...changes};
 await persist(profiles,hidden,{sort:{...prefs.sort,[side]:s}});
 draw();$('#'+side+' .scroll').scrollTop=0;
 if(s.field==='subscribed'&&!M.some(m=>subscription(m)?.subscribed))notify(uiT('未缓存订阅时间。请在排序菜单选择“读取 Steam 订阅时间”。'));
 else notify(uiT('按')+' '+uiT(sortFields[s.field])+' '+(s.desc?uiT('降序'):uiT('升序'))+uiT('显示 · 不改变加载顺序'))
}
function sortHint(i,side){
 const m=M[i],k=displaySort(side).field,q=subscription(m);
 let t=k==='file'?m.manifest.split(/[\\/]/).at(-1):k==='size'?humanBytes(m.bytes):k==='fileUpdated'?m.updated:k==='fileCreated'?m.created:
  ['created','updated','subscribed'].includes(k)&&m.workshop?workshopTime(m,k)||uiT('未知'):'';
 return t?'<span class="sortHint" title="'+esc(uiT(sortFields[k])+' · '+t)+'">'+esc(t)+'</span>':''
}
const folders=()=>Array.isArray(prefs.folders)?prefs.folders.filter(g=>g&&typeof g.name==='string'&&Array.isArray(g.items)):[];
const groupsOf=m=>folders().filter(g=>g.items.includes(modKey(m)));
function fillGroups(){
 for(let side of ['off','on']){
  const select=$('#'+side+' .filters select');if(!select)continue;
  const prev=select.value;
  select.querySelector('optgroup')?.remove();
  if(folders().length){
   const group=document.createElement('optgroup');group.label=uiT('我的文件夹');
   folders().forEach((g,i)=>group.append(new Option(g.name,'folder:'+i)));select.append(group)
  }
  if([...select.options].some(o=>o.value===prev))select.value=prev;else select.value='all'
 }
}
async function editGroups(i=-1){
 let groups=folders(),k=i>=0?modKey(M[i]):'';
 while(true){
   let rows=groups.map((g,n)=>'<div class="setting"><div class="grow"><b>'+esc(g.name)+'</b><div class="sub">'+g.items.length+uiT(' 个 MOD</div></div>')+(k?choice('assign:'+n,g.items.includes(k)?uiT('移出'):uiT('加入'),'small gold'):choice('view:'+n,uiT('筛选'),'small gold'))+choice('edit:'+n,uiT('改名'),'small')+choice('del:'+n,uiT('删除'),'small red')+'</div>').join('');
   let [a,idx]=(await box(i<0?uiT('我的文件夹'):uiT('添加到文件夹'),'<p class="sub">'+(i<0?uiT('按用途把 MOD 分组。两栏的状态筛选里都可以选文件夹。'):esc(M[i].name)+uiT(' · 可同时加入多个文件夹。'))+uiT(' 仅整理管理器内的列表，不移动文件。</p>')+(rows||uiT('<p>还没有文件夹。</p>')),[['close',uiT('完成')],['new',uiT('新建文件夹'),'gold']])).split(':'),n=+idx;
   if(a==='close')return;
   if(a==='view'){for(let side of ['on','off']){let deck=$('#'+side);deck.querySelector('select').value='folder:'+n;deck.querySelector('input').value='';deck.querySelector('.types').value=''}draw();return}
   let next=groups.slice();
   if(a==='assign'){let v=groups[n].items;next[n]={...groups[n],items:v.includes(k)?v.filter(x=>x!==k):[...v,k]}}
   if(a==='new'||a==='edit'){
    let id=await box(a==='new'?uiT('新建文件夹'):uiT('修改文件夹名称'),uiT('<label>文件夹名称<input id="field" value="')+esc(groups[n]?.name||'')+uiT('" maxlength="38" placeholder="例如 联机必备"></label>'),[['close',uiT('取消')],['yes',uiT('保存'),'gold']],true);
    if(id!=='yes')continue;
    let name=$('#field').value.trim();if(!name||next.some((g,j)=>j!==n&&g.name===name)){notify(uiT('名称不可为空或重复'),true);continue}
    if(a==='new')next.push({name,items:k?[k]:[]});else next[n]={...next[n],name}
   }
   if(a==='del'){
    if(!await confirmBox(uiT('删除文件夹？'),uiT('游戏中的 MOD 文件不会受到影响。'),uiT('删除分组')))continue;
    next.splice(n,1);for(let s of $$('.filters select:first-child'))if(s.value.startsWith('folder:'))s.value='all'
   }
   await persist(profiles,hidden,{folders:next});groups=next;fillGroups();draw()
 }
}
const floatMenu=document.createElement('div');
floatMenu.id='childPopup';floatMenu.hidden=true;document.body.append(floatMenu);
let hoverTimer;
function dismissMenus(){clearTimeout(hoverTimer);pop.hidden=true;floatMenu.hidden=true;pop.onmouseover=pop.onclick=null}
function simpleMenu(el,rows,ev=null){
 dismissMenus();
 const render=(root,opts,owner)=>{
  root.innerHTML=opts.map((r,n)=>!r?'<hr>':r.heading?'<div class="menuHeading">'+esc(r.heading)+'</div>':r.hint?'<div class="menuHint">'+esc(r.hint)+'</div>':
    '<button data-cmd="'+n+'" class="'+(r.selected?'picked ':'')+(r.red?'red':'')+'" '+(r.disabled?'disabled':'')+'>'+(r.ic?icon(r.ic,16):'<i></i>')+'<span>'+esc(r.name)+'</span>'+(r.children?'<b>›</b>':r.extra?'<kbd>'+esc(r.extra)+'</kbd>':'')+'</button>').join('');
  root.hidden=false;
  let rect=owner.getBoundingClientRect(),child=root!==pop;
  let x=child?rect.right+6:ev?.clientX??rect.left,y=child?rect.top-6:ev?.clientY??rect.bottom+4;
  if(x+root.offsetWidth>innerWidth-7)x=child?rect.left-root.offsetWidth-6:innerWidth-root.offsetWidth-8;
  y=Math.max(5,Math.min(innerHeight-root.offsetHeight-6,y));
  root.style.top=y+'px';root.style.left=Math.max(5,x)+'px';root.scrollTop=0;
  const show=(b,r)=>{
    if(child)return;
    if(r?.children)render(floatMenu,r.children,b);else floatMenu.hidden=true
  };
  root.onmouseover=e=>{
   if(child)return;const b=e.target.closest('button');if(!b)return;
   clearTimeout(hoverTimer);hoverTimer=setTimeout(()=>{if(!pop.hidden)show(b,opts[+b.dataset.cmd])},165)
  };
  root.onclick=e=>{
   e.stopPropagation();let b=e.target.closest('button');if(!b||b.disabled)return;
   let r=opts[+b.dataset.cmd];if(r.children)return show(b,r);
   dismissMenus();Promise.resolve().then(()=>r.run?.()).catch(report)
  };
 };
 render(pop,rows,el)
}
document.addEventListener('pointerdown',e=>{if(!e.target.closest('#popup,#childPopup'))dismissMenus()},true);
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&(!pop.hidden||!floatMenu.hidden)){e.preventDefault();dismissMenus()}});
window.addEventListener('resize',dismissMenus);
const ruleKey=(i,j)=>[i,j].map(n=>modKey(M[n])+'@'+M[n].version).sort().join('\t');
const mutedPair=p=>(prefs.muted||[]).includes(ruleKey(p.a,p.b));
async function mutePair(p){
 const mark=ruleKey(p.a,p.b);
 let muted=mutedPair(p)?prefs.muted.filter(x=>x!==mark):[...(prefs.muted||[]),mark];
 await persist(profiles,hidden,{muted});draw();notify(muted.includes(mark)?uiT('已忽略本次版本的资源重叠提示'):uiT('已恢复提示'))
}
async function movePosition(i){
 if(!order.includes(i))return;
 let done=await box(uiT('移动到指定加载位置'),'<b>'+esc(M[i].name)+uiT('</b><p>当前位置 ')+(order.indexOf(i)+1)+' / '+order.length+uiT('，编号按实际加载顺序计算。</p><label>目标位置<input type="number" id="field" min="1" max="')+order.length+'" value="'+(order.indexOf(i)+1)+uiT('"></label><label>也可以选一个 MOD<select id="moveNext"><option value="">按编号移动</option>')+order.filter(j=>j!==i).map(n=>'<option value="'+n+uiT('">排在 #')+(order.indexOf(n)+1)+' '+esc(M[n].name)+uiT(' 之前</option>')).join('')+'</select></label>',[['close',uiT('取消')],['yes',uiT('移动'),'gold']],true);
 if(done!=='yes')return;
 let other=$('#moveNext').value,n=other===''?Number($('#field').value)-1:order.filter(x=>x!==i).indexOf(+other);
 if(!Number.isInteger(n)||n<0||n>=order.length)throw Error(uiT('请选择有效的位置'));
 place(i,n);notify(uiF('实际加载位置已改为第 {0} 位',order.indexOf(i)+1))
}
async function addToSet(i,n){
 let p=profiles[n];if(!p)return;
 let items=p.items.slice();
 if(items.some(x=>identity(x)===identity(M[i])))return notify(uiT('已在这个播放集中'));
 let list=available(p),deps=depsFor(i,list);
 let extra=sorted([...deps.extra,i]).filter(j=>!list.includes(j));
 if(!await confirmBox(uiT('添加到播放集？'),uiT('将 ')+shortNames(extra)+uiT(' 加入“')+esc(p.name)+'”。'+(deps.missing.length?uiT('<p>本机缺少 ')+esc(deps.missing.join(uiT('、')))+'</p>':'')+uiT('<p>当前列表和游戏配置保持不变。</p>'),uiT('添加')))return;
 for(let id of profile(uiT('增量'),extra).items)id.id==='ModLaunchManager'?items.unshift(id):items.push(id);
 const next=profiles.slice();next[n]=record({...p,items,previous:compact(p)});
 await persist(next);
 if(active===n){active=-1;baseline=live()}draw();notify(uiT('已写入播放集，随时可以载入'))
}
async function inspectFile(i,pck=false){
 const m=M[i];
 if(pck){
  const d=await job(uiT('读取 PCK 目录…'),'catalog',{index:i});
  let q=box(uiT('PCK 资源目录'),'<div data-room><b>'+esc(m.id)+uiT('</b><p class="sub">包内共 ')+d.entries+uiT(' 条记录，显示 ')+d.files.length+uiT(' 个可比对资源路径。忽略常见引擎和项目文件。</p></div><div class="search">')+icon('search')+uiT('<input id="resourceQuery" placeholder="搜索资源路径"></div><pre class="fileList licenses" id="pathRows"></pre>'),[['close',uiT('关闭')],['copy',uiT('复制筛选结果'),'gold']]);
  let subset=[];const field=$('#resourceQuery');
  field.oninput=()=>{subset=d.files.filter(x=>x.toLowerCase().includes(field.value.trim().toLowerCase()));$('#pathRows').textContent=subset.join('\n')||uiT('没有匹配项')};field.oninput();field.focus();
  if(await q==='copy'&&subset.length)await copyText(subset.join('\r\n'),uiT('资源路径'));return
 }
 let raw=await api('manifest',{index:i});
 let a=await box(uiT('查看 MOD 清单'),'<div data-room class="path">'+esc(m.manifest)+'</div><pre class="licenses">'+esc(raw)+'</pre>',[['close',uiT('关闭')],['copy',uiT('复制清单'),'gold']]);
 if(a==='copy')await copyText(raw,uiT('清单'))
}
async function copyText(text,label){await api('copy',{text});notify(uiT('已复制')+(language==='zh'?'':' ')+label)}
function rowMenu(el,i,e){
 const m=M[i],on=order.includes(i),ws=!!m.workshop,k=modKey(m),pinned=pins.includes(k),fav=favs.includes(k);
 const cmd=(name,ic,run,extra='',red=false)=>({name,ic,run:typeof run==='string'?()=>act(run,el):run,extra,red});
 const tree=(name,ic,children)=>({name,ic,children});
 let rows=[cmd(on?uiT('停用'):uiT('启用'),on?'minus':'plus','toggle','Shift + E'),
 cmd(uiT('添加到文件夹'),'folder',()=>editGroups(i)),
 tree(uiT('添加到播放集'),'layers',[cmd(uiT('用此 MOD 新建播放集'),'plus',()=>newSetFromRow(i)),...setOrder().map(n=>cmd(profiles[n].name,'list',()=>addToSet(i,n)))]),
 cmd(uiT('修改类型'),'edit','category'),cmd(uiT('自定义加载顺序'),'sort',()=>sortRulesBox(i)),
 ...(on?[tree(uiT('移动到'),'exchange',[cmd(uiT('顶部'),'up','first'),cmd(uiT('指定位置…'),'list',()=>movePosition(i)),cmd(uiT('底部'),'down','last'),null,cmd(uiT('上移一位'),'up','up','Ctrl + ↑'),cmd(uiT('下移一位'),'down','down','Ctrl + ↓')])]:[]),
 tree(uiT('收藏、锁定与备注'),'star',[cmd(fav?uiT('取消收藏'):uiT('收藏 MOD'),'star','fav'),cmd(pinned?uiT('取消锁定'):uiT('锁定启用状态'),'pin','pin'),cmd(uiT('本机备注'),'edit','note')]),null];
 if(isCopy(i))rows.splice(1,0,cmd(uiT('查看重复版本'),'copy',()=>duplicateBox(i),'',true));
 if(state.localOnly){
   if(ws)rows.push(tree(uiT('本地模式'),'folder',[cmd(uiT('复制工坊链接'),'copy',()=>copyText(wsUrl(m.workshop),uiT('工坊链接'))),cmd(uiT('复制工坊编号'),'copy',()=>copyText(m.workshop,uiT('工坊编号'))),cmd(uiT('查看工坊封面'),'image',()=>seeModImage(i))]))
 }
 else if(ws){
   rows.splice(1,0,cmd(uiT('打开创意工坊'),'link','item','Shift + W'),cmd(uiT('在 Steam 客户端打开'),'steam','client'));
   rows.splice(3,0,cmd(uiT('查询本版游戏审核'),'shield',()=>installedReview(i)));
   rows.push(tree(uiT('Steam 操作'),'steam',[cmd(uiT('更新我发布的作品…'),'upfile',()=>creator(i)),isUnsubscribed(m)?cmd(uiT('工坊 MOD 更新'),'downfile','workshopUpdates'):cmd(uiT('下载订阅更新'),'downfile',()=>steamItem('download',[m.workshop])),cmd(uiT('复制工坊链接'),'copy',()=>copyText(wsUrl(m.workshop),uiT('工坊链接'))),cmd(uiT('复制工坊编号'),'copy',()=>copyText(m.workshop,uiT('工坊编号'))),cmd(uiT('查看工坊封面'),'image',()=>seeModImage(i)),cmd(uiT('刷新此项封面与资料'),'reload',()=>refreshCovers(m.workshop)),null,isUnsubscribed(m)?cmd(uiT('重新订阅…'),'plus',()=>steamItem('subscribe',[m.workshop])):cmd(uiT('取消订阅…'),'minus',()=>steamItem('unsubscribe',[m.workshop]),'',true)]));
 }else rows.push(cmd(uiT('工坊搜索'),'search','shopSearch'),tree(uiT('发布或更新到工坊…'),'upfile',[cmd(uiT('上传新 MOD…'),'upfile',()=>creator(i,'new')),cmd(uiT('更新我的 MOD…'),'reload',()=>creator(i,'update')),cmd(uiT('继续编辑草稿…'),'edit',()=>creator(i))]));
 const pairs=related(i);
 rows.push(cmd(uiT('检查冲突与依赖'),'shield','modCheck'),cmd(uiT('设置自定义互斥'),'warn','rule'));
 if(pairs.length)rows.push(tree(uiT('忽略资源提示'),'warn',[{hint:uiT('按当前 MOD 版本记录，不会忽略缺失依赖。')},...pairs.map(p=>cmd((mutedPair(p)?uiT('恢复 · '):uiT('忽略 · '))+M[p.a===i?p.b:p.a].name,mutedPair(p)?'check':'warn',()=>mutePair(p)))]));
 rows.push(null,cmd(uiT('复制 MOD 路径'),'copy',()=>copyText(m.path,uiT('MOD 路径'))),cmd(uiT('打开文件目录'),'folder','dir','Shift + O'),cmd(uiT('查看清单文件'),'list',()=>inspectFile(i),'Shift + R'));
 if(m.pck)rows.push(cmd(uiT('浏览 PCK 资源'),'search',()=>inspectFile(i,true)));
 if(!on)rows.push(cmd(hidden.includes(k)?uiT('取消隐藏'):uiT('从列表中隐藏'),'layers','hide'));
 if(!ws)rows.push(cmd(uiT('移出本地 MOD…'),'minus','removeLocal','',true));
 simpleMenu(el,rows,e)
}
document.addEventListener('keydown',e=>{
 if(!state||working||modal.open||!M[selected]||e.target.closest('input,textarea,select,[contenteditable]'))return;
 let k=e.key.toLowerCase(),el=$('.row[data-i="'+selected+'"]');
 if(!el)return;
 let i=selected,m=M[i];
 if(e.shiftKey&&!e.ctrlKey&&['e','w','o','r'].includes(k)){
  e.preventDefault();dismissMenus();
  if(k==='r')inspectFile(i).catch(report);
  else if(k!=='w'||m.workshop)act({e:'toggle',w:'item',o:'dir'}[k],el).catch(report)
 }
 if(e.ctrlKey&&order.includes(i)&&['arrowup','arrowdown'].includes(k)){
  e.preventDefault();act(k==='arrowup'?'up':'down',el,e).catch(report)
 }
});

const openFolder=kind=>api('open',{kind,index:selected});
