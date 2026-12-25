// Named playlists and co-op exchange. Local notes never enter the portable payload.
const choice=(id,label,style='',ic='',attr='')=>'<button data-choice="'+esc(id)+'" class="'+style+'" '+attr+'>'+(ic?icon(ic):'')+esc(label)+'</button>';
const wsUrl=id=>'https://steamcommunity.com/sharedfiles/filedetails/?id='+id;
const dateStr=v=>Number.isFinite(+v)&&+v>0?new Date(+v).toLocaleString(languageTags[language],{month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit'}):'';
// Labels are display-only. Source, mod ID and Workshop ID remain the matching key.
const workshopFacts=new Map(),downloadLabels=new Map();
let multiWorkshop=new Set();
function countBundles(){
 const seen=new Set();multiWorkshop.clear();
 for(const m of M)if(m.workshop){
   if(seen.has(m.workshop))multiWorkshop.add(m.workshop);
   seen.add(m.workshop)
 }
}
const cleanTitle=s=>typeof s==='string'?s.replace(/[\0-\x1f\x7f-\x9f\u202a-\u202e\u2066-\u2069]/g,' ').trim().slice(0,192).replace(/[\ud800-\udbff]$/,''):'';
function bestTitle(...values){
 const names=values.map(cleanTitle).filter(Boolean);
 const native=language==='zh'?/[\u3400-\u9fff]/:language==='ja'?/[\u3040-\u30ff]/:null;
 return (native&&names.find(s=>native.test(s)))||names[0]||''
}
function itemTitle(m,local=null){
 const id=m.workshop;
 const installed=local||m;
 const candidates=[...(multiWorkshop.has(id)?[installed.name,m.title]:[]),!installed.name&&m.title,workshopFacts.get(id)?.title,state?.subscribed?.[id]?.title,installed.online?.title,state?.covers?.items?.[id]?.title,
   installed.name,m.title,downloadLabels.get(id)].filter(name=>name!==m.id);
 if(multiWorkshop.has(id)&&installed.name)return cleanTitle(installed.name)||m.id;
 return bestTitle(...candidates)||m.id
}
function displayModName(m){
 if(!m.workshop||multiWorkshop.has(m.workshop))return m.name;
 const title=itemTitle(m);
 return m.name===m.id?title:bestTitle(m.name,title)||m.name
}
function compact(p){
 const installed=new Map(M.map(m=>[identity(m),m]));
 return {format:'spire2/1',name:p.name,game:p.game||'',enabled:p.enabled,items:p.items.map(m=>{
   const {id,workshop,source,version}=m,title=itemTitle(m,installed.get(identity(m)));
   return {id,workshop,source,version,...(title!==id?{title}:{})}
 })}
}
function portableLabel(m){
 const title=itemTitle(m);
 return title===m.id?m.id:title+' ['+m.id+']'
}
function profileEntry(m,index=''){
 const title=itemTitle(m),meta=[m.id,m.version,m.workshop?'#'+m.workshop:''].filter(Boolean).join(' · ');
 return '<span class="inviteItem"><b>'+esc(index)+'<span data-invite-title="'+esc(m.workshop)+'" data-invite-mod="'+esc(m.id)+'">'+esc(title)+'</span></b><small>'+esc(meta)+'</small></span>'
}
let lookupQueue=Promise.resolve();
function lookupInfo(ids,force=false,visible=()=>true){
 const selected=[...new Set(ids.filter(validItemId))];
 lookupQueue=lookupQueue.catch(()=>{}).then(async()=>{
   const todo=selected.filter(id=>force||!workshopFacts.has(id));
   for(let i=0;i<todo.length&&visible()&&!state.localOnly;i+=100){
     const batch=todo.slice(i,i+100);
     const facts=await api('workshopInfo',{ids:batch,allowCache:!force});
     for(const id of batch)if(facts?.[id]?.title)workshopFacts.set(id,facts[id]);
     for(const el of $$('[data-invite-title]')){
       const {inviteTitle:id,inviteMod:mod}=el.dataset;
       if(batch.includes(id)&&workshopFacts.has(id))el.textContent=itemTitle({id:mod,workshop:id,title:el.textContent})
     }
   }
 });
 return lookupQueue
}
function fillMissingNames(list){
 if(state.localOnly||prefs.autoCovers===false)return;
 const scope=$('#modal .inviteItem');if(!scope)return;
 const ids=list.filter(m=>m.workshop&&!workshopFacts.has(m.workshop)&&
   (!m.title||m.title===m.id||language==='zh'&&!/[\u3400-\u9fff]/.test(m.title)||language==='ja'&&!/[\u3040-\u30ff]/.test(m.title))).map(m=>m.workshop);
 if(ids.length)lookupInfo(ids,false,()=>scope.isConnected).catch(()=>{})
}
const identity=m=>JSON.stringify([m.source,m.id,m.workshop]);
const shortNames=arr=>arr.slice(0,6).map(i=>esc(M[i].name)).join(uiT('、'))+(arr.length>6?uiT(' 等 ')+arr.length+uiT(' 个'):'');
function valid(p){
 const text=(s,n)=>typeof s==='string'&&s.length<=n&&!/[\0-\u001f\u007f-\u009f]/.test(s);
 return !!(p&&p.format==='spire2/1'&&text(p.name,48)&&(p.game===undefined||text(p.game,96))&&typeof p.enabled==='boolean'&&Array.isArray(p.items)&&p.items.length<=3000&&p.items.every(m=>m&&text(m.id,512)&&m.id.trim()&&text(m.version,192)&&typeof m.workshop==='string'&&((m.source==='mods_directory'&&!m.workshop)||(m.source==='steam_workshop'&&validItemId(m.workshop))))&&new Set(p.items.map(identity)).size===p.items.length)
}
function profile(name=uiT('我的尖塔播放集'),list=order,on=master){return compact({name,game:sharedGameVersion(),enabled:on,items:list.map(i=>M[i])})}
const profileName=()=>profiles[active]?.name||uiT(active===-2?'启动器方案':'尖塔联机');
// Keep the transport name stable when no named playset is active.
const activeDraft=()=>profile(profiles[active]?.name||(active===-2?'启动器方案':'尖塔联机'));
const available=p=>indexList(p.items);
const missingItems=p=>p.items.filter(m=>!indexList([m]).length);
const locks=list=>M.map((m,i)=>i).filter(i=>pins.includes(modKey(M[i]))&&list.includes(i)!==order.includes(i));
async function protect(list){
 const blocked=locks(list);
 return !blocked.length||await confirmBox(uiT('本次调整涉及锁定的 MOD'),uiT('将改变以下项目的启用状态。锁定标记会保留。<p>')+shortNames(blocked)+'</p>',uiT('仅本次允许'))
}
let writing=Promise.resolve();
async function persist(next=profiles,h=hidden,options={}){
 const sameList=next===profiles,sameHidden=h===hidden;
 const job=writing.catch(()=>{}).then(async()=>{
   const data={...prefs,profiles:sameList?profiles:next,hidden:sameHidden?hidden:h,
     favs:prefs.favs||favs,pins:prefs.pins||pins,labels:prefs.labels||labels,rules:prefs.rules||rules,...options};
   await api('save',{prefs:data});
   prefs=data;profiles=data.profiles;hidden=data.hidden
 });
 writing=job;
 await job
}
function nameFor(original){
 let name=String(original||uiT('我的播放集')).slice(0,48).trim()||uiT('我的播放集');
 if(reservedTitle(name))name+=uiT(' 副本');
 let candidate=name,n=2;
 while(profiles.some(p=>p.name===candidate))candidate=name.slice(0,41)+' ('+(n++)+')';
 return candidate
}
function record(p,extra={}){return {...p,...extra,updated:Date.now()}}
async function saveNew(p,activate=false){
 if(!valid(p))throw Error(uiT('播放集数据无效，可能存在重复的项目。'));
 if(profiles.some(x=>x.name===p.name))throw Error(uiT('已存在同名播放集。'));
 await persist([...profiles,record(p)]);
 if(activate){active=profiles.length-1;baseline=current()}
 draw();return profiles.length-1
}
async function writeProfile(newOne,rename=false){
 let existing=profiles[active],i=newOne||!existing?-1:active;
 if(i<0){
  let msg=uiT('<div class="intro"><span class="hubCat"></span><div><strong>新建播放集</strong><div class="sub">保存当前选择，或从空列表开始。</div></div></div><label>名称<input id="field" maxlength="48" value="')+esc(nameFor(uiT('我的播放集 ')+(profiles.length+1)))+uiT('"></label><label>备注（可选，仅本机可见）<input id="memo" maxlength="180" placeholder="例如 周五联机 · 三人组"></label>');
  let ans=await box(uiT('新建播放集'),msg,[['close',uiT('取消')],['blank',uiT('新建空白')],['yes',uiT('保存当前 ')+order.length+uiT(' 个'),'gold']],true);
  if(ans==='close')return;
  let name=$('#field').value.trim(),note=$('#memo').value.trim();
  if(!name||reservedTitle(name))throw Error(uiT('请使用其他名称'));
  let empty=ans==='blank';
  if(empty&&(!await mayLeave()||!await protect([])))return;
  let n=await saveNew({...profile(name,empty?[]:order,empty?true:master),note},!empty);
  if(empty)await useProfile(n,true);
  notify(empty?uiT('空白播放集已创建，请添加 MOD'):uiT('播放集已保存到本机'));return
 }
 if(rename){await editProfile(i,true);return}
 const absent=missingItems(existing);
 let include=false;
 if(absent.length){
   let ans=await box(uiT('如何处理缺少的 MOD？'),uiT('该播放集有 ')+absent.length+uiT(' 个未安装项目。保留后可在安装完成时重新载入。'),[['close',uiT('取消')],['remove',uiT('从播放集移除')],['keep',uiT('保留记录'),'gold']]);
   if(ans==='close')return;include=ans==='keep'
 }
 let p=profile(existing.name);
 if(include)for(let m of absent)p.items.splice(Math.min(existing.items.indexOf(m),p.items.length),0,m);
 let next=profiles.slice();
 next[i]=record({...existing,...p,previous:compact(existing)});
 await persist(next);baseline=current();draw();notify(uiT('已更新“')+p.name+uiT('”，上个版本可在播放集管理中还原'))
}
async function editProfile(i,rename=false){
 let p=profiles[i];if(!p)return;
 let n=await box(rename?uiT('重命名播放集'):uiT('播放集资料'),uiT('<label>名称<input id="field" maxlength="48" value="')+esc(p.name)+uiT('"></label><label>本机备注<input id="memo" maxlength="180" value="')+esc(p.note||'')+'"></label>',[['close',uiT('取消')],['yes',uiT('保存'),'gold']],true);
 if(n!=='yes')return;
 let name=$('#field').value.trim(),note=$('#memo').value.trim();
 if(!name||reservedTitle(name)||profiles.some((v,j)=>j!==i&&v.name===name))throw Error(uiT('名称不可为空或重复。'));
 let next=profiles.slice();next[i]=record(p,{name,note});
 await persist(next);draw();notify(uiT('播放集资料已更新'))
}
async function mayLeave(){
 if(autoApplyOn())return preserveLayout();
 if(current()===baseline||!changed())return true;
 let a=await box(uiT('保留未保存的调整？'),uiT('当前有 ')+order.length+uiT(' 个已选 MOD。可以另存为播放集，之后再回来编辑。'),[['close',uiT('取消')],['drop',uiT('放弃调整')],['save',uiT('另存并继续'),'gold']]);
 if(a==='drop')return true;if(a!=='save')return false;
 let name=await ask(uiT('保存调整'),nameFor(profileName()+uiT(' 草稿')));if(!name)return false;
 await saveNew(profile(name),true);return true
}
function comparison(p,base=activeDraft()){
 const map=new Map(M.map((m,i)=>[identity(m),i]));
 const avail=available(p),ref=available(base),absent=missingItems(p),extra=ref.filter(i=>!avail.includes(i)),add=avail.filter(i=>!ref.includes(i));
 const wrong=p.items.filter(x=>map.has(identity(x))&&x.version&&x.version!==M[map.get(identity(x))].version);
 const lhs=avail.filter(i=>ref.includes(i)),rhs=ref.filter(i=>avail.includes(i));
 const moved=lhs.filter((i,n)=>rhs[n]!==i);
 const theirs=readGameVersion(p.game),ours=readGameVersion(base.game);
 const versions=!!theirs.v&&!!ours.v&&theirs.v!==ours.v;
 const branches=!!theirs.track&&!!ours.track&&theirs.track!==ours.track;
 const incomplete=!!theirs.track!==!!ours.track;
 const switchDiff=p.enabled!==base.enabled;
 const exact=!(absent.length||extra.length||add.length||wrong.length||moved.length||versions||branches||switchDiff);
 return {avail,ref,absent,extra,add,wrong,moved,versions,branches,incomplete,switchDiff,exact}
}
function diff(p,base=activeDraft()){
 const d=comparison(p,base);
 const group=(title,arr,render,style='')=>arr.length?'<details class="diffGroup" '+(arr.length<=5?'open':'')+'><summary class="'+style+'">'+title+' · '+arr.length+'</summary>'+arr.map((m,n)=>'<div class="diffRow">'+render(m,n)+'</div>').join('')+'</details>':'';
 const stat=(text,n)=>'<div><b class="'+(n?'amber':'')+'">'+n+'</b>'+text+'</div>';
 let x='<div data-room class="intro"><span class="hubCat"></span><div><strong>'+esc(p.name)+'</strong><div class="sub">'+p.items.length+uiT(' 个 MOD　')+esc(displayGameVersion(p.game))+'　'+(p.enabled?uiT('总开关已开'):uiT('总开关已关'))+'</div></div></div>';
 if(d.versions)x+=uiT('<p class="red">游戏版本不同。目标 ')+esc(displayGameVersion(p.game))+uiT('，本机 ')+esc(displayGameVersion(base.game))+uiT('。</p>');
 if(d.branches)x+='<p class="red">'+esc(uiF('游戏分支不同。目标为{0}，本机为{1}。请先在 Steam 中确认分支。',trackLabel(readGameVersion(p.game).track),trackLabel(readGameVersion(base.game).track)))+'</p>';
 else if(d.incomplete)x+='<p class="amber">'+uiT('一方未提供游戏分支，联机前请确认双方都是正式版或都是测试版。')+'</p>';
 if(d.switchDiff)x+=uiT('<p class="amber">MOD 总开关状态不同。</p>');
 x+='<div class="numbers">'+stat(uiT('本机缺少'),d.absent.length)+stat(uiT('版本差异'),d.wrong.length)+stat(uiT('将启用'),d.add.length)+stat(uiT('将停用'),d.extra.length)+stat(uiT('相对顺序不同'),d.moved.length)+'</div>';
 if(d.exact)x+=uiT('<p class="green">列表中的项目、顺序、总开关和已提供的版本信息一致。</p>');
 if(d.wrong.length||d.versions)x+=uiT('<p class="amber">同步不能更换游戏或 MOD 版本。进入联机房间前请核对版本。</p>');
 x+=group(uiT('本机缺少'),d.absent,(m,n)=>profileEntry(m)+(m.workshop?choice('ws'+n,uiT('打开工坊'),'small','link'):uiT('<small>本地 MOD · 需单独安装</small>')),'red');
 x+=group(uiT('版本不同'),d.wrong,(m,n)=>profileEntry({...m,version:M[indexList([m])[0]].version+' → '+m.version})+(m.workshop?choice('version'+n,uiT('打开工坊'),'small','link'):''),'amber');
 x+=group(uiT('将启用'),d.add,i=>esc(displayModName(M[i])))+group(uiT('将停用'),d.extra,i=>esc(displayModName(M[i])));
 x+=group(uiT('共同项目的相对顺序不同'),d.moved,i=>'<span>'+esc(displayModName(M[i]))+'</span><b>'+uiF('第 {0} 位 → 第 {1} 位',d.ref.indexOf(i)+1,d.avail.indexOf(i)+1)+'</b>');
 x+=uiT('<details class="diffGroup"><summary>完整目标顺序 · ')+p.items.length+'</summary>'+p.items.map((m,n)=>'<div class="diffRow">'+profileEntry(m,(n+1)+'　')+'</div>').join('')+'</details>';
 if(d.absent.length)queueMicrotask(()=>fillMissingNames(d.absent));
 return x
}
async function useProfile(i,skip=false){
 $('#playlist').value=active;
 if(!skip&&!await mayLeave())return false;
 let cfg=state.config,p=profiles[i];
 let list=p?pin(available(p)):indexList((i===-2?cfg.planItems:cfg.items).filter(x=>x.enabled));
 if(!skip&&p&&missingItems(p).length){
   let action=await box(uiT('部分 MOD 未安装'),diff(p),[['close',uiT('取消')],['links',uiT('复制缺失清单')],['go',uiT('载入已有项目'),'gold']]);
   if(action==='links'){await copyMissing(p);return false}
   if(action.startsWith('ws')||action.startsWith('version')){await openDiffLink(p,action);return false}
   if(action!=='go')return false
 }
 if(!skip&&!await protect(list))return false;
 resetSelection();active=i;master=p?p.enabled:cfg.enabled;order=list;
 baseline=current();undo=[];redo=[];selected=-1;
 for(let panel of ['#off','#on']){$(panel+' input').value='';$(panel+' select').value='all';$(panel+' .types').value='';$(panel+' .scroll').scrollTop=0}
 draw();scheduleLayout();if(changed()&&!autoApplyOn())notify(uiT('已载入，点击“应用更改”后写入游戏'));return true
}

function setOrder(){
 return profiles.map((_,i)=>i).sort((a,b)=>Number(!!profiles[b].favorite)-Number(!!profiles[a].favorite)||(+profiles[b].updated||0)-(+profiles[a].updated||0))
}
async function library(){
 let search='';
 while(true){
   let rows=setOrder().map(i=>{
     const p=profiles[i],n=missingItems(p).length;
     return '<div class="profileRow '+(i===active?'active':'')+'" data-query="'+esc((p.name+' '+(p.note||'')+' '+p.items.map(t=>t.id).join(' ')).toLowerCase())+'"><div class="tools">'+choice('star:'+i,'','plain '+(p.favorite?'starOn':''),'star',uiT('title="置顶或取消置顶"'))+'<div class="grow"><b>'+esc(p.name)+'</b><div class="sub">'+p.items.length+uiT(' 个已选 · ')+(p.enabled?uiT('已开'):uiT('已关'))+' · '+esc(displayGameVersion(p.game))+'　'+dateStr(p.updated)+(n?uiT(' <span class="red">缺少 ')+n+uiT(' 个</span>'):'')+'</div></div>'+choice('compare:'+i,uiT('对比'),'small','exchange')+choice('load:'+i,uiT('载入'),'gold small')+'</div>'+
     (p.note?'<div class="memoText">'+esc(p.note)+'</div>':'')+'<div class="chips">'+choice('copy:'+i,uiT('复制联机码'),'plain','copy')+choice('clone:'+i,uiT('创建副本'),'plain')+choice('merge:'+i,uiT('与当前组合'),'plain')+choice('edit:'+i,uiT('名称与备注'),'plain')+choice('file:'+i,uiT('导出'),'plain')+(valid(p.previous)?choice('prev:'+i,uiT('还原上一版'),'plain'): '')+choice('del:'+i,uiT('删除'),'plain red')+'</div></div>'
   }).join('');
   let answer=box(uiT('我的播放集 · ')+profiles.length,'<div data-room class="search">'+icon('search')+uiT('<input type="search" id="setsQuery" placeholder="搜索播放集名称、备注或包含的 MOD ID" value="')+esc(search)+'"></div><div id="setRows">'+(rows||uiT('<div class="intro"><span class="hubCat"></span><div><strong>保存第一套搭配</strong><p>新建后可以随时切换单人、联机或测试配置。</p></div></div>'))+'</div>',[['close',uiT('关闭')],['export',uiT('备份全部')],['receive',uiT('导入')],['add',uiT('新建播放集'),'primary']]);
   let field=$('#setsQuery');field.oninput=()=>{search=field.value;$$('.profileRow').forEach(x=>x.hidden=!x.dataset.query.includes(search.trim().toLowerCase()))};field.oninput();
   let [action,raw]=String(await answer).split(':'),i=+raw,p=profiles[i];
   if(action==='close')return;
   if(action==='add')return writeProfile(true);
   if(action==='export'){
     if(!profiles.length){notify(uiT('还没有播放集'));return}
     if(await api('export',{name:uiT('阿九的尖塔播放集合集'),value:{format:'spire2-library/1',profiles:profiles.map(p=>({...compact(p),note:p.note||'',favorite:!!p.favorite}))}}))notify(uiT('播放集和备注已备份到文件'));
     return
   }
   if(action==='receive')return sharing();
   if(!p)return;
   if(action==='load')return useProfile(i);
   if(action==='compare')return compareAndUse(p,i);
   if(action==='merge')return mergeProfile(i);
   if(action==='copy')return quickShare(p);
   if(action==='file')return sendFile(p);
   if(action==='edit')await editProfile(i);
   if(action==='clone'){await saveNew({...compact(p),name:nameFor(p.name.slice(0,41)+uiT(' 副本')),note:p.note||''});search=''}
   let next=profiles.slice();
   if(action==='star')next[i]={...p,favorite:!p.favorite};
   if(action==='del'){
    if(!await confirmBox(uiT('删除播放集？'),uiT('仅删除本机播放集“')+esc(p.name)+uiT('”。游戏配置不会改变。'),uiT('删除')))continue;
    next.splice(i,1);
    if(active===i){active=-1;baseline=live()}else if(active>i)active--
   }
   if(action==='prev'){
     if(!valid(p.previous)||!await confirmBox(uiT('还原播放集上一版？'),uiT('将已保存的列表切换到上一版。可以再次还原，上一次应用到游戏的设置保持不变。'),uiT('还原')))continue;
     next[i]=record({...p,...compact(p.previous),name:p.name,previous:compact(p)})
   }
   if(['star','del','prev'].includes(action)){await persist(next);if(action==='prev'&&i===active){active=-1;baseline=live()}draw()}
 }
}
async function copyMissing(p){
 let absent=missingItems(p);
 if(!absent.length)return notify(uiT('没有缺失的 MOD'));
 await api('copy',{text:absent.map(m=>portableLabel(m)+' '+m.version+'　'+(m.workshop?wsUrl(m.workshop):uiT('本地 MOD'))).join('\r\n')});notify(uiT('已复制缺失项目和工坊链接'))
}
async function openDiffLink(p,key){
 let r=key.startsWith('ws')?missingItems(p)[+key.slice(2)]:comparison(p).wrong[+key.slice(7)];
 if(r?.workshop)await api('open',{kind:'externalWorkshop',id:r.workshop})
}
async function quickShare(p=activeDraft()){
 if(!valid(p))throw Error(uiT('列表中存在重复、ID 或版本号异常的项目，请先在冲突检查中确认。'));
 let info=await api('share',{value:compact(p)});
 await api('copy',{text:info.code,verifyShare:true});
 notify(uiF('已复制完整 ST2- 联机码 · {0} 个 MOD · {1} 个字符。请直接粘贴发给好友。',p.items.length,info.code.length),false,5200);
 return info
}
async function sendFile(p){if(await api('export',{value:compact(p),name:p.name}))notify(uiT('已导出播放集和加载顺序'))}
async function compareAndUse(p,i=-1,hashes=null){
 let proof='',fingerprint='';
 try{fingerprint=(await api('share',{value:compact(p)})).fingerprint}catch{}
 while(true){
   let d=comparison(p),absent=d.absent.length;
   const controls=[['close',uiT('关闭')]];
   if(absent){controls.push(['links',uiT('缺失清单')],['again',uiT('重新检测')]);if(!state.localOnly&&d.absent.some(x=>x.workshop))controls.push(['subscribe',uiT('订阅缺少项')])}
   if(hashes&&d.avail.length)controls.push(['verify',proof?uiT('重新核对文件'):uiT('核对主文件')]);
   if(i<0)controls.push(['store',uiT('仅存为播放集')]);
   controls.push(['load',absent?uiT('载入已有项目'):autoApplyOn()?uiT('同步并应用'):uiT('同步到列表'),'gold']);
   if(!autoApplyOn()&&!absent&&(!d.exact||changed()||newItems.length))controls.push(['apply',uiT('同步并应用'),'primary']);
   const x=await box(i<0?uiT('联机配置对比'):uiT('播放集对比'),(fingerprint?uiT('<div class="targetCode">目标校验码　<b>')+esc(fingerprint)+'</b></div>':'')+(proof||(hashes?uiT('<p class="amber">附带主文件校验值。点“核对主文件”检查内容一致性，预计读取 ')+humanBytes(d.avail.reduce((v,n)=>v+M[n].bytes,0))+uiT('。</p>'):''))+diff(p)+uiT('<p class="sub">同步会按目标顺序排列已安装项目，并停用多余项目。不会下载、换版本或删除 MOD。')+(absent?uiT('可单独订阅缺少的工坊项目。点击“订阅缺少项”可批量处理，下载完成后点重新检测。'):'')+'</p>',controls);
   if(x==='close')return;
   if(x.startsWith('ws')||x.startsWith('version')){await openDiffLink(p,x);continue}
   if(x==='links'){await copyMissing(p);continue}
   if(x==='verify'){try{proof=await verifyProof(p,hashes)}catch(e){proof='<p class="red">'+esc(e.message)+'</p>'}continue}
   if(x==='subscribe'){try{await steamItem('subscribe',d.absent.map(m=>m.workshop),d.absent)}catch(e){await box(uiT('未完成订阅'),esc(e.message)+uiT('<p>也可用缺失清单里的工坊链接手动订阅。</p>'))}continue}
   if(x==='again'){
     if(!await mayLeave())continue;
     adopt(await job(uiT('重新扫描已安装项目…'),'scan'));proof='';continue
   }
   if(!['load','store','apply'].includes(x))return;
   if(x!=='store'&&(!await mayLeave()||!await protect(d.avail)))return;
   if(i<0){
     const name=await ask(uiT('保存为独立播放集'),nameFor(p.name));if(!name)return;
     i=await saveNew({...compact(p),name});
     if(x==='store'){notify(uiT('已保存完整播放集，可在“我的播放集”中继续对比'));return}
   }
   await useProfile(i,true);
   if(x==='apply'||autoApplyOn()&&!absent&&!state.running)await apply();
   return
 }
}
async function bringIn(data){
 if(!data)return;
 if(data.format==='spire2-check/1')return receiveProof(data);
 if(data.format==='spire2-library/1'){
  if(!Array.isArray(data.profiles)||data.profiles.length<1||data.profiles.length>500||!data.profiles.every(valid))throw Error(uiT('这份合集包含无效的播放集。'));
  if(!await confirmBox(uiT('导入播放集合集？'),uiT('将新增 ')+data.profiles.length+uiT(' 份播放集。同名列表会自动编号，不修改现有配置。'),uiT('导入')))return;
  let next=profiles.slice();
  for(let p of data.profiles){
    let name=nameFor(p.name),n=2;while(next.some(x=>x.name===name))name=p.name.slice(0,40)+' ('+(n++)+')';
    next.push(record({...compact(p),name,note:typeof p.note==='string'?p.note.slice(0,180):'',favorite:p.favorite===true}))
  }
  await persist(next);draw();return library()
 }
 if(!valid(data))throw Error(uiT('无法识别播放集。请使用本管理器导出的 JSON 或 ST2- 联机码。'));
 await compareAndUse(compact(data))
}
async function sharing(value=''){
 const p=activeDraft();let info=null;
 if(valid(p))try{info=await api('share',{value:p})}catch{}
 let pasted=value;
 while(true){
  let prompt=box(uiT('联机分享与导入'),uiT('<div data-room class="hubTitle"><div><div class="kicker">阿九　✦　联机播放集</div><strong>')+esc(profileName())+'</strong><div class="sub">'+p.items.length+uiT(' 个 MOD　·　')+esc(displayGameVersion(p.game))+uiT('　·　总开关')+(language==='zh'?'':' ')+(p.enabled?uiT('开'):uiT('关'))+uiT('</div></div><div class="finger"><small>校验码 · 仅供比对</small><b>')+esc(info?.fingerprint||uiT('暂不可用'))+'</b></div></div>'+
    (info?'<div class="outboundCode"><label for="fullInvite"><b>'+esc(uiT('完整联机码'))+'</b><small>'+esc(uiF('已校验 · {0} 个字符',info.code.length))+'</small></label>'+
      '<textarea id="fullInvite" spellcheck="false" wrap="soft" readonly dir="ltr" title="'+esc(uiT('点击全选，按 Ctrl+C 复制'))+'">'+esc(info.code)+'</textarea></div>':'')+
    '<div class="secondaryActions">'+(info?choice('copy',uiT('复制联机码'),'primary','copy')+(state.localOnly?'':choice('friends',uiT('复制并打开 Steam 好友'),'','friends')):uiT('<span class="amber">请先检查当前列表后再复制联机码。仍可接收好友配置。</span>'))+choice('ready',uiT('联机前体检'),'gold','shield')+'</div>'+
    '<div class="shareExtras">'+(valid(p)?choice('file',uiT('导出 JSON'),'plain','upfile')+choice('hash',uiT('导出主文件核对包'),'plain','shield'):'')+choice('list',uiT('复制顺序清单'),'plain','list')+'</div>'+
    uiT('<p class="sub">发给好友时请复制上方完整的 ST2- 联机码。短校验码仅用于核对双方的列表。联机码不含账号、私人备注、路径或存档。</p>')+
    (info&&info.code.length>1850?uiT('<p class="amber">联机码较长。聊天软件如限制字数，请改发 JSON。</p>'):'')+
    uiT('<div class="divider"></div><label>接收好友配置<textarea spellcheck="false" id="invite" maxlength="1500000" placeholder="粘贴好友发来的 ST2- 联机码，或导入 JSON 文件">')+esc(pasted)+uiT('</textarea></label><p class="sub">也可直接在主界面按 Ctrl+V 粘贴联机码。</p>'),[['close',uiT('关闭')],['import',uiT('导入 JSON')],['paste',uiT('读取剪贴板')],['compare',uiT('对比配置'),'gold']]);
   if($('#fullInvite'))$('#fullInvite').onclick=e=>e.target.select();
   $('#invite').focus({preventScroll:true});let ans=await prompt;
  if(ans==='close')return;
  if(ans==='copy')return quickShare(p);
  if(ans==='friends'){await quickShare(p);return openFolder('friends')}
  if(ans==='ready')return readyRoom();
  if(ans==='hash')return exportProof();
  if(ans==='file')return sendFile(p);
  if(ans==='list'){
   await api('copy',{text:[uiT('阿九的尖塔Mod管理器 · ')+p.name,'Slay the Spire 2  '+p.game+' · '+(info?.fingerprint||'')+(master?'':uiT('（总开关已关闭）')),...p.items.map((m,i)=>(i+1)+'. '+portableLabel(m)+' '+m.version+' '+(m.workshop?wsUrl(m.workshop):uiT('本地 MOD')))].join('\r\n')});
   notify(uiT('已复制带工坊链接的加载顺序'));return
  }
  if(ans==='import'){let file=await api('import');if(!file)continue;return bringIn(file)}
  pasted=$('#invite').value;
  try{
    let data=await api(ans==='paste'?'paste':'decode',{code:pasted});
    return bringIn(data)
  }catch(e){await box(uiT('联机码无法读取'),'<p>'+esc(e.message)+'</p>',[['close',uiT('返回')]])}
 }
}
document.addEventListener('keydown',e=>{
 if(e.ctrlKey&&!e.altKey&&e.key.toLowerCase()==='v'&&!e.repeat&&state&&!modal.open&&$('#veil').hidden&&!e.target.closest('input,textarea,[contenteditable]')){
   e.preventDefault();dismissMenus();api('paste').then(bringIn).catch(report)
 }
});
document.addEventListener('paste',e=>{
 if(!state||modal.open||!$('#veil').hidden||e.target.closest('input,textarea,[contenteditable]'))return;
 let s=e.clipboardData?.getData('text/plain')||'';
 if(/ST2-/i.test(s)){e.preventDefault();api('decode',{code:s}).then(bringIn).catch(report)}
});


