// Background workshop art and an offline searchable gallery. Many manifests may share a Steam item.
let connectedForArt=false,coverTask=null,clientArtBusy=false,coverMeter='',autoTimer=0,coverMessage='',requestIds=new Set();
const invalidPictures=new Set();
const previewImages=new Map();
const countSteam=()=>new Set(M.map(m=>m.workshop).filter(Boolean)).size;
const isOnlineImage=m=>!!m?.online?.image?.startsWith('data:image/jpeg;base64,')&&!invalidPictures.has(m.online.image);
function pictureUrl(bytes){
 if(!bytes||invalidPictures.has(bytes)||!bytes.startsWith('data:image/jpeg;base64,'))return '';
 if(!previewImages.has(bytes)){
  let raw;
  try{raw=atob(bytes.slice(bytes.indexOf(',')+1))}catch{invalidPictures.add(bytes);return ''}
  if(raw.length<12||raw.charCodeAt(0)!==255||raw.charCodeAt(1)!==216){invalidPictures.add(bytes);return ''}
  let body=new Uint8Array(raw.length);
  for(let j=0;j<raw.length;j++)body[j]=raw.charCodeAt(j);
  previewImages.set(bytes,URL.createObjectURL(new Blob([body],{type:'image/jpeg'})))
 }
 return previewImages.get(bytes)
}
function setCovers(data){
 countBundles();
 const keep=new Set();
 for(let m of M){
  if(m.localImage===undefined)m.localImage=m.image||'';
  m.online=data?.items?.[m.workshop];
  const bytes=isOnlineImage(m)?m.online.image:'';
  m.image=pictureUrl(bytes)||pictureUrl(m.localImage);
  if(bytes)keep.add(bytes);
  if(m.localImage)keep.add(m.localImage)
 }
 for(const [bytes,url] of previewImages){
  if(!keep.has(bytes)){URL.revokeObjectURL(url);previewImages.delete(bytes)}
 }
 state.covers=data||{items:{},images:0}
}
function missingCaption(m){
 if(!m.workshop)return uiT('未找到随包封面');
 if(coverMeter&&(!requestIds.size||requestIds.has(m.workshop)))return uiT('正在从工坊读取封面…');
 return uiNative(state.covers?.reports?.[m.workshop])||coverMessage||(prefs.autoCovers===false?uiT('自动补图已关闭'):uiT('暂无工坊封面'))
}
function modHero(i){
 const m=M[i],title=esc(m.name),source=isOnlineImage(m)?uiT('创意工坊封面'):uiT('随包预览');
 if(!m.image){
   return '<div class="hero modHero noPhoto" data-selected="'+i+'">'+thumb(m)+'<div class="noPhotoInfo"><strong title="'+title+'">'+title+'</strong><span class="photoStatus">'+esc(missingCaption(m))+'</span><div class="chips">'+(m.workshop&&!state.localOnly?btn('fetchArt',uiT('重新获取'),'reload','small',uiT('从工坊重新获取此 MOD 的封面'))+btn('clientArt',uiT('客户端补图'),'steam','plain small',uiT('从 Steam 客户端按编号补回此封面')):btn('dir',uiT('查看目录'),'folder','small'))+'</div></div></div>'
 }
 const url=esc(m.image);
 return '<button type="button" class="hero modHero seeCover" data-selected="'+i+'" data-do="modPhoto" title="'+source+' · '+title+uiT('　点击查看大图" aria-label="查看 ')+title+uiT(' 的封面">')+
   '<img class="ambience" aria-hidden="true" draggable="false" src="'+url+'"><span class="shade"></span><img class="banner" alt="'+title+'" draggable="false" src="'+url+'"><span class="zoomArt">'+icon('search',15)+uiT('查看大图</span></button>')
}
function recoverPhoto(m,url){
 if(!m||m.image!==url)return;
 const bytes=isOnlineImage(m)?m.online.image:m.localImage;
 if(!bytes)return;
 if(m.image.startsWith('blob:')){
    const obj=previewImages.get(bytes);if(obj===m.image)URL.revokeObjectURL(obj);
    previewImages.set(bytes,bytes);m.image=bytes
 }else{invalidPictures.add(bytes);m.image=isOnlineImage(m)?pictureUrl(m.online.image):pictureUrl(m.localImage)}
 for(const sibling of M)if(sibling.image===url)sibling.image=isOnlineImage(sibling)?pictureUrl(sibling.online.image):pictureUrl(sibling.localImage);
 const scroll=$('.inset')?.scrollTop||0;
 draw();if($('.inset'))$('.inset').scrollTop=scroll;
 if(modal.open&&$('#galleryGrid'))fillGallery()
}
function watchHero(i){
 const el=$('#detail .modHero'),img=el?.querySelector('.banner'),m=M[i];
 if(!img||!m)return;
 const url=m.image;
 const fail=()=>{if(el.isConnected&&M[selected]===m)recoverPhoto(m,url)};
 img.onerror=fail;
 if(img.complete&&!img.naturalWidth)queueMicrotask(fail)
}
document.addEventListener('error',e=>{
 let img=e.target;
 if(!img?.matches?.('.row img.tile')||!img.isConnected)return;
 const m=M[+img.closest('.row').dataset.i];
 recoverPhoto(m,img.getAttribute('src'))
},true);
function coverStats(){
 const all=countSteam(),online=new Set(M.filter(isOnlineImage).map(m=>m.workshop)).size;
 const local=M.filter(m=>m.image&&!isOnlineImage(m)).length;
 return {all,online,local,missing:all-online}
}
function showProgress(){
 const text=coverMeter||uiT('工坊封面');
 const homeClient=$('#detail .clientArtTip');
 if(homeClient)homeClient.hidden=!!coverMeter||clientArtBusy;
 const count=coverStats();
 const meter=$('#detail .roomLink[data-do=gallery] b');
 if(meter)meter.textContent=coverMeter&&count.missing?(coverMeter===uiT('读取中')?uiT('补图中…'):coverMeter):count.online+' / '+count.all;
 for(let b of $$('[data-do=gallery]')){
  b.classList.toggle('looking',!!coverMeter);
  b.title=coverMeter?uiT('后台识别工坊封面 · ')+coverMeter:uiT('工坊图库 · 浏览所有封面、补图与缓存设置');
  b.setAttribute('aria-label',b.title)
 }
 if($('#galleryMeter')){
   const reports=Object.values(state.covers?.reports||{});
   const first=reports[0]||'';
   let note=coverMessage||uiNative(state.covers?.warning)||uiNative(first)||(count.missing?(prefs.autoCovers===false?uiT('自动补图已关闭，可手动补全缺图'):uiT('可补全缺图或从 Steam 客户端读取')):'');
   if(!coverMeter&&state.covers?.portable)note=uiT('已从游戏目录恢复 ')+state.covers.portable+uiT(' 张封面')+(note?' · '+note:'');
   if(!coverMeter&&state.covers?.backups)note=uiT('已使用 ')+state.covers.backups+uiT(' 张备用封面')+(note?' · '+note:'');
   $('#galleryMeter').textContent=coverMeter?uiT('正在识别 ')+text:note
 }
 const hero=$('#detail .noPhoto'),m=M[selected];
 if(hero&&m){
   hero.querySelector('.photoStatus').textContent=missingCaption(m);
   const retry=hero.querySelector('[data-do=fetchArt]');
   if(retry)retry.disabled=clientArtBusy||!!coverMeter&&(!requestIds.size||requestIds.has(m.workshop));
   const clientButton=hero.querySelector('[data-do=clientArt]');if(clientButton)clientButton.disabled=clientArtBusy
 }
}
window.chrome.webview.addEventListener('message',e=>{
 if(e.data?.id==='coversProgress'&&coverTask){
   const n=e.data.data;coverMeter=n[0]+' / '+n[1];showProgress()
 }
});
function planCovers(){
 clearTimeout(autoTimer);
 coverMessage='';showProgress();
 if(state?.localOnly||!countSteam()||prefs.autoCovers===false||coverTask)return;
 autoTimer=setTimeout(async()=>{
    if(prefs.autoCovers===false||coverTask||clientArtBusy)return;
    const prior=M;
    try{
      if(connectedForArt&&prefs.clientAuto===true&&coverStats().missing&&!modal.open&&!working&&drag<0&&!state.running)
        await clientArtwork('',true);
      if(prior===M&&prefs.autoCovers!==false&&!coverTask)await fetchCovers('auto')
    }catch(e){coverMessage=e?.message||uiT('封面暂时不可用');showProgress()}
 },650)
}
async function fetchCovers(mode='all',only='',ids=[]){
 clearTimeout(autoTimer);
 while(coverTask){
  if(mode==='auto')return coverTask;
  try{await coverTask}catch{}
 }
 if(!countSteam())return;
 const prior=M,wasAuto=mode==='auto'||(mode==='direct'&&clientSilent);
 const work=async()=>{
   requestIds=new Set(only?[only]:ids);coverMeter=uiT('读取中');coverMessage='';showProgress();
   const data=await api('covers',{mode,only,ids});
   if(data.requested||!wasAuto||M!==prior||coverStats().missing){
     while((drag>=0||modal.open&&!$('#galleryGrid'))&&M===prior)await new Promise(resolve=>setTimeout(resolve,180));
     if(prior!==M)return data;
     const old=state.covers||{},live=new Set(M.map(m=>m.workshop).filter(Boolean));
     const next={...old,...data,archive:!!old.archive,portable:old.portable||0,isolated:old.isolated||0,warning:old.warning||'',items:{...old.items},reports:{...old.reports}};
     for(const [id,pic] of Object.entries(data.items||{}))if(live.has(id))next.items[id]=pic;
     for(const id of (only?[only]:ids.length?ids:live))delete next.reports[id];
     for(const [id,note] of Object.entries(data.reports||{}))if(live.has(id))next.reports[id]=note;
     next.total=live.size;
     for(const [id,before] of Object.entries(state.covers?.items||{})){
       if(before.image&&!invalidPictures.has(before.image)&&!next.items[id]?.image)next.items[id]={...before,...next.items[id],image:before.image}
     }
     // Do not remove artwork or selection from a new scan if a request completed late.
     setCovers(next);next.images=coverStats().online;tagMods();
     next.backups=Object.values(next.items).filter(r=>r.fallback).length;
     const sc=$('.inset')?.scrollTop||0;
     draw();if($('.inset'))$('.inset').scrollTop=sc;
     const relevant=only?[only]:ids.length?ids:[...new Set(M.map(m=>m.workshop).filter(Boolean))];
     const unmet=relevant.filter(id=>!next.items[id]?.image||invalidPictures.has(next.items[id].image)).length;
     if(data.failed&&unmet)coverMessage=uiT('工坊连接未完成，可从 Steam 客户端读取');
     else if(unmet&&data.requested)coverMessage=uiT('本次仍缺 ')+unmet+uiT(' 张工坊图，可稍后重试');
     if($('#galleryGrid')&&modal.open)fillGallery();
   }
   if(!wasAuto){
     const s=coverStats();
     if(only&&data.reports?.[only])notify(uiNative(data.reports[only])+uiT('，已保留可用的预览'),true);
     else if(data.failed&&!data.count)notify(uiT('Steam 资料暂时不可用，已保留缓存。可在工坊图库选择“客户端补图”。'),true);
     else if(only)notify(data.items?.[only]?.image?uiT('已识别该工坊项目封面'):uiT('暂未取得该项目封面，保留已有预览'));
     else notify(uiT('工坊封面 ')+s.online+' / '+s.all+'　'+(data.requested?uiT('已查询 ')+data.count+uiT(' 个项目'):uiT('暂无需要补全的项目'))+(data.failed?uiT('，暂未更新 ')+data.failed+uiT(' 个'):''),false,4200)
   }
   return data
 };
 coverTask=work();
 try{return await coverTask}catch(e){
  coverMessage=uiT('本次补图失败，可从 Steam 客户端读取');throw e
 }finally{
  coverTask=null;coverMeter='';requestIds.clear();showProgress();
  if(prior!==M)planCovers()
 }
}
let clientSilent=false;
async function clientArtwork(only='',automatic=false,fromGallery=false,explicit=false){
 if(state?.localOnly){if(!automatic)return startupReport();return}
 if(automatic&&!explicit&&!connectedForArt)return;
 if(clientArtBusy){if(!automatic)notify(uiT('正在从 Steam 客户端读取封面'));return}
 const prior=M;
 const missing=[...new Set(M.filter(m=>m.workshop&&!isOnlineImage(m)).map(m=>m.workshop))];
 const ids=only?[only]:missing.length?missing:[...new Set(M.map(m=>m.workshop).filter(Boolean))];
 if(!ids.length)return notify(uiT('当前没有已安装的工坊项目'));
 if(!automatic){
   const a=await box(uiT('从 Steam 客户端获取封面'),uiT('<p>使用本机已登录的 Steam，按编号读取 ')+ids.length+uiT(' 个工坊项目的预览图和标签。Steam 可能短暂显示游戏运行中。</p><p class="sub">只读取作品资料，保留现有订阅和游戏配置。可以在设置里关闭客户端自动补图。</p>'),[['close',uiT('取消')],...(prefs.clientAuto===true&&prefs.autoCovers!==false?[]:[['auto',uiT('以后自动补图')]]),['read',uiT('本次读取'),'gold']]);
   if(a==='close')return fromGallery?gallery():undefined;
   if(a==='auto')await persist(profiles,hidden,{autoCovers:true,clientAuto:true})
 }
 if(M!==prior||clientArtBusy)return;
 clearTimeout(autoTimer);
 clientArtBusy=true;clientSilent=automatic;showProgress();
 try{
   let n=await job(uiT('正在向 Steam 客户端查询工坊封面…'),'coverSources',{ids,background:automatic&&!explicit});
   if(n)connectedForArt=true;
   if(!n)throw Error(uiT('Steam 客户端未返回封面地址，请检查登录或联网状态'));
   if(M!==prior)return;
   if(fromGallery&&!modal.open)gallery().catch(report);
   await fetchCovers('direct',only,ids)
 }catch(e){
   connectedForArt=false;
   coverMessage=e?.message||uiT('客户端未返回封面');
   if(!automatic)report(e)
 }finally{clientArtBusy=false;clientSilent=false;showProgress()}
}
async function refreshCovers(only='',mode='all'){
 const n=only?1:countSteam();
 if(!n)return notify(uiT('当前没有已安装的工坊项目'));
 if(mode==='all'&&!only&&!await confirmBox(uiT('刷新工坊封面和标签？'),uiT('通过 Steam 公开接口按编号核对 ')+n+uiT(' 个项目，更新封面、标题和标签，保存在本机。已有的封面和类型在离线时仍可使用。'),uiT('后台刷新')))return;
 return fetchCovers(mode,only)
}
async function seeModImage(i,back=false){
 const m=M[i];if(!m)return;
 const original=m.localImage&&isOnlineImage(m)&&m.online.image!==m.localImage;
 let useOriginal=false;
 while(true){
  let photo=useOriginal?pictureUrl(m.localImage):m.image;
  let source=!photo?uiT('暂无封面'):useOriginal||!isOnlineImage(m)?uiT('随包预览'):uiT('创意工坊封面');
  let items=[['close',back?uiT('返回图库'):uiT('关闭')],...(original?[['alt',useOriginal?uiT('工坊封面'):uiT('随包预览')]]:[]),['go',uiT('定位 MOD')],...(m.workshop&&!state.localOnly?[['reload',uiT('刷新此项')],['steam',uiT('Steam 工坊'),'gold']]:[])];
  let prompt=box(source+' · '+m.name,'<div class="photoStage" data-room>'+(photo?uiT('<img alt="预览图" src="')+esc(photo)+'">':'<div class="empty">'+thumb(m)+uiT('<p>此项目暂时没有可用的预览图</p></div>'))+'</div><div class="photoCaption"><span>'+esc(m.online?.title||m.name)+'</span><small>'+esc(m.workshop?uiT('工坊 #')+m.workshop:uiT('本地 MOD'))+'</small></div>',items);
  modal.classList.add('photo');
  let act=await prompt;
  if(act==='close')return back;
  if(act==='alt'){useOriginal=!useOriginal;continue}
  if(act==='reload'){await refreshCovers(m.workshop);continue}
  if(act==='steam'){await api('open',{kind:'workshop',index:i});return back}
  if(act==='go'){jump(i);return false}
 }
}
let gallerySearch='',galleryFilter='all',galleryScroll=0;
function fillGallery(){
 const body=$('#galleryGrid');if(!body)return;
 let entries=new Map();
 for(const [i,m] of M.entries()){
   if(!m.workshop)continue;
   if(!entries.has(m.workshop))entries.set(m.workshop,[]);
   entries.get(m.workshop).push(i)
 }
 const match=gallerySearch.trim().toLowerCase().split(/\s+/);
 let counter=0;
 const cards=Array.from(entries.values()).map(list=>{
  const i=list.find(j=>M[j].image)??list[0];
  const m=M[i],title=m.online?.title||subscription(m)?.title||m.name;
  const enabled=list.some(j=>order.includes(j));
  if(galleryFilter==='missing'&&isOnlineImage(m)||galleryFilter==='on'&&!enabled)return '';
  if(!match.every(t=>list.some(j=>M[j].search.includes(t))))return '';
  counter++;
  return '<button class="galleryCard" data-choice="photo:'+i+'" title="'+esc(title+' · '+list.map(j=>M[j].name).join(' / ')+(state.covers?.reports?.[m.workshop]?'　'+uiNative(state.covers.reports[m.workshop]):''))+'"><div class="galleryPhoto">'+thumb(m)+
   (list.length>1?'<small>'+list.length+uiT(' 个子项</small>'):'')+'</div><div class="galleryLabel"><strong>'+esc(title)+'</strong><div><i class="'+(enabled?'dotLive':'')+'"></i>'+esc(isOnlineImage(m)?m.online?.fallback?uiT('备用封面'):uiT('工坊封面'):m.image?uiT('随包预览'):uiT('待补图'))+'　'+esc(uiT(m.kinds[0]))+'</div></div></button>'
 }).join('');
 body.innerHTML=cards||uiT('<p class="sub">没有符合条件的工坊项目。</p>');
 const s=coverStats();
 $('#galleryStats').textContent=uiT('已识别 ')+s.online+' / '+s.all+uiT(' 张工坊封面　·　显示 ')+counter+uiT(' 个项目');
 showProgress()
}
async function gallery(){
 gallerySearch='';galleryFilter='all';galleryScroll=0;
 while(true){
  let prompt=box(uiT('创意工坊图库'),'<div data-room class="galleryHeader"><div><strong id="galleryStats"></strong><div class="sub" id="galleryMeter"></div></div><div class="search">'+icon('search')+uiT('<input id="galleryQuery" type="search" placeholder="名称、标签或工坊编号" value="')+esc(gallerySearch)+uiT('"></div><select id="galleryFilter"><option value="all">全部项目</option><option value="on">已启用</option><option value="missing">缺少工坊封面</option></select></div><div id="galleryGrid"></div><p class="sub">绿点表示已启用。点图查看大图与来源，多个子项共用一张工坊封面。按工坊编号查询 Steam，不发送存档和本机路径。</p>'),[['close',uiT('关闭')],['backup',state.covers?.archive?uiT('更新备份'):uiT('备份封面')],...(state.localOnly?[]:[['auto',uiT('自动补图 · ')+(prefs.autoCovers===false?uiT('关'):uiT('开'))],['client',uiT('客户端补图')],['retry',uiT('补全缺图')],['refresh',uiT('刷新全部'),'gold']])]);
  if(state.localOnly)$('#galleryGrid').nextElementSibling.textContent=uiT('本地模式仅显示已有缓存和随包预览。点击查看大图和来源。');
  modal.classList.add('gallery');
  const q=$('#galleryQuery'),f=$('#galleryFilter');
  f.value=galleryFilter;
  q.oninput=f.onchange=()=>{gallerySearch=q.value;galleryFilter=f.value;fillGallery();$('#galleryGrid').scrollTop=0};
  fillGallery();$('#galleryGrid').scrollTop=galleryScroll;
  let [a,idx]=(await prompt).split(':');
  galleryScroll=$('#galleryGrid').scrollTop;
  if(a==='close')return;
  if(a==='photo'){if(!await seeModImage(+idx,true))return;continue}
  if(a==='client'){if(clientArtBusy){notify(uiT('正在从 Steam 客户端读取封面'));continue}return clientArtwork('',false,true)}
  if(a==='auto'){await persist(profiles,hidden,{autoCovers:prefs.autoCovers===false,clientAuto:false});planCovers();continue}
  if(a==='backup'){
    const n=coverStats();
    if(!n.online||!state.game){await box(uiT('尚无可备份的工坊图'),uiT('请先确认游戏目录并补全工坊封面。'));continue}
    if(coverTask||clientArtBusy){notify(uiT('请等本轮补图完成再备份'));continue}
    const ok=await confirmBox(state.covers?.archive?uiT('更新离线封面备份？'):uiT('在游戏目录备份封面？'),uiT('<p>将当前 ')+n.online+uiT(' 张可用的工坊封面、编号、标题、标签和预览图路径保存到</p><p class="path">')+esc(state.game+'\\.SpireModDesk\\Workshop-2868840.covers')+uiT('</p><p class="sub">更换启动位置或本机缓存丢失时，会自动按编号恢复。仅保留本次扫描到的项目，替换旧副本。不包含账号、存档、播放集或 MOD 文件。</p>'),uiT('保存备份'));
    if(ok)try{
      const r=await job(uiT('正在校验并备份封面…'),'backupCovers');
      state.covers.archive=true;state.covers.warning='';
      notify(uiT('已备份 ')+r.count+' / '+r.total+uiT(' 张工坊封面'))
    }catch(e){await box(uiT('备份未完成'),esc(e.message))}
    continue
  }
  if(a==='retry'||a==='refresh'){
    if(coverTask){notify(uiT('已在后台识别中'));continue}
    if(a==='retry')refreshCovers('','missing').catch(report);
    else if(await confirmBox(uiT('刷新所有工坊封面？'),uiT('按项目编号向 Steam 查询公开资料。已有图片会保存在本机，刷新时仍可使用列表。'),uiT('开始读取')))fetchCovers('all').catch(report)
  }
 }
}
