// Pointer capture keeps list moves inside WebView2 even when external file drops
// are disabled. A move commits exactly once, after any dependency confirmations.
// Keep absolute install paths out of the shelf. Separate multiple copies of an
// identical source, ID and Workshop item by scan order only if needed.
function shelfKeys(){
 const seen=new Map();
 return M.map(m=>{
   const key=identity(m),n=seen.get(key)||0;
   seen.set(key,n+1);
   return n?key+'#'+n:key
 })
}
function shelfOrder(keys=shelfKeys()){
 const known=new Map(indexList(state.config.items).map((i,n)=>[i,n]));
 const priority=new Map((Array.isArray(prefs.shelf)?prefs.shelf:[]).map((k,n)=>[k,n]));
 return M.map((m,i)=>i).sort((a,b)=>{
   let x=priority.get(keys[a]),y=priority.get(keys[b]);
   return (x??Infinity)-(y??Infinity)||(known.get(a)??Infinity)-(known.get(b)??Infinity)||a-b
 })
}
function dragGrip(lock,on,n){
 const title=lock?uiT('Mod Launch Manager 启用时固定排在首位'):on?uiT('按住整行拖动，调整加载顺序'):uiT('拖动整理，拖到右栏启用');
 return '<span class="grip'+(lock?' fixed':'')+'" title="'+esc(title)+'">'+(on?'<span class="rank">'+(n+1)+'</span>':'')+
 (lock?icon('pin',12):'<svg viewBox="0 0 10 16" aria-hidden="true" fill="currentColor" width="10" height="16"><circle cx="2.5" cy="3" r="1.4"/><circle cx="7.5" cy="3" r="1.4"/><circle cx="2.5" cy="8" r="1.4"/><circle cx="7.5" cy="8" r="1.4"/><circle cx="2.5" cy="13" r="1.4"/><circle cx="7.5" cy="13" r="1.4"/></svg>')+'</span>'
}
function dropIndex(list,point){
 if(point.anchor==null)return point.after?list.length:0;
 const n=list.indexOf(point.anchor);
 return n<0?-1:n+Number(point.after)
}
let dragWriting=false;
async function commitDrop(item,point){
 if(dragWriting||!point||item.mods!==M||item.snapshot!==current()||working||modal.open||!$('#veil').hidden)return;
 const {side,group,i}=item;
 if(!group.length||group.some(n=>!M[n]||order.includes(n)!==(side==='on')))return;
 if(side===point.side&&group.includes(point.anchor))return;
 dragWriting=true;
 try{
  const valid=()=>item.mods===M&&item.snapshot===current();
  if(point.side==='off'&&side==='on'){
    if(group.length>1)await toggleBatch(group,false);
    else await toggle(i);
    return
  }
  const resetView=!atPriority(point.side);
  const sort={...prefs.sort,[point.side]:{field:'priority',desc:false}};
  if(point.side==='off'){
    const keys=shelfKeys(),all=shelfOrder(keys),rest=all.filter(k=>!group.includes(k));
    const pos=dropIndex(rest,point);if(pos<0)return;
    rest.splice(pos,0,...group);
    const shelf=rest.map(k=>keys[k]);
    if(!resetView&&rest.join()===all.join())return;
    const prior={shelf:prefs.shelf||[],off:displaySort('off')};
    await persist(profiles,hidden,{sort,shelf});
    if(!valid())return;
    undo.push([master,order.slice(),prior]);if(undo.length>100)undo.shift();redo=[];
    resetSelection();selected=i;draw();reveal(i);
    notify(uiT('已整理未启用列表，游戏加载顺序保持不变。'));return
  }
  let next,adding=[];
  if(side==='off'){
    // Resolve only dependencies needed for the incoming block. Sorting the entire
    // playlist here would reorder unrelated mods when a single item is dropped.
    const missing=new Set(),extra=new Set(),already=new Set(order);
    for(const n of group){
      const deps=depsFor(n,[...order,...group]);
      for(const k of deps.extra)if(!already.has(k))extra.add(k);
      for(const name of deps.missing)missing.add(name)
    }
    if(missing.size)throw Error(uiT('缺少前置 MOD，请先安装 ')+[...missing].join(uiT('、')));
    adding=sorted([...new Set([...extra,...group])]).filter(n=>!already.has(n));
    if(group.length>1){
      if(!await confirmBox(uiT('批量启用？'),uiT('共将启用 ')+adding.length+uiT(' 项，含必要前置。<p>')+shortNames(adding)+'</p>',uiT('启用')))return
    }else if(extra.size&&!await confirmBox(uiT('同时启用前置 MOD？'),uiT('此 MOD 还需要 ')+names([...extra])+uiT('。'),uiT('一起启用')))return;
    if(!valid()||!await precheck(adding)||!valid())return;
    next=order.slice()
  }else{
    adding=order.filter(n=>group.includes(n)&&M[n].id!=='ModLaunchManager');
    next=order.filter(n=>!adding.includes(n))
  }
  if(!adding.length)return;
  let pos=dropIndex(next,point);if(pos<0)return;
  pos=Math.max(+hasMLM(),pos);
  const wanted=pos;
  if(side==='off'){
    // Newly enabled items must follow prerequisites that were already enabled.
    for(const n of adding)for(const dep of M[n].deps){
      if(!dep.optional)pos=Math.max(pos,next.findIndex(k=>M[k].id===dep.id)+1)
    }
  }
  next.splice(pos,0,...adding);pin(next);
  if(resetView)await persist(profiles,hidden,{sort});
  if(!valid())return;
  const stayed=next.join()===order.join();
  selected=i;
  if(stayed){if(resetView)draw();else focusRow(i)}
  else change(next);
  reveal(i);
  const n=order.indexOf(i)+1;
  const summary=adding.length>1?uiF('已移动 {0} 项，起始位置为第 {1} 位',adding.length,Math.min(...adding.map(k=>order.indexOf(k)))+1):uiF('实际加载位置已改为第 {0} 位',n);
  if(!stayed||resetView)notify((pos>wanted?uiT('已排在前置 MOD 后')+' · ':'')+(resetView?uiT('已切回加载顺序')+' · ':'')+summary+(!stayed?' · '+uiT('Ctrl+Z 撤销'):''))
 }finally{dragWriting=false;paintWorkshop()}
}
async function stepHistory(back){
 if(dragWriting||drag>=0||working||modal.open)return;
 dragWriting=true;
 try{await restoreHistory(back)}finally{dragWriting=false}
}
async function restoreHistory(back){
 const list=back?undo:redo,target=back?redo:undo;
 if(!list.length)return notify(uiT(back?'没有可撤销的调整':'没有可重做的调整'));
 const last=list.at(-1),prior=last[2];
 if(!await protect(last[1])||list.at(-1)!==last)return;
 if(prior){
   const snapshot={shelf:prefs.shelf||[],off:displaySort('off')};
   await persist(profiles,hidden,{shelf:prior.shelf,sort:{...prefs.sort,off:prior.off}});
   if(list.at(-1)!==last)return;
   target.push([master,order.slice(),snapshot])
 }else target.push([master,order.slice()]);
 resetSelection();[master,order]=list.pop();draw();scheduleLayout()
}
function bindModDrag(){
 let hold=null,ghost=null,marker=null,frame=0,oldTime=0,suppress=false;
 const byRow=n=>$('.deck .row[data-i="'+n+'"]');
 function reset(){
   const old=hold;hold=null;drag=-1;
   if(frame)cancelAnimationFrame(frame);
   frame=0;oldTime=0;
   if(old?.node.hasPointerCapture?.(old.pointer))old.node.releasePointerCapture(old.pointer);
   if(!old?.moving)return;
   document.body.classList.remove('movingMods');
   $$('.row.dragging,.scroll.landing').forEach(el=>el.classList.remove('dragging','landing'));
   ghost?.remove();marker?.remove();marker=ghost=null;
   suppress=true;setTimeout(()=>{suppress=false},0);
   paintWorkshop()
 }
 function zone(){
   const el=document.elementFromPoint(hold.x,hold.y);
   return el?.closest('.deck .scroll')
 }
 function update(sc){
   if(!hold||!hold.moving)return null;
   if(hold.sc!==sc){
     hold.sc?.classList.remove('landing');hold.sc=sc;sc?.classList.add('landing')
   }
   const {x,y,group,side}=hold;
   const l=Math.max(5,Math.min(innerWidth-ghost.offsetWidth-7,x+15)),t=y+18+ghost.offsetHeight<innerHeight?y+18:y-ghost.offsetHeight-15;
   ghost.style.transform='translate('+l+'px,'+Math.max(4,t)+'px)';
   marker.hidden=true;
   const label=ghost.querySelector('small');
   if(!sc){label.textContent=uiT('移至列表中松开');return null}
   const target=sc.dataset.side,bounds=sc.getBoundingClientRect(),disabling=target==='off'&&side==='on';
   if(disabling){
     label.textContent=uiT('松开以停用');
     return {side:target,anchor:null,after:true}
   }
   let row=document.elementFromPoint(x,y)?.closest('.row'),after=true;
   const rows=sc.querySelectorAll('.row');
   if(!row){
     if(rows.length){
       // Empty gutters are mapped to the nearest row, including a filtered list.
       let low=0,high=rows.length-1;
       while(low<high){const mid=(low+high)>>1;if(rows[mid].getBoundingClientRect().bottom<y)low=mid+1;else high=mid}
       row=rows[low]
     }
   }
   let line=bounds.top+10,anchor=null;
   if(row){
      const r=row.getBoundingClientRect();anchor=+row.dataset.i;
      after=y>=r.top+r.height/2;
      if(target==='on'&&M[anchor]?.id==='ModLaunchManager')after=true;
      line=after?r.bottom:r.top
   }
   if(target===side&&group.includes(anchor)){
     label.textContent=uiT('原位置');return null
   }
   const point={side:target,anchor,after};
   if(target==='off')label.textContent=uiT('只整理未启用列表');
   else{
     const rest=order.filter(k=>side==='off'||!group.includes(k));
     const position=Math.max(+hasMLM(),dropIndex(rest,point))+1;
     label.textContent=(side==='off'?uiT('启用')+' · ':'')+uiF('插入第 {0} 位',position)+(!atPriority(target)?' · '+uiT('切回加载顺序'):'')
   }
   marker.style.width=(sc.clientWidth-15)+'px';
   marker.style.transform='translate('+(bounds.left+9)+'px,'+Math.max(bounds.top+2,Math.min(line-1,bounds.bottom-4))+'px)';
   marker.hidden=false;
   return point
 }
 function tick(time){
   if(!hold?.moving)return;
   const sc=zone();
   if(sc){
     const rect=sc.getBoundingClientRect(),edge=Math.min(56,rect.height/4);
     const rate=Math.max(-1,Math.min(1,Math.min(0,(hold.y-rect.top-edge)/edge)+Math.max(0,(hold.y-rect.bottom+edge)/edge)));
     if(rate)sc.scrollTop+=Math.sign(rate)*Math.max(1,Math.abs(rate)*Math.min(34,oldTime?time-oldTime:16)*.82)
   }
   oldTime=time;update(sc);frame=requestAnimationFrame(tick)
 }
 document.addEventListener('pointerdown',e=>{
    suppress=false;
    if(hold){reset();return}
    if(!state||dragWriting||modal.open||working||!$('#veil').hidden||e.button!==0||e.isPrimary===false||e.target.closest('button,input,select,a,textarea'))return;
    const row=e.target.closest('.deck .row[data-i]');
    if(!row||row.classList.contains('anchored'))return;
    const side=row.closest('.deck').id,i=+row.dataset.i;
    if(e.pointerType==='touch'&&!e.target.closest('.grip'))return;
    hold={i,side,node:row,mods:M,snapshot:current(),pointer:e.pointerId,startX:e.clientX,startY:e.clientY,moving:false};
 });
 document.addEventListener('pointermove',e=>{
   if(!hold||hold.pointer!==e.pointerId)return;
   if(!(e.buttons&1)||!hold.node.isConnected||working||modal.open||!$('#veil').hidden||M!==hold.mods||hold.snapshot!==current()){reset();return}
   hold.x=e.clientX;hold.y=e.clientY;
   if(!hold.moving){
     if(Math.hypot(hold.startX-hold.x,hold.startY-hold.y)<5)return;
     const {i,side}=hold;
     hold.group=selectionSide===side&&selection.has(i)?selectedOrdered().filter(k=>side!=='on'||M[k].id!=='ModLaunchManager'):[i];
     if(!hold.group.length){reset();return}
     dismissMenus();drag=i;hold.moving=true;document.body.classList.add('movingMods');
     try{hold.node.setPointerCapture(hold.pointer)}catch{}
     for(const n of hold.group)byRow(n)?.classList.add('dragging');
     ghost=document.createElement('div');ghost.id='movePreview';
     marker=document.createElement('div');marker.id='insertHere';marker.hidden=true;
     ghost.innerHTML=icon('exchange',18)+'<div><strong></strong><small></small></div>';
     ghost.querySelector('strong').textContent=hold.group.length>1?uiF('移动 {0} 个 MOD',hold.group.length):M[i].name;
     document.body.append(marker,ghost);frame=requestAnimationFrame(tick)
   }
   e.preventDefault();update(zone())
 },{passive:false});
 document.addEventListener('pointerup',e=>{
    if(!hold||hold.pointer!==e.pointerId)return;
    if(!hold.moving){reset();return}
    e.preventDefault();hold.x=e.clientX;hold.y=e.clientY;
    const item=hold,point=update(zone());
    reset();commitDrop(item,point).catch(report)
 },true);
 document.addEventListener('pointercancel',reset,true);
 document.addEventListener('lostpointercapture',e=>{if(hold?.moving&&hold.node===e.target)reset()},true);
 document.addEventListener('dragstart',e=>{if(e.target.closest('.deck .row'))e.preventDefault()});
 document.addEventListener('click',e=>{
   if(suppress&&e.detail!==0){e.preventDefault();e.stopImmediatePropagation();suppress=false}
 },true);
 document.addEventListener('keydown',e=>{
    if(!hold?.moving)return;
    if(e.key==='Escape')reset();e.preventDefault();e.stopImmediatePropagation()
 },true);
 window.addEventListener('blur',reset);
 window.addEventListener('resize',reset);
 document.addEventListener('visibilitychange',()=>{if(document.hidden)reset()});
 document.addEventListener('contextmenu',e=>{if(hold?.moving){e.preventDefault();e.stopImmediatePropagation();reset()}},true)
}
