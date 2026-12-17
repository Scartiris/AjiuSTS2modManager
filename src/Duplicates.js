// The scanner groups manifest IDs using OrdinalIgnoreCase, independently of enablement.
// Titles, filenames and the number of children in a Workshop item are not identities.
const sharedInstalls=new Map();
function indexDuplicates(){
 sharedInstalls.clear();
 M.forEach((m,i)=>{
   if(!m.sharedInstallId)return;
   if(!sharedInstalls.has(m.sharedInstallId))sharedInstalls.set(m.sharedInstallId,[]);
   sharedInstalls.get(m.sharedInstallId).push(i)
 })
}
const copiesFor=i=>sharedInstalls.get(M[i]?.sharedInstallId);
const isCopy=i=>!!copiesFor(i);
const bothActive=g=>g.filter(i=>order.includes(i)).length>1;
const duplicateNote='存在相同 ID 的其他 MOD，请检查重复安装。';
function modWarnings(m){
 return m.warnings.filter(s=>!m.sharedInstallId||s!==duplicateNote).map(uiNative)
}
function scanNotices(){
 const keys=new Set([...sharedInstalls.keys()].map(k=>'重复的 MOD ID '+k+'：'));
 return state.warnings.filter(s=>!s.startsWith('重复的 MOD ID ')||![...keys].some(x=>s.startsWith(x))).map(uiNative)
}
function duplicateBadge(i){
 if(!isCopy(i))return '';
 return btn('copies',uiT('重复'),'copy','duplicateBadge',uiT('本地和创意工坊中都找到了这个 MOD ID。点击核对版本与文件。'))
}
function copyStatus(g){
 return bothActive(g)?uiT('已同时启用多份'):g.some(i=>order.includes(i))?uiT('仅启用了一份'):uiT('全部未启用')
}
function duplicateDetails(i){
 const g=copiesFor(i);if(!g)return '';
 return '<button class="duplicateCall" data-do="copies">'+icon('copy',17)+'<span><b>'+uiT('本地与工坊重复')+'</b><small>'+copyStatus(g)+'</small></span><i>›</i></button>'
}
function duplicateSummary(){
 return sharedInstalls.size?'<button class="duplicateSummary" data-choice="copies">'+icon('copy',17)+'<b>'+uiT('本地与工坊重复')+' · '+sharedInstalls.size+'</b><span>'+uiT('查看重复版本')+' ›</span></button>':''
}
function duplicateFiles(g,hashes){
 const versions=new Set(g.map(i=>M[i].version||''));
 const compare=hashes?new Set(hashes).size===1?'<b class="green">'+uiT('主文件一致')+'</b>':'<b class="red">'+uiT('主文件不同')+'</b>':'';
 const sameSource=g.length>2;
 const active=g.filter(i=>order.includes(i)),both=active.length>1;
 const copies=g.map((i,j)=>{
   const m=M[i],enabled=order.includes(i),isOnly=enabled&&!both;
   return '<div class="copyCard '+(enabled?'active':'')+'"><div class="copySource">'+icon(m.workshop?'steam':'folder',17)+'<b>'+uiT(m.workshop?'创意工坊':'本地 MOD')+'</b>'+
      '<small class="'+(enabled?(both?'red':'green'):'sub')+'">'+(enabled?uiF('已启用 · 第 {0} 位',order.indexOf(i)+1):uiT('未启用'))+'</small></div>'+
      '<div class="copyCaption">'+thumb(m)+'<div><b>'+esc(m.name)+'</b><div class="sub">'+(version(m)||uiT('未注明版本'))+(m.workshop?'　#'+esc(m.workshop):'')+'</div></div></div>'+
      '<div class="path">'+esc(m.manifest)+'</div><div class="sub">'+esc(m.updated)+' · '+humanBytes(m.bytes)+'</div>'+
      (hashes?'<div class="copyHash" title="SHA-256 · '+esc(hashes[j])+'">'+esc(hashes[j].slice(0,18))+'…</div>':'')+
      '<div class="chips">'+choice('jump:'+i,uiT('定位'),'small','search')+choice('dir:'+i,uiT('目录'),'small','folder')+
      (sameSource||isOnly?'':choice('keep:'+i,enabled?uiT('保留这份启用'):uiT('用这份'),'small gold'))+'</div></div>'
 }).join('');
 return '<section class="copyGroup"><div class="copyHead"><strong>'+esc(M[g[0]].sharedInstallId)+'</strong><small class="'+(both?'red':'sub')+'">'+copyStatus(g)+'</small></div>'+
    '<div class="copyGrid">'+copies+'</div>'+(sameSource?'<p class="red">'+uiT('存在同一来源的多份副本，游戏无法区分。请先整理同一来源目录。')+'</p>':'')+
    '<div class="copyBottom">'+(versions.size>1?'<b class="amber">'+uiT('版本不一致')+'</b>':'')+compare+choice('check:'+g[0],uiT('核对主文件'),'small','shield')+'</div></section>'
}
async function useCopy(i){
 const group=copiesFor(i);if(!group||group.length!==2)return false;
 const enabled=order.filter(index=>group.includes(index));
 if(!enabled.length){await toggle(i);return order.includes(i)}
 if(enabled.length===1&&enabled[0]===i)return false;
 const position=Math.min(...enabled.map(n=>order.indexOf(n)));
 const next=order.filter(k=>!group.includes(k));
 next.splice(position,0,i);pin(next);
 if(!await protect(next))return false;
 const pending=next.filter(n=>M[n].deps.some(d=>!d.optional&&!next.some(k=>M[k].id===d.id)&&
    (n===i||enabled.some(k=>M[k].id===d.id))));
 const conflicts=getConflicts(next).filter(p=>p.a===i||p.b===i);
 const extra=pending.length||conflicts.length?'<p class="amber">'+uiT('请先核对前置与顺序。')+' '+names([...new Set([...pending,...conflicts.flatMap(p=>[p.a,p.b])])])+'</p>':'';
 const m=M[i];
 const html='<strong>'+esc(m.name)+'　'+(version(m)||uiT('未注明版本'))+'　·　'+uiT(m.workshop?'创意工坊':'本地 MOD')+'</strong><p class="path">'+esc(m.path)+'</p><p>'+uiT('将停用同组的其他副本，沿用原加载位置。只调整当前草稿，可撤销。其他播放集、文件与订阅保持不变。')+'</p>'+extra;
 if(!await confirmBox(uiT('在当前列表中只启用这份？'),html,uiT('使用当前副本')))return false;
 change(next);jump(i);notify(uiT('已切换启用来源，可按 Ctrl+Z 撤销。'));
 return true
}
async function duplicateBox(i=-1){
 let group=copiesFor(i),proof=new Map();
 while(true){
  const groups=group?[group]:[...sharedInstalls.values()].sort((a,b)=>Number(bothActive(b))-Number(bothActive(a)));
  let body='<div class="duplicateList" data-room><p class="sub">'+uiT('同一 ID 的本地版和工坊版均已安装。红色表示重复安装，即使只启用一份仍会标记。')+'</p>'+
    groups.map(g=>duplicateFiles(g,proof.get(g[0]))).join('')+'<p class="sub">'+uiT('核对主文件时只读取清单及声明的 DLL 和 PCK，不比较个人设置与其他文件。')+'</p></div>';
  if(!groups.length)return box(uiT('重复安装'),uiT('未发现本地与创意工坊重复安装的 MOD。'));
  const ans=await box(uiT('本地与工坊重复')+' · '+sharedInstalls.size,body,[['close',uiT('关闭')],...(group&&sharedInstalls.size>1?[['all',uiT('查看全部重复项')]]:[]),['filter',uiT('只看重复项'),'gold']]);
  if(ans==='close')return;
  if(ans==='filter'){
    resetSelection();selected=-1;
    for(const s of ['on','off']){$('#'+s+' select').value='duplicates';$('#'+s+' .types').value='';$('#'+s+' input').value='';$('#'+s+' .scroll').scrollTop=0}
    draw();notify(uiT('已在列表中标出重复安装的 MOD。'));return
  }
  if(ans==='all'){group=null;continue}
  const [kind,num]=ans.split(':'),n=Number(num);
  if(!copiesFor(n))return;
  if(kind==='jump')return jump(n);
  if(kind==='dir'){await api('open',{kind:'mod',index:n});continue}
  if(kind==='keep'&&await useCopy(n))return;
  if(kind==='check'){
    try{proof.set(n,await job(uiT('正在核对重复 MOD 的主文件…'),'hashes',{indices:copiesFor(n)}))}
    catch(e){await box(uiT('核对主文件'),esc(e.message))}
  }
 }
}
