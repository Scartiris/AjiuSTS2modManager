// Ctrl/Shift selection, playback troubleshooting and inventory history.
let selection=new Set(),selectionSide='',anchor=-1;
function resetSelection(){
 selection.clear();selectionSide='';anchor=-1;
 $$('.row.marked').forEach(e=>e.classList.remove('marked'));
 $$('.pickCount').forEach(e=>e.remove());
 $$('.deck.picking').forEach(e=>e.classList.remove('picking'))
}
function highlightSelection(){
 $$('.row').forEach(r=>r.classList.toggle('marked',selection.has(+r.dataset.i)));
 $$('.pickCount').forEach(e=>e.remove());
 for(let side of ['on','off']){
  const active=selection.size>0&&selectionSide===side;
  $('#'+side).classList.toggle('picking',active);
  if(active)$('#'+side+' .heading .grow').insertAdjacentHTML('afterend',btn('multiMenu',uiT('已选 ')+selection.size,'check','pickCount plain',uiT('批量操作')))
 }
}
function pickRow(i,side,shift){
 if(selectionSide!==side)resetSelection();
 selectionSide=side;
 const list=visible(side),a=list.indexOf(anchor),b=list.indexOf(i);
 if(shift&&a>=0&&b>=0){
  for(let j of list.slice(Math.min(a,b),Math.max(a,b)+1))selection.add(j)
 }else{
  if(selection.has(i))selection.delete(i);else selection.add(i);anchor=i
 }
 if(!selection.size)return clearFocus();
 focusRow(selection.has(i)?i:[...selection].at(-1));highlightSelection()
}
function selectVisible(side){
 resetSelection();selectionSide=side;
 for(let i of visible(side))selection.add(i);
 anchor=[...selection][0]??-1;if(anchor>=0)focusRow(anchor);highlightSelection()
}
const selectedOrdered=()=>selectionSide==='on'?order.filter(i=>selection.has(i)):visible('off').filter(i=>selection.has(i));
async function groupSelection(list){
 let f=folders();
 let n=await box(uiT('批量添加到文件夹'),uiT('<p>将 ')+list.length+uiT(' 个已选项目加入虚拟文件夹，不改动游戏文件。</p><div class="pickSource">')+f.map((g,n)=>choice(n,g.name,'','folder')).join('')+'</div>',[['close',uiT('取消')],['new',uiT('新建文件夹'),'gold']]);
 if(n==='close')return;
 let next=f.slice();
 if(n==='new'){
   let a=await box(uiT('新建文件夹'),uiT('<label>名称<input id="field" maxlength="38"></label>'),[['close',uiT('取消')],['yes',uiT('保存'),'gold']],true);if(a!=='yes')return;
   let name=$('#field').value.trim();if(!name||next.some(g=>g.name===name))throw Error(uiT('名称不能为空或重复。'));
   n=next.length;next.push({name,items:[]})
 }
 next[n]={...next[n],items:[...new Set([...next[n].items,...list.map(i=>modKey(M[i]))])]};
 await persist(profiles,hidden,{folders:next});fillGroups();resetSelection();draw();notify(uiT('已添加到“')+next[n].name+'”')
}
function shiftGroup(list,pos){
 list=order.filter(i=>list.includes(i)&&M[i].id!=='ModLaunchManager');
 if(!list.length)return notify(uiT('启动管理器固定在首位'));
 let rest=order.filter(i=>!list.includes(i));pos=Math.max(+hasMLM(),Math.min(rest.length,pos));
 rest.splice(pos,0,...list);change(rest);jump(list[0]);notify(uiT('已按原有相对顺序移动 ')+list.length+uiT(' 项，可撤销'))
}
async function batchMove(list){
 let n=await box(uiT('移动选中项目'),uiT('<p>共 ')+list.length+uiT(' 项，保留这些 MOD 原本的相对加载顺序。启用的启动管理器固定在首位。</p><label>第一个项目的目标加载序号<input type="number" id="field" min="1" max="')+order.length+'" value="1"></label>',[['close',uiT('取消')],['first',uiT('顶部')],['last',uiT('底部')],['yes',uiT('移动'),'gold']],true);
 if(n==='close')return;
 let pos=n==='first'?0:n==='last'?order.length:+$('#field').value-1;
 if(!Number.isInteger(pos)||pos<0||pos>order.length)throw Error(uiT('位置无效。'));
 shiftGroup(list,pos)
}
async function toggleBatch(list,on){
 if(!list.length)return;
 let next;
 if(on){
  next=sorted([...new Set([...order,...list])],true);
  let missing=[...new Set(next.flatMap(i=>M[i].deps.filter(d=>!d.optional&&byId(d.id)<0).map(d=>d.id)))];
  if(missing.length)throw Error(uiT('请先安装缺少的前置 MOD　')+missing.join(uiT('、')));
  let adding=next.filter(i=>!order.includes(i));if(!await precheck(adding))return;
  if(!await confirmBox(uiT('批量启用？'),uiT('共将启用 ')+adding.length+uiT(' 项，含必要前置。<p>')+shortNames(adding)+'</p>',uiT('启用')))return
 }else{
  let off=new Set(list.flatMap(i=>[i,...requiredBy(i,true)]));
  next=order.filter(n=>!off.has(n));if(!await protect(next))return;
  if(!await confirmBox(uiT('批量停用？'),uiT('共将停用 ')+off.size+uiT(' 项，包括依赖所选项目的 MOD。<p>')+shortNames([...off])+'</p>',uiT('停用')))return
 }
 change(next)
}
function selectionMenu(el,e=null){
 const list=selectedOrdered(),on=selectionSide==='on';
 if(!list.length){resetSelection();return}
 const cmd=(name,ic,run)=>({name,ic,run});
 const names=list.map(n=>M[n].name).join('\r\n');
 const keys=list.map(i=>modKey(M[i]));
 simpleMenu(el,[{heading:uiT('已选择 ')+list.length+uiT(' 个 MOD')},
   cmd(on?uiT('批量停用'):uiT('批量启用'),on?'minus':'plus',()=>toggleBatch(list,!on)),
   ...(on?[cmd(uiT('移动到指定位置'),'exchange',()=>batchMove(list)),cmd(uiT('排查这些 MOD'),'shield',()=>beginDiagnosis(list))]:[]),
   cmd(uiT('添加到文件夹'),'folder',()=>groupSelection(list)),
   cmd(uiT('批量收藏'),'star',async()=>{let v=[...new Set([...favs,...keys])];await persist(profiles,hidden,{favs:v});favs=v;resetSelection();draw()}),
   cmd(uiT('存为独立播放集'),'layers',async()=>{let name=await ask(uiT('保存已选项目及必要前置'),nameFor(uiT('选中项目')));if(name){await saveNew(profile(name,sorted(list,true),true));resetSelection();notify(uiT('已保存选中项目和所需前置'))}}),
   cmd(uiT('复制选中项目名称'),'copy',()=>copyText(names,uiT('名称清单'))),
   ...(list.some(i=>M[i].workshop)?[cmd(uiT('复制订阅链接'),'link',()=>copyText(list.filter(i=>M[i].workshop).map(i=>M[i].name+' '+wsUrl(M[i].workshop)).join('\r\n'),uiT('订阅链接')))]:[]),
   null,cmd(uiT('选择本栏筛选结果'),'check',()=>selectVisible(selectionSide)),cmd(uiT('取消选择'),'close',clearFocus)],e)
}
document.addEventListener('keydown',e=>{
 if(!state||working||modal.open||!(e.target instanceof Element)||e.target.closest('input,textarea,select,[contenteditable]'))return;
 if(e.ctrlKey&&e.key.toLowerCase()==='a'){
  let deck=e.target.closest('.deck');if(!deck&&selected<0)return;
  e.preventDefault();selectVisible(deck?.id||(order.includes(selected)?'on':'off'))
 }
});
function latestChange(i){
 return state.changes?.history?.[0]?.items?.find(x=>identity(x)===identity(M[i]))
}
async function changesBox(){
 let data=state.changes,list=data?.history||[];
 let content=uiT('<div data-room class="intro"><span class="hubCat"></span><div><strong>本机 MOD 变动</strong><p class="sub">记录从 ')+esc(data?.since||uiT('首次成功扫描'))+uiT(' 开始。比较清单版本、修改时间与文件大小，保留最近 30 次有变化的扫描。</p></div></div>');
 if(data?.skipped)content+=uiT('<p class="amber">本次扫描有异常，未替换历史基准。</p>');
 if(!list.length)content+=uiT('<p>暂无变化。此后安装、移出或更新 MOD，再扫描时会记录在这里。</p>');
 content+=list.map((x,n)=>'<details class="diffGroup" '+(n?'':'open')+'><summary>'+esc(x.time)+'　'+x.total+uiT(' 项变化</summary>')+x.items.map((m,j)=>{
   let i=indexList([m])[0];return '<div class="setting"><div class="grow"><b>'+esc(m.name)+'</b><div class="sub">'+esc(uiT(m.kind)+' · '+(m.old?m.old+' → ':'')+(m.version||uiT('未注明版本'))+'　'+m.updated)+'</div></div>'+(i!=null?choice('find:'+i,uiT('定位'),'small'):m.workshop?choice('ws:'+n+':'+j,uiT('工坊'),'small'): '')+'</div>'
 }).join('')+(x.total>x.items.length?uiT('<div class="sub">仅展示前 ')+x.items.length+uiT(' 项。</div>'):'')+'</details>').join('');
 let k=await box(uiT('更新与安装记录'),content,[['close',uiT('关闭')],['scan',uiT('重新扫描'),'gold']]);
 if(k==='scan'){if(await mayLeave()){adopt(await job(uiT('扫描变动…'),'scan'));return changesBox()}return}
 let [op,n,j]=k.split(':');if(op==='find')return jump(+n);if(op==='ws')return api('open',{kind:'externalWorkshop',id:list[n].items[j].workshop})
}

// Binary isolation of suspected mods. Creating or loading a trial never writes game settings.
function trialRound(d){
 const base=available(d.base),cache=new Map(base.map(i=>[identity(M[i]),i]));
 const get=keys=>keys.map(k=>cache.get(k)).filter(i=>i!=null);
 const suspects=get(d.left),shared=get(d.keep);
 const middle=Math.max(1,Math.ceil(suspects.length/2));
 function assemble(group){
  const need=new Set([...shared,...group]);
  for(let i of need){
    for(let dep of M[i].deps.filter(x=>!x.optional)){
      let p=base.find(n=>M[n].id===dep.id);if(p!=null)need.add(p)
    }
  }
  return base.filter(i=>need.has(i))
 }
 let a=assemble(suspects.slice(0,middle)),b=assemble(suspects.slice(middle));
 let included=suspects.filter(i=>a.includes(i)),excluded=suspects.filter(i=>!a.includes(i));
 return {base,suspects,shared,a,b,included,excluded,common:a.filter(i=>b.includes(i))}
}
async function beginDiagnosis(scope=order){
 if(prefs.diagnostic&&valid(prefs.diagnostic.base))return diagnose();
 if(!order.length)return notify(uiT('请先选择需要排查的播放集'));
 const base=profile(uiT('排查前的加载顺序'));
 const keep=order.filter(i=>!scope.includes(i)||M[i].id==='ModLaunchManager'||pins.includes(modKey(M[i])));
 let suspect=order.filter(i=>!keep.includes(i));
 if(!suspect.length)return notify(uiT('选中的项目都已锁定或固定在首位'));
 if(!await confirmBox(uiT('建立故障排查播放集？'),uiT('保留原来的 ')+order.length+uiT(' 个项目和顺序。按组测试 ')+suspect.length+uiT(' 个候选项，')+keep.length+uiT(' 个锁定或未选项作为共同基础。<p>每轮手动应用并启动测试，回来记录结果。组合冲突、版本问题和存档差异可能干扰判断，建议用单独的测试存档。</p>'),uiT('建立排查')))return;
 const toKey=i=>identity(M[i]);
 const d={base,keep:keep.map(toKey),left:suspect.map(toKey),previous:[],started:Date.now()};
 await persist(profiles,hidden,{diagnostic:d});resetSelection();return diagnose()
}
async function loadTrial(list,name,enabled){
 if(!await mayLeave()||!await protect(list))return false;
 const p=profile(nameFor(name),list,enabled);
 const n=await saveNew({...p,note:uiT('自动生成的排查播放集，可载入对比。不会覆盖你的常用播放集。')});
 return useProfile(n,true)
}
async function diagnose(){
 while(true){
   let d=prefs.diagnostic;
   if(!d||!valid(d.base))return beginDiagnosis();
   let {suspects,base,a,b,included,excluded,common}=trialRound(d),round=d.previous.length+1;
   const changedDisk=missingItems(d.base).length||comparison(d.base).wrong.length;
   let blocked=!excluded.length||!included.length||changedDisk;
   let body='<div data-room class="intro"><span class="hubCat"></span><div><strong>'+uiF('第 {0} 轮',round)+' · '+suspects.length+uiT(' 个待排查项目</strong><p class="sub">原列表 ')+d.base.items.length+uiT(' 项。各组自动带上所需的前置和锁定项目，并保留原本的加载次序。</p></div></div>');
   if(changedDisk)body+=uiT('<p class="red">排查期间有项目缺失或版本变化，请恢复原有文件或重新开始。</p>');
   if(!blocked){
     body+=uiT('<p>先载入 A 组，应用后进游戏复现问题，再从“工具 → 故障排查”记录结果。若问题仍出现，继续拆分 A 组。若问题消失，下一轮测试未包含的项目。</p>');
   }else if(suspects.length===1)body+=uiT('<p class="amber">剩余候选　')+shortNames(suspects)+uiT('。分别用包含它的 A 组和去掉它的 B 组复核，确认后再决定是否停用。</p>');
   else if(!changedDisk)body+=uiT('<p class="amber">剩余项目因前置关系无法继续二分，建议结合日志或选取更小范围重新排查。</p>');
   body+=uiT('<div class="profileRow"><b>测试 A 组 · ')+a.length+uiT(' 个</b><p>')+shortNames(included)+'</p><div class="chips">'+choice('a',uiT('载入 A 组'),'gold')+choice('b',uiT('载入 B 组 · ')+b.length)+' '+choice('original',uiT('载入原列表'))+uiT('</div></div><details class="diffGroup"><summary>两组共用 · ')+common.length+uiT(' 个</summary><p>')+names(common)+uiT('</p></details><details class="diffGroup"><summary>全部待排查项</summary><p>')+names(suspects)+uiT('</p></details><p class="sub">二分适合定位单一故障。若两组都正常，检查不同组间的互斥和资源覆盖。退出窗口会保留进度，结束排查只清除排查进度。</p>');
   let act=await box(uiT('故障排查'),body,[['close',uiT('稍后再试')],['end',uiT('结束排查')],...(d.previous.length?[['back',uiT('上轮')]]:[]),...(!blocked?[['yes',uiT('A 组仍有问题'),'primary'],['no',uiT('A 组问题消失'),'gold']]:[])]);
   if(act==='close')return;
   if(act==='end'){
     let ans=await box(uiT('结束故障排查？'),uiT('可同时将排查前的完整列表保存为独立播放集并载入。缺失项目会保留，应用前请确认。'),[['close',uiT('返回')],['stop',uiT('仅结束')],['restore',uiT('载入排查前配置'),'gold']]);
     if(ans==='close')continue;
     if(ans==='restore'){
       if(!await mayLeave()||!await protect(base))continue;
       let index=await saveNew({...compact(d.base),name:nameFor(uiT('排查前的加载顺序'))});
       await useProfile(index,true)
     }
     await persist(profiles,hidden,{diagnostic:null});notify(uiT('已结束排查，未改动游戏设置'));return
   }
   if(act==='a'||act==='b'){
    if(!changedDisk)await loadTrial(act==='a'?a:b,uiT('排查 ')+round+' · '+act.toUpperCase()+uiT(' 组'),true);
    else await box(uiT('请重新排查'),uiT('MOD 文件或版本已变更。请结束本次排查后重新开始。'));
    return
   }
   if(act==='original'){await compareAndUse(d.base);return}
   let next={...d,previous:d.previous.slice()};
   if(act==='back')next.left=next.previous.pop();
   if(act==='yes'||act==='no'){
     let expected=JSON.stringify([true,...a]);
     if(live()!==expected&&!await confirmBox(uiT('尚未检测到应用 A 组'),uiT('当前游戏配置和 A 组不同。请确认你已在这套配置下复现过问题。'),uiT('仍然记录结果')))continue;
     next.previous.push(d.left);next.left=(act==='yes'?included:excluded).map(i=>identity(M[i]))
   }
   await persist(profiles,hidden,{diagnostic:next})
 }
}


// Optional pairwise load constraints, shared only by this installation.
function sortRules(){
 return Array.isArray(prefs.orderRules)?prefs.orderRules.filter(p=>Array.isArray(p)&&p.length===2&&p.every(k=>typeof k==='string')):[]
}
function pinnedBefore(i,list){
 const key=modKey(M[i]),need=new Set(sortRules().filter(p=>p[1]===key).map(p=>p[0]));
 return need.size?list.filter(j=>need.has(modKey(M[j]))):[]
}
function describeRule(pair){
 return pair.map(key=>M.find(m=>modKey(m)===key)?.name||key.slice(key.indexOf('|')+1)+uiT('（缺失）')).join(' → ')
}
async function sortRulesBox(i=-1){
 while(true){
  const q=sortRules(),here=M[i],key=here?modKey(here):'';
  const rows=q.map((p,n)=>({p,n})).filter(t=>!key||t.p.includes(key));
  const choices=M.map((m,j)=>({m,j})).filter(t=>t.j!==i).sort((a,b)=>collation.compare(a.m.name,b.m.name));
  const options=choices.map(t=>'<option value="'+t.j+'">'+esc(t.m.name+' · '+t.m.id)+'</option>').join('');
  const body=uiT('<div data-room class="intro"><span class="hubCat"></span><div><strong>固定先后关系</strong><p class="sub">只在两个 MOD 同时启用时生效。冲突检查会提醒，点“依赖排序”时统一调整。规则仅在本机保存，不会随着联机码发送。</p></div></div>')+
   (choices.length&&M.length>1?'<div class="orderEdit">'+(here?'<b>'+esc(here.name)+'</b>':uiT('<label>第一个 MOD<select id="firstMod">')+options+'</select></label>')+
    uiT('<label>顺序<select id="ruleSide"><option value="before">排在此 MOD 之前</option><option value="after">排在此 MOD 之后</option></select></label>')+
    uiT('<label>目标 MOD<select id="secondMod">')+options+'</select></label></div><div class="secondaryActions">'+choice('save',uiT('添加规则'),'gold','plus')+'</div>':'')+
   '<h3>'+(here?uiT('相关规则'):uiT('所有规则'))+' · '+rows.length+'</h3>'+
   (rows.map(({p,n})=>{
    const first=order.findIndex(j=>modKey(M[j])===p[0]),last=order.findIndex(j=>modKey(M[j])===p[1]);
    return '<div class="setting"><div class="grow"><b>'+esc(describeRule(p))+'</b><div class="sub">'+(first<0||last<0?uiT('未同时启用'):first<last?uiT('顺序正确'):uiT('<span class="amber">需要调整</span>'))+'</div></div>'+choice('remove:'+n,uiT('移除'),'small red')+'</div>'
   }).join('')||uiT('<p class="sub">还没有规则。箭头左侧的 MOD 会排在右侧之前。</p>'));
  let prompt=box(uiT('自定义加载顺序'),body,[['close',uiT('关闭')],...(here?[['all',uiT('全部规则')]]:[]),['sort',uiT('依赖排序'),'gold']]);
  if(!here&&$('#secondMod'))$('#secondMod').selectedIndex=1;
  let [ans,r]=String(await prompt).split(':');
  if(ans==='close')return;
  if(ans==='all'){i=-1;continue}
  if(ans==='sort')return act('sort',$('body'));
  let next=q.slice();
  if(ans==='remove')next.splice(+r,1);
  if(ans==='save'){
    let a=here?i:+$('#firstMod').value,b=+$('#secondMod').value;
    if($('#ruleSide').value==='after')[a,b]=[b,a];
    if(modKey(M[a])===modKey(M[b])){await box(uiT('请调整规则'),uiT('请选择两个不同的 MOD。'));continue}
    if(M[b].id==='ModLaunchManager'){await box(uiT('请调整规则'),uiT('Mod Launch Manager 启用时固定在第一位，无法将其他 MOD 排在它之前。'));continue}
    const ka=modKey(M[a]),kb=modKey(M[b]);
    next=next.filter(p=>!(p.includes(ka)&&p.includes(kb)));
    next.push([ka,kb]);
    // Check only paths reachable from the required earlier item, including currently disabled dependencies.
    function dependsOn(start,target,seen=new Set()){
      if(start===target)return true;
      if(seen.has(start))return false;
      seen.add(start);
      const m=M[start],before=new Set(next.filter(p=>p[1]===modKey(m)).map(p=>p[0]));
      for(let j=0;j<M.length;j++){
        let item=M[j];
        if(before.has(modKey(item))||m.deps.some(d=>!d.optional&&d.id===item.id)||m.after.includes(item.id)||item.before.includes(m.id)){
          if(dependsOn(j,target,seen))return true
        }
      }
      return false
    }
    if(dependsOn(a,b)){await box(uiT('顺序规则有循环'),uiT('这条规则与已有前置关系或其他规则矛盾，未保存。'));continue}
  }
  await persist(profiles,hidden,{orderRules:next});draw()
 }
}
async function newSetFromRow(i){
 const name=await ask(uiT('保存此 MOD 和必要前置'),nameFor(M[i].name));
 if(name){await saveNew(profile(name,sorted([i],true),true));notify(uiT('已另存“')+name+uiT('”，当前列表保持不变'))}
}

