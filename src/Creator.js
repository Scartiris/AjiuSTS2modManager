// Publishing and subscription changes always require explicit user actions.
window.chrome.webview.addEventListener('message',e=>{
 if(e.data?.id==='progress'&&!$('#veil').hidden)$('#veil p').textContent=uiNative(String(e.data.data||''))
});
const subscription=m=>m?.workshop&&!isUnsubscribed(m)?state.subscribed?.[m.workshop]:null;
async function refreshSubscriptions(){
 if(!await confirmBox(uiT('从 Steam 读取订阅信息？'),uiT('通过本机已登录的 Steam 客户端读取本游戏的订阅时间、工坊封面、作者标签和下载状态。客户端可能会短暂显示游戏正在运行。只查询资料，不会更改订阅。'),uiT('读取订阅')))return;
 state.subscribed=await job(uiT('正在连接 Steam…'),'subscriptions');
 tagMods();draw();
 fetchCovers('client').catch(report);
 let all=Object.values(state.subscribed),waiting=all.filter(p=>(p.state&8)&&!(p.state&112)),down=all.filter(p=>p.state&48);
 let ans=await box(uiT('Steam 订阅状态'),'<div data-room class="intro"><span class="hubCat"></span><div><strong>'+all.length+uiT(' 个订阅项目 · ')+waiting.length+uiT(' 个可更新</strong><p class="sub">')+down.length+uiT(' 个正在下载或排队中。时间由 Steam 返回，未提供的时间显示为未知。</p></div></div>')+
 (all.sort((a,b)=>(b.subscribed||'').localeCompare(a.subscribed||'')).map(p=>'<div class="diffRow"><span class="inviteItem"><b>'+esc(p.title||p.id)+(p.state&8?uiT(' <b class="amber">可更新</b>'):p.state&48?uiT(' <b>下载中</b>'):p.state&4?'':uiT(' <b>尚未安装</b>'))+'</b><small>'+
   [['首次上传',p.created],['最近更新',p.updated],['订阅时间',p.subscribed]].map(([k,v])=>uiT(k)+' '+esc(v||uiT('未知'))).join('　')+'</small></span></div>').join('')||uiT('<p>没有读取到订阅。请核对 Steam 账号。</p>')),[['close',uiT('完成')],...(waiting.length?[['update',uiT('更新这些项目'),'gold']]:[])]);
 if(ans==='update')return steamItem('download',waiting.map(p=>p.id))
}
async function steamItem(kind,ids,items=[]){
 ids=[...new Set(ids.filter(validItemId))];
 if(!ids.length)return notify(uiT('没有需要处理的工坊项目'));
 const adding=kind==='subscribe',sub=kind==='unsubscribe';
 const action=adding?uiT('订阅'):sub?uiT('取消订阅'):uiT('请求更新');
 const titleFor=id=>{
   const match=items.filter(m=>m.workshop===id),local=M.filter(m=>m.workshop===id);
   return bestTitle(workshopFacts.get(id)?.title,state.subscribed?.[id]?.title,local[0]?.online?.title,
     ...match.map(m=>m.title),...local.map(m=>m.name),downloadLabels.get(id),match[0]?.id)||uiT('工坊项目')
 };
 let body=uiT('<p>即将通过当前登录的 Steam 账号')+action+uiT('以下 ')+ids.length+uiT(' 个项目。</p><div class="fileList">')+ids.map(id=>{
    const mods=items.filter(m=>m.workshop===id).map(m=>m.id);
    return '<div class="diffRow"><span class="inviteItem"><b data-invite-mod="" data-invite-title="'+esc(id)+'">'+esc(titleFor(id))+'</b><small>#'+esc(id)+(mods.length?' · '+esc(mods.join(' / ')):'')+'</small></span></div>'
 }).join('')+'</div>';
 body+=sub?uiT('<p class="amber">Steam 会移除该工坊项目的全部文件，可能影响其他播放集或依赖它的 MOD。如需临时停用，直接使用列表的减号即可。</p>'):uiT('<p class="sub">将核对工坊项目属于本游戏。Steam 在后台下载，完成后自动刷新列表。不会自动应用配置。</p>');
 if(!await confirmBox(uiT('确认')+(language==='zh'?'':' ')+action+uiT('？'),body,action))return;
 const r=await job(uiT('正在连接 Steam…'),'steamItem',{kind,ids});
 for(const id of ids){
   if(r.info?.[id]?.title)workshopFacts.set(id,r.info[id]);
   if(r.successful?.includes(id)){
      if(sub)downloadLabels.delete(id);else downloadLabels.set(id,titleFor(id))
   }
 }
 if(r.ok)workshopAfterSteam(kind,r);
 if(r.ok===1&&sub&&!r.failed.length){notify(uiT('退订成功。Steam 清理文件后会自动移出列表。'),false,6000);return}
 await box(uiT('Steam 操作结果'),uiT('<p>Steam 已接受 ')+r.ok+uiT(' 项')+action+uiT('请求。')+(sub?uiT('Steam 清理文件后会自动移出列表。'):uiT('Steam 下载完成后将自动刷新列表。'))+'</p>'+
   '<div class="fileList">'+(r.successful||[]).map(id=>'<div class="diffRow"><b>'+esc(titleFor(id))+'</b><small>#'+esc(id)+'</small></div>').join('')+'</div>'+
   r.failed.map(x=>'<p class="red">'+esc(ids.some(id=>x.startsWith(id+'　'))?titleFor(x.split('　')[0])+' · ':'')+esc(uiNative(x))+'</p>').join(''))
}
const visibilityOptions=['公开','仅好友','仅自己','不公开列出'];
const visibilityText=x=>+x<0?uiT('保持原可见性'):uiT(visibilityOptions[+x]);
const byteCount=v=>new TextEncoder().encode(v).length;
const fieldText=id=>$('#'+id).value.trim();
const publicMark=['','裸露或性内容','频繁暴力或血腥','仅限成人','露骨性内容','其他成人内容'];
const pubRecord=id=>(state.publicationHistory||[]).find(p=>p.id===id);
// Steam replaces the entire content directory. A nested MOD picked on its
// own must not be allowed to silently replace the parent and its siblings.
function originalMod(pkg,id){
 const historic=pubRecord(id),installed=M.filter(m=>m.workshop===id);
 const members=new Set([...(historic?.members||[]),...installed.map(m=>m.id)]);
 const wasChild=members.size>1&&members.has(pkg.id)&&
   (historic?.mod&&historic.mod!==pkg.id||installed.some(m=>m.id===pkg.id&&installed.some(p=>
       p!==m&&m.path&&p.path&&m.path.toLowerCase().startsWith(p.path.toLowerCase()+'\\'))));
 if(wasChild)throw Error(uiT('当前选中的是子 MOD。更新会替换整个工坊作品，请选择包含主 MOD 和子 MOD 的完整目录。'));
 return historic?.mod||installed.find(m=>m.id===pkg.id)?.id||installed[0]?.id
}
const validItemId=value=>typeof value==='string'&&/^[1-9]\d{0,19}$/.test(value)&&BigInt(value)<18446744073709551615n;
function readWorkshopId(text){
 text=String(text||'').trim();if(validItemId(text))return text;
 try{
  const link=new URL(text);
  if(!['https:','http:'].includes(link.protocol)||link.hostname!=='steamcommunity.com'||link.port||link.username||link.password||!/^\/(sharedfiles|workshop)\/filedetails\/?$/i.test(link.pathname))return '';
  let ids=link.searchParams.getAll('id');return ids.length===1&&validItemId(ids[0])?ids[0]:''
 }catch{return ''}
}
function authorTile(k,ic,title,sub){
 return '<button class="authorTile" data-choice="'+k+'"><span class="authorEmblem">'+icon(ic,25)+'</span><span><b>'+esc(title)+'</b><small>'+esc(sub)+'</small></span><i>›</i></button>'
}
function authorStage(step){
 return '<div class="authorStage">'+[uiT('选择来源'),uiT('编辑资料'),uiT('核对提交')].map((s,n)=>'<span class="'+(n===step?'here':n<step?'done':'')+'"><em>'+(n<step?'✓':n+1)+'</em>'+s+'</span>').join('<i></i>')+'</div>'
}
async function readOwner(id){
 if(!validItemId(id))throw Error(uiT('请提供正确的工坊编号。'));
 const p=await job(uiT('正在向 Steam 核对作者与作品编号…'),'ownedItem',{id});
 if(!p?.mine||p.id!==id||!p.updated)throw Error(uiT('Steam 未能确认作品的作者或更新时间，请重新读取。'));
 return p
}
async function chooseById(value=''){
 while(true){
  let ans=await box(uiT('通过编号更新作品'),uiT('<label>工坊编号或 Steam 作品链接<input id="field" maxlength="768" placeholder="粘贴工坊详情页链接，或填写作品编号" value="')+esc(value)+uiT('"></label><p class="sub">使用当前登录的 Steam 账号核对作者与游戏，只有作品所有者可以继续。客户端可能短暂显示游戏运行中。</p>'),[['close',uiT('取消')],['yes',uiT('核对作者'),'gold']],true);
  if(ans!=='yes')return null;
  value=fieldText('field');let id=readWorkshopId(value);
  if(!id){await box(uiT('请检查工坊编号'),uiT('请输入有效的数字编号或包含 id 的 Steam 工坊详情页链接。'));continue}
  try{return await readOwner(id)}catch(e){await box(uiT('无法选用此项目'),esc(e.message))}
 }
}
async function authorItems(){
 const items=await job(uiT('正在读取当前 Steam 账号发布的作品…'),'published');
 const list=items.filter(m=>m.mine&&validItemId(m.id));
 let value='';
 while(true){
  let prompt=box(uiT('更新我的 MOD'),'<div data-room class="authorList"><div class="search">'+icon('search')+'<input type="search" id="findPublished" value="'+esc(value)+uiT('" placeholder="搜索我的作品名称或工坊编号"></div><div class="sub">当前 Steam 账号拥有 ')+list.length+uiT(' 个尖塔作品。选择原项目，将保留原链接和订阅关系。</div><div class="fileList" id="publishedList"></div></div>'),[['close',uiT('返回')],['manual',uiT('粘贴链接或编号')]]);
  const filter=$('#findPublished');
  const draw=()=>{
    value=filter.value;let needle=value.trim().toLowerCase();
    $('#publishedList').innerHTML=list.map((m,n)=>!((m.title||'')+' '+m.id).toLowerCase().includes(needle)?'':'<div class="setting"><div class="grow"><b>'+esc(m.title||uiT('未命名'))+'</b><div class="sub">#'+esc(m.id)+' · '+esc(visibilityText(m.visibility))+' · '+esc(m.updated)+'</div></div>'+choice('show'+n,uiT('查看'),'small')+choice('own'+n,uiT('更新此作品'),'small gold')+'</div>').join('')||'<p class="sub">'+(list.length?uiT('没有匹配的作品。'):uiT('没有查到已发布的作品。可核对登录账号，或用工坊编号查找。'))+'</p>'
  };filter.oninput=draw;draw();filter.focus();
  const a=await prompt;
  if(a==='close')return null;
  if(a==='manual'){let p=await chooseById();if(p)return p;continue}
  if(a.startsWith('show')){await api('open',{kind:'externalWorkshop',id:list[+a.slice(4)].id});continue}
  const p=list[+a.slice(3)];
  if(p)return readOwner(p.id)
 }
}
async function installedReview(i){
 const m=M[i],id=m?.workshop;
 if(!validItemId(id))return;
 const data=await job(uiT('正在核对本机订阅文件…'),'installedReview',{index:i,workshop:id});
 if(data.state==='ready')return checkReview(id,data.key);
 const copy=data.state==='changed'?uiT('本机文件总大小与 Steam 记录不一致。可能有额外文件、缺失文件或未完成的下载。请先检查目录并等待同步。'):
  data.state==='no-record'?uiT('未找到当前版本的 Steam 安装记录。请等待 Steam 完成下载后重新扫描。'):uiT('目录包含链接、文件过多或体积过大，已停止核对。');
 const record=(state.publicationHistory||[]).find(x=>x.id===id&&x.bytes===data.expected&&/^[0-9a-f]{64}$/.test(x.hash));
 const actions=[['close',uiT('关闭')],['page',uiT('打开工坊')]];
 if(record)actions.push(['receipt',uiT('查看上次提交的审核结果'),'gold']);
 const a=await box(uiT('本机订阅文件核对'),'<strong>'+esc(m.name)+' · #'+esc(id)+'</strong><p class="amber">'+esc(copy)+'</p>'+
  (data.expected?'<div class="path">Steam　'+esc(humanBytes(data.expected))+'　·　'+esc(uiT('本机'))+'　'+esc(humanBytes(data.bytes))+'</div>':'')+
  '<p class="sub">'+esc(uiT('本机文件与提交记录分开核对。此次未发送文件内容或路径。'))+'</p>',actions);
 if(a==='receipt'&&record)await checkReview(id,record.hash);
 if(a==='page')await api('open',{kind:'externalWorkshop',id})
}
async function checkReview(id,key){
 if(!validItemId(id)||!/^[0-9a-f]{64}$/.test(key||''))throw Error(uiT('没有对应版本的审核记录。'));
 const result=await job(uiT('正在向 Mega Crit 查询该版本的审核状态…'),'uploadReview',{id,key});
 const desc={waiting:uiT('等待审核'),approved:uiT('审核通过'),'not-approved':uiT('未通过审核'),'not-seen':uiT('暂未查到该版本，请稍后再试')};
 const reason={1:uiT('代码语言与原生代码限制'),2:uiT('启动其他程序'),3:uiT('使用了提交包外的代码'),4:uiT('隐藏代码'),6:uiT('提交频率限制')};
 const a=await box(uiT('作品审核状态'),'<div class="intro"><span class="hubCat"></span><div><strong>'+esc(desc[result.state]||uiT('状态未知'))+uiT('</strong><div class="sub">工坊 #')+esc(id)+'　'+esc(result.updated||'')+'</div></div></div>'+
  (result.rules||[]).map(n=>uiT('<p class="amber">规则 ')+esc(n)+'　'+esc(reason[n]||uiT('请查看官方规则'))+'</p>').join('')+uiT('<p class="sub">仅代表此版本的游戏审核状态。作品的可见性和工坊协议仍以 Steam 为准。</p>'),[['close',uiT('关闭')],['rules',uiT('官方规则')],['page',uiT('打开工坊'),'gold']]);
 if(a==='rules')await openFolder('rules');
 if(a==='page')await api('open',{kind:'externalWorkshop',id})
}
async function authorHistory(){
 const entries=state.publicationHistory||[];
 while(true){
  const a=await box(uiT('我的提交记录'),uiT('<div data-room class="sub">本机最近 100 次成功提交。查询审核只向 Mega Crit 发送工坊编号和对应版本的文件校验值。</div><div class="fileList receiptList">')+
    (entries.map((p,i)=>'<div class="setting"><div class="grow"><b>'+esc(p.title||p.name||p.mod)+'</b><div class="sub">#'+esc(p.id)+' · '+esc(p.version)+' · '+esc(p.time)+uiT('</div><details><summary>更新日志和版本校验</summary><p>')+esc(p.note)+'</p><p class="path">'+esc(p.hash)+'</p></details></div>'+
      choice('view:'+i,uiT('工坊'),'small')+choice('status:'+i,uiT('查审核'),'small')+choice('update:'+i,uiT('继续更新'),'small gold')+'</div>').join('')||uiT('<p class="sub">还没有在这台电脑上提交过作品。</p>'))+'</div>',[['close',uiT('返回')]]);
  if(a==='close')return null;
  let [k,n]=a.split(':'),item=entries[+n];
  if(k==='update')return readOwner(item.id);
  if(k==='view')await api('open',{kind:'externalWorkshop',id:item.id});
  if(k==='status')try{await checkReview(item.id,item.hash)}catch(e){await box(uiT('暂时无法查询'),esc(e.message))}
 }
}
function authorHome(){
 const last=state.lastPublication,has=validItemId(last?.id);
 const local=M.filter(m=>m.source==='mods_directory');
 return uiT('<div data-room class="authorHome"><div class="authorWelcome"><span class="hubCat"></span><div><div class="smallKicker">阿九大魔王　✦　STEAM WORKSHOP</div><strong>管理你的工坊作品</strong></div></div><div class="authorGrid">')+
  authorTile('new','upfile',uiT('上传新 MOD'),uiT('创建新作品，默认仅自己可见'))+
  authorTile('mine','reload',uiT('更新我的 MOD'),uiT('选择原作品，保留链接与订阅'))+'</div>'+
  '<div class="authorShort">'+choice('manual',uiT('粘贴工坊链接或编号'),'plain','link')+choice('workspace',uiT('读取已有工作目录'),'plain','folder')+choice('records',uiT('提交记录与审核'),'plain','history')+'</div>'+
  (has?'<div class="setting recentPub"><div class="grow"><b>'+esc(last.pending?uiT('继续上次未完成的上传'):uiT('最近的作品'))+' · '+esc(last.title||last.name||last.mod)+'</b><div class="sub">#'+esc(last.id)+'　'+esc(last.time||'')+'</div></div>'+choice('last',uiT('工坊页面'),'small')+choice('resume',last.pending?uiT('继续上传'):uiT('更新'),'small gold')+'</div>':'')+
  '<div class="authorGuide"><div>'+icon('folder',17)+uiT('<span>选择主 MOD 目录、分发 ZIP 或官方工作目录，子 MOD 可随主 MOD 一起上传。</span></div><div>')+icon('steam',17)+uiT('<span>请先登录 Steam。读取作品时可能短暂显示游戏运行中，提交前会再核对账号和文件。</span></div></div></div>')
}
async function creator(i=-1,mode='home'){
 const picked=M[i];
 if(picked?.workshop){
   if(!await confirmBox(uiT('更新我发布的作品'),'<p>'+esc(picked.online?.title||picked.name)+'　#'+esc(picked.workshop)+uiT('</p><p class="sub">通过 Steam 核对作者。请选择你自己的新版本分发包，订阅文件保持原样。</p>'),uiT('核对作者')))return;
   return sourceForPublication(await readOwner(picked.workshop))
 }
 if(picked&&mode==='home')return sourceForPublication(null,i,'auto');
 if(mode==='new')return sourceForPublication(null,i,'new');
 if(mode==='update'){let own=await authorItems();if(own)return sourceForPublication(own,i);return}
 while(true){
   const a=await box(uiT('创作中心'),authorHome(),[['close',uiT('关闭')],['diagnose',uiT('启动诊断')],['rules',uiT('发布规则')],['legal',uiT('工坊协议')]]);
   if(a==='close')return;
   if(a==='diagnose'){await startupReport();continue}
   if(a==='legal'||a==='rules'){await openFolder(a==='legal'?'agreement':'rules');continue}
   if(a==='last'){await api('open',{kind:'externalWorkshop',id:state.lastPublication.id});continue}
   try{
     if(a==='new'||a==='workspace'){
       if(await sourceForPublication(null,-1,a==='new'?'new':'workspace'))return;
       continue
     }
     const target=a==='records'?await authorHistory():a==='manual'?await chooseById():a==='resume'?await readOwner(state.lastPublication.id):await authorItems();
     if(target&&await sourceForPublication(target))return
   }catch(e){await box(uiT('创作中心'),esc(e.message)+uiT('<p class="sub">可以返回选择其他文件，或通过工坊链接重新核对。</p>'))}
 }
}
async function sourceForPublication(target,i=-1,mode='update'){
 const local=M.map((m,i)=>({m,i})).filter(v=>v.m.source==='mods_directory');
 let pkg=null;
 while(!pkg){
   let a=i>=0?'pick'+i:'';
   if(!a&&mode==='workspace')a='dir';
   if(!a){
    const html='<div data-room>'+authorStage(0)+(target?'<div class="pubTarget"><div class="grow"><strong>'+esc(target.title||uiT('未命名作品'))+uiT('</strong><div class="sub">作者已核对 · #')+esc(target.id)+' · '+esc(visibilityText(target.visibility))+'</div></div>'+choice('page',uiT('查看原作品'),'small','steam')+'</div>':'')+
      '<div class="pickSource">'+choice('dir',uiT('选择 MOD 文件夹或官方工作目录'),'','folder')+choice('zip',uiT('选择分发 ZIP，无需安装'),'','upfile')+'</div>'+
      (local.length?uiT('<h3>或选择已安装的本地 MOD</h3><div class="fileList">')+local.map(({m,i})=>'<div class="setting"><div class="grow"><b>'+esc(m.name)+'</b><div class="sub">'+esc(m.id+' '+m.version)+'</div></div>'+choice('pick'+i,uiT('选用'),'small gold')+'</div>').join('')+'</div>':'')+
      uiT('<p class="sub">主清单放在首层，每个子 MOD 各放一个子目录。一起上传时只创建一个工坊作品。也可选择含 workshop.json 和 content 的工作目录。</p></div>');
    a=await box(target?uiT('选择新版本文件'):uiT('上传新 MOD'),html,[['close',uiT('返回')]]);
    if(a==='close')return false;
    if(a==='page'){await api('open',{kind:'externalWorkshop',id:target.id});continue}
   }
   if(!a.startsWith('pick')&&!await api(a==='zip'?'authorZipPicker':'sourcePicker')){
    if(mode==='workspace')return false;continue
   }
   try{
    pkg=await job(uiT('检查 MOD 清单与文件内容…'),'inspectSource',a.startsWith('pick')?{index:+a.slice(4)}:{})
   }catch(e){
    if(i>=0||mode==='workspace')throw e;
    await box(uiT('文件检查未通过'),esc(e.message))
   }
 }
 try{
   if(target&&pkg.linked&&pkg.linked!==target.id)throw Error(uiT('这个工作目录已绑定作品 #')+pkg.linked+uiT('，与所选作品 #')+target.id+uiT(' 不一致。请核对工作目录。'));
   const old=prefs.publications?.[pkg.id],recent=state.lastPublication;
   let link=pkg.linked||old?.workshop||(recent?.mod===pkg.id?recent.id:'')||(state.publicationHistory||[]).find(x=>x.mod===pkg.id)?.id||'';
   let separate=false;
   if((pkg.omitted||[]).some(x=>/\.exe$/i.test(x))){
     if(!await confirmBox(uiT('不会上传桌面程序'),uiT('分发目录里包含 EXE。Mega Crit 的工坊规则限制原生可执行程序，本次已排除。请核对实际文件清单，再决定是否提交其余内容。'),uiT('核对其余文件')))return false
   }
   if(!target&&link){
     const a=await box(uiT('这个 MOD 已关联工坊作品'),'<div class="intro"><span class="hubCat"></span><div><strong>'+esc(pkg.name)+uiT('</strong><div class="sub">工坊 #')+esc(link)+uiT('</div></div></div><p>继续更新可以保留原工坊链接和订阅。如果是独立作品，也可以另建新条目。</p>'),[['close',uiT('取消')],['separate',uiT('另建新作品')],['linked',uiT('核对并更新原作品'),'gold']]);
     if(a==='close')return false;
     if(a==='linked')target=await readOwner(link);else separate=true
   }
   if(target){
     const prior=originalMod(pkg,target.id);
     if(prior&&prior!==pkg.id&&!await confirmBox(uiT('MOD 标识发生变化'),uiT('原作品的 MOD ID 为 ')+esc(prior)+uiT('，本次为 ')+esc(pkg.id)+uiT('。可能会影响旧存档、订阅或前置关系。请确认这是同一作品的新版本。'),uiT('确认为同一作品')))return false
   }
   await editPublication(pkg,target,separate);return true
 }finally{await api('endSource').catch(()=>{})}
}
function checkPublication(d,preview){
 if(!d.workshop&&(!d.title||!preview))return uiT('新建作品需要标题和主封面。可直接选用随包预览图。');
 if(!d.note)return uiT('请填写本次更新日志。');
 if(/[\x00-\x1f\x7f]/.test(d.title)||byteCount(d.title)>128||byteCount(d.description)>7999||byteCount(d.note)>7999)return uiT('请检查标题中的特殊字符及各项字节上限。中文通常每字占 3 字节。');
 const tags=d.tags.split(/[,，]/).map(v=>v.trim()).filter(Boolean);
 if(tags.length>32||tags.some(v=>byteCount(v)>100||/[\x00-\x1f]/.test(v))||byteCount(d.tags)>1024)return uiT('最多 32 个标签，单个最多 100 字节，合计最多 1024 字节。');
 const deps=Array.from(new Set(d.dependencies.split(/[,，\s]+/).filter(Boolean)));
 if(deps.length>50||deps.some(x=>!validItemId(x)||x===d.workshop))return uiT('请填写最多 50 个工坊前置编号，用逗号分隔，不能包含本作品编号。');
 return ''
}
function bundleSummary(pkg){
 if(!(pkg.members?.length>1))return '';
 return '<section class="pubBundle"><div>'+icon('layers',17)+'<strong>'+esc(uiF('合并上传 · {0} 个 MOD，共用一个工坊编号',pkg.members.length))+'</strong></div>'+
  '<div class="bundleRows">'+pkg.members.map((m,i)=>'<div><span>'+uiT(i?'子 MOD':'主 MOD')+'</span><div><b>'+esc(m.name)+'</b><small>'+esc(m.id+(m.version?' · '+m.version:''))+'</small></div></div>').join('')+'</div>'+
  '<small>'+esc(uiT('订阅后一起下载，游戏内可分别启用。包内依赖无需填写工坊前置。'))+'</small></section>'
}
function publicationFiles(pkg){
 const kind={zip:uiT('ZIP 分发包'),folder:uiT('本地分发目录'),workspace:uiT('官方工作目录')}[pkg.source]||uiT('本地 MOD');
 return bundleSummary(pkg)+'<details class="pubFiles"><summary><span>'+icon('folder')+esc(pkg.name)+'　'+esc(pkg.version)+'</span><small>'+esc(kind)+' · '+pkg.files.length+uiT(' 个文件 · ')+humanBytes(pkg.bytes)+uiT('　查看清单</small></summary><div class="path">')+esc(pkg.root)+'</div>'+
  '<div class="fileList">'+pkg.files.map(f=>'<div class="diffRow"><span>'+esc(f.relative)+'</span><small>'+humanBytes(f.bytes)+'</small></div>').join('')+'</div>'+
  (pkg.excluded?uiT('<p class="amber">已跳过 ')+pkg.excluded+uiT(' 个文件。')+esc(pkg.omitted.join(uiT('、')))+'</p>':'')+
  '<p class="path">SHA-256　'+esc(pkg.key)+'</p></details>'+
  (pkg.warnings||[]).map(uiNative).map(s=>'<p class="amber">'+esc(s)+'</p>').join('')
}
function targetHeader(target){
 return target?'<div class="pubTarget"><div class="grow"><b>'+esc(target.title||uiT('未命名'))+'</b><div class="sub">#'+esc(target.id)+' · '+esc(visibilityText(target.visibility))+' · '+esc(target.updated)+'</div></div><span class="authorOk">'+(target.mine?icon('ok',15)+uiT('已核对作者'):icon('history',15)+uiT('待复核'))+'</span>'+choice('page',uiT('查看原作品'),'small')+'</div>':
  uiT('<div class="pubTarget"><div class="grow"><b>创建新的 Steam 工坊作品</b><div class="sub">默认为仅自己可见，发布后可在同一个编号继续更新。</div></div>')+choice('mine',uiT('改为更新作品'),'small','steam')+'</div>'
}
function defaultPubLanguage(title){
 if(/[\u3040-\u30ff]/.test(title))return 'japanese';
 if(/[\u3400-\u9fff]/.test(title))return language==='ja'?'japanese':'schinese';
 return 'english'
}
const pubLanguages=

  [['english','English'],['schinese','简体中文'],['tchinese','繁體中文'],['japanese','日本語'],['koreana','한국어'],['french','Français'],['german','Deutsch'],['spanish','Español'],['russian','Русский'],['portuguese','Português'],['brazilian','Português - Brasil'],['italian','Italiano'],['polish','Polski'],['dutch','Nederlands'],['turkish','Türkçe'],['thai','ไทย'],['vietnamese','Tiếng Việt'],['ukrainian','Українська'],['bulgarian','Български'],['czech','Čeština'],['danish','Dansk'],['finnish','Suomi'],['greek','Ελληνικά'],['hungarian','Magyar'],['norwegian','Norsk'],['romanian','Română'],['latam','Español - Latinoamérica'],['swedish','Svenska']];
function coverDetails(preview,isUpdate){
 if(!preview)return (isUpdate?uiT('本次保留工坊原图')+' · ':'')+uiT('支持 JPG、PNG 和动态 GIF');
 const type=preview.format==='gif'?(preview.frames>1?uiF('动态 GIF · {0} 帧',preview.frames):uiT('静态 GIF')):'';
 return [preview.name,type,preview.width+' × '+preview.height,humanBytes(preview.bytes),preview.compressed?uiT('已压缩副本'):''].filter(Boolean).join(' · ')
}
function loadCover(op){
 return job(uiT('正在处理工坊封面…'),op)
}
function pubEditor(pkg,target,d,preview,expanded){
 const isUpdate=!!target;
 // Keep this list aligned with the tags observed in the local Steam Workshop
 // cache. Buttons avoid hidden-checkbox click issues in WebView2 and keep the
 // actual pubTags value synchronized with the visible selection.
 const common=['Acts','Ancients','Animation','Arts','Astral Party','Audio','card','Card Portraits','Cards','Characters','Chaos Zero Nightmare','Chinese','Co-op','Core','Cosmetics','DefectCard','Effects','Emote','English','Events','Expansion','Fool','French','German','Humor','ironclad','Japanese','Korean','library','localization','Misc','mod','Modifiers','Monsters','Multiplayer','Necromancer','ping','Potions','QoL','Regent','Relics','Russian','Silent','Simplified Chinese','skins','spanish','tchinese','The Fool','Tools','Tools & APIs','Traditional Chinese','translate','ui','Utility','VFX','Visuals'];
 const prior=pubRecord(d.workshop);
 const deps=[...new Set(pkg.requires.map(id=>M.find(m=>m.id===id&&m.workshop)?.workshop).filter(x=>x&&x!==d.workshop))];
 const mk=publicMark.map((s,n)=>!n?'':'<label><input type="checkbox" value="'+n+'" '+(d.descriptors.includes(n)||target?.descriptors?.includes(n)?'checked ':'')+(target?.descriptors?.includes(n)?'disabled':'')+'>'+esc(uiT(s))+'</label>').join('');
 let source=(preview?uiT('<img class="pubImage" alt="主封面" src="')+esc(preview.data)+'">':'<div class="pubImage placeholder">'+icon('image',29)+'</div>')+
  uiT('<div><b>工坊主封面</b><div class="sub">')+esc(coverDetails(preview,isUpdate))+'</div></div>';
 return '<div data-room class="studio">'+authorStage(1)+targetHeader(target)+publicationFiles(pkg)+
   (prior?uiT('<p class="sub">上次提交 ')+esc(prior.version||uiT('未标版本'))+'　·　'+esc(prior.time)+(prior.hash===pkg.key?uiT('　·　文件内容未变化'):'')+'</p>':'')+
   (isUpdate?uiT('<div class="pubHelper"><span>只填更新日志即可替换文件，留空的资料保持原样。</span>')+choice('original',uiT('载入工坊资料'),'plain')+(pkg.official||pkg.source==='workspace'?choice('workspace',uiT('载入工作区资料'),'plain'):'')+'</div>':'')+
   uiT('<div class="pairFields"><label>工坊标题 <small id="titleCount"></small><input id="pubTitle" maxlength="128" placeholder="')+esc(isUpdate?target.title||uiT('保留原名'):uiT('作品标题'))+'" value="'+esc(d.title)+'"></label>'+
   uiT('<label>标题与简介语言<select id="pubLanguage">')+pubLanguages.map(x=>'<option value="'+x[0]+'" '+(d.language===x[0]?'selected':'')+'>'+x[1]+'</option>').join('')+'</select></label>'+
   uiT('<label>可见性<select id="pubVisibility">')+(isUpdate?uiT('<option value="-1">保持原有设置</option>'):'')+visibilityOptions.map((s,n)=>'<option value="'+n+'">'+uiT(s)+'</option>').join('')+'</select></label></div>'+
   uiT('<label>本次更新日志 <small id="noteCount"></small><textarea id="pubNote" maxlength="7999" placeholder="本次增加了什么？修复了哪些问题？">')+esc(d.note)+'</textarea></label>'+
   '<div class="pubPicture">'+source+'<div class="previewActions">'+(pkg.hasImage?choice('bundle',uiT('用随包图'),'small'):'')+choice('image',uiT('选择图片'),'small')+(preview?choice('clear',isUpdate?uiT('保留原图'):uiT('移除'),'small'):'')+'</div></div>'+
   '<details class="pubMore" '+(!isUpdate||expanded?'open':'')+uiT('><summary>作品简介、标签与前置')+(isUpdate?uiT('　·　选填'):'')+'</summary>'+
   uiT('<label>作品简介 <small id="descCount"></small><textarea id="pubDesc" maxlength="7999" placeholder="')+(isUpdate?uiT('留空保留工坊原说明'):uiT('介绍你的 MOD、前置和兼容性'))+'">'+esc(d.description)+'</textarea></label>'+
   uiT('<label>工坊标签 <small id="tagCount"></small><input id="pubTags" maxlength="1024" placeholder="')+(isUpdate?uiT('可多选；修改后将替换原标签'):uiT('可多选，或输入自定义标签并用逗号分隔'))+'" value="'+esc(d.tags)+'"></label>'+
   '<div class="tagChoices" role="group" aria-label="'+uiT('常用工坊标签')+'">'+common.map(x=>'<button type="button" class="tagPick" data-tag="'+esc(x)+'" aria-pressed="false">'+esc(x)+'</button>').join('')+'</div>'+
   '<p class="sub tagHelp">'+uiT('标题与简介语言单独选择，工坊标签可多选。')+'</p>'+
   uiT('<label>新增工坊前置 <small>填写作品编号，用逗号分隔，保留已有前置</small><input id="pubDeps" maxlength="2048" value="')+esc(d.dependencies)+uiT('" placeholder="可选，填写数字工坊编号"></label>')+
   (target?.dependencies?.length?uiT('<div class="sub">已有前置　')+esc(target.dependencies.join(uiT('、')))+'</div>':'')+
   (deps.length?uiT('<div class="sub">已找到本机对应的前置　')+esc(deps.join(uiT('、')))+'　<button class="small" id="addRequired" data-ids="'+esc(deps.join(','))+uiT('">填入前置</button></div>'):'')+
   uiT('<div class="sub">内容标识　·　勾选适用的类别，已有标识将保留</div><div class="pubChecks">')+mk+'</div></details></div>'
}
function wireEditor(d){
 $('#pubVisibility').value=String(d.visibility);
 const counter=()=>{
  for(const [id,k,max] of [['pubTitle','title',128],['pubDesc','desc',7999],['pubNote','note',7999]]){
    const size=byteCount(fieldText(id)),out=$('#'+k+'Count');out.textContent=size+' / '+max+uiT(' 字节');out.className=size>max?'red':''
  }
  const raw=fieldText('pubTags').split(/[,，]/).map(t=>t.trim()).filter(Boolean);
  const tags=raw.map(t=>t.toLowerCase());
  for(const b of $$('.tagChoices button[data-tag]')){const on=tags.includes(b.dataset.tag.toLowerCase());b.setAttribute('aria-pressed',String(on));b.classList.toggle('selected',on)}
  const out=$('#tagCount');if(out)out.textContent=raw.length+uiT(' 个标签');
 };
 $('.studio').oninput=counter;counter();
 for(const b of $$('.tagChoices button[data-tag]'))b.onclick=()=>{
   let list=fieldText('pubTags').split(/[,，]/).map(x=>x.trim()).filter(Boolean);
   const value=b.dataset.tag,found=list.findIndex(x=>x.toLowerCase()===value.toLowerCase());
   if(found<0)list.push(value);else list.splice(found,1);
   $('#pubTags').value=[...new Map(list.map(x=>[x.toLowerCase(),x])).values()].join(', ');counter()
 };
 if($('#addRequired'))$('#addRequired').onclick=e=>{$('#pubDeps').value=[...new Set([...fieldText('pubDeps').split(/[,，\s]+/),...e.currentTarget.dataset.ids.split(',')].filter(Boolean))].join(', ')};
}
function confirmation(pkg,target,d,preview){
 const updating=!!target,original=target?.title||'',visibility=d.visibility<0?uiT('保留 · ')+visibilityText(target.visibility):visibilityText(d.visibility);
 const additions=[d.dependencies?uiT('新增前置　')+d.dependencies:'',d.descriptors.length?uiT('新增内容标识　')+d.descriptors.map(n=>uiT(publicMark[n])).join(uiT('、')):''].filter(Boolean);
 return '<div data-room class="pubConfirm">'+authorStage(2)+'<div class="hubTitle"><div><strong>'+esc(d.title||original||d.workshop)+'</strong><p>'+esc(updating?uiT('更新工坊 #')+d.workshop:uiT('创建新工坊作品'))+'　·　'+esc(visibility)+'</p></div>'+(preview?'<img class="previewSm" src="'+esc(preview.data)+uiT('" alt="工坊主封面">'):'')+'</div>'+
   '<div class="setting"><div class="grow"><b>'+esc(pkg.id)+'　'+esc(pkg.version)+'</b><div class="path">'+esc(pkg.root)+'</div></div><b>'+humanBytes(pkg.bytes)+'</b></div>'+publicationFiles(pkg)+
   (updating&&d.title&&original!==d.title?uiT('<p>原标题　')+esc(original)+'</p>':'')+
   uiT('<p>更新日志　')+esc(d.note)+'</p><p class="sub">'+esc(uiT('语言')+' '+(pubLanguages.find(x=>x[0]===d.language)?.[1]||'English')+'　·　'+(d.description?uiT('已填写说明'):updating?uiT('保留原说明'):uiT('未填说明'))+'　·　'+(d.tags?uiT('标签 ')+d.tags:updating?uiT('保留原标签'):uiT('未添加标签'))+'　·　'+(preview?.frames>1?uiF('动态 GIF · {0} 帧',preview.frames):preview?uiT('上传主封面'):uiT('保留原图')))+'</p>'+
   additions.map(a=>'<p class="sub">'+esc(a)+'</p>').join('')+
   '<p class="amber">'+(updating?uiT('本次将替换原项目的全部分发文件，沿用原工坊编号。'):uiT('提交后 Steam 将创建新条目。'))+(language==='en'?' ':'')+uiT('请确保清单内没有私人文件。</p>')+
   (pkg.members?.length>1?uiT('<label class="agree"><input type="checkbox" id="bundleOk"> 确认将以上主 MOD 和子 MOD 一起提交到同一个作品</label>'):'')+
   uiT('<label class="agree"><input type="checkbox" id="own"> 我有权发布这些内容，已核对目标、文件与可见性，并同意 Steam 工坊协议</label></div>')
}
async function publicationProblem(error,stage,createdId,d,saved){
 const title=uiT(({before:'尚未提交',createRejected:'Steam 未接受创建请求',creating:'未收到新作品编号',created:'已创建作品，尚未提交内容',rejected:'Steam 未接受提交',submitting:'未确认提交成功',received:'Steam 已接收作品'})[stage]||'未确认提交成功');
 const message=uiT(({
   before:d.workshop?'本次没有向工坊提交更新。':'本次没有创建工坊项目，也没有上传文件。',
   createRejected:'本次没有上传文件。请检查上述原因后再试。',
   creating:'Steam 可能已创建作品，尚未上传文件。请先在“更新我的 MOD”里核对，避免重复创建。',
   created:'请沿用这个编号继续上传，管理器会重新核对作者。',
   rejected:'请检查上述原因，再使用原编号提交。',
   submitting:'提交请求已发送，尚未取得有效回执。请先查看工坊页面和更新记录，避免重复提交。',
   received:'请在工坊页面核对作品，无需再次提交。'
 })[stage]||'请先核实工坊状态，避免重复提交。可以返回草稿继续修改。');
 const reason=stage==='before'&&/^(Steam 请求超时|Steam 回执读取失败)/.test(error.native||'')?uiT('读取工坊资料时未收到有效回执。'):error.message||String(error);
 const text='<p class="amber">'+esc(reason)+'</p>'+(createdId?'<p><b>'+esc(uiT('Steam 已创建项目'))+' #'+esc(createdId)+'</b></p>':'')+
    '<p>'+esc(message)+'</p><p class="sub">'+esc(uiT(saved?'草稿已保存在本机。重新打开时请核对主封面。':'未能保存本机草稿。返回编辑可保留当前输入。'))+'</p>';
 while(true){
   const a=await box(title,text,[['close',uiT('关闭')],...(stage==='before'?[['diagnose',uiT('启动诊断')]]:[]),...(d.workshop?[['open',uiT('打开作品')]]:[]),['back',uiT('返回草稿'),'gold']]);
   if(a==='diagnose'){await startupReport();continue}
   if(a==='open'){await api('open',{kind:'externalWorkshop',id:d.workshop});continue}
   return a==='back'
 }
}
async function editPublication(pkg,target=null,separate=false){
 const hints=pkg.hints||{}, old=Object.prototype.hasOwnProperty.call(prefs.publications||{},pkg.id)?prefs.publications[pkg.id]:null;
 const save=data=>persist(profiles,hidden,{publications:{...(prefs.publications||{}),[pkg.id]:data}});
 const defaults=p=>({workshop:p?.id||'',title:p?'':hints.title||pkg.name,description:p?'':hints.description||pkg.description,note:hints.note||(p?'':(uiT('首次发布 ')+pkg.version).trim()),language:hints.language||(p?'english':defaultPubLanguage(hints.title||pkg.name)),tags:p?(Array.isArray(p.tags)?p.tags.join(', '):String(p.tags||'')):hints.tags||'',visibility:p?-1:2,dependencies:p?'':hints.dependencies||'',descriptors:p?(Array.isArray(p.descriptors)?p.descriptors:[]):hints.descriptors||[]});
 let d=defaults(target),preview=null,expanded=false,scroll=0;
 if(old&&old.workshop===d.workshop&&old.draft!==false&&!separate){
   d={...d,...old,workshop:d.workshop};
   if(!Array.isArray(d.descriptors))d.descriptors=[];
   if(!target&&d.visibility!==2)d.visibility=2;
   expanded=!!(d.description||d.tags||d.dependencies||d.descriptors.length)
 }
 if(!target&&pkg.hasImage)try{preview=await loadCover('bundledPreview')}catch(e){notify(e.message+uiT('，可另选主封面'),true)}
 if(!target&&hints.visibility>=0&&hints.visibility!==2)pkg.warnings.push(uiT('工作区可见性为“')+visibilityText(hints.visibility)+uiT('”。新作品默认仅自己可见，需要公开时请手动选择。'));
 while(true){
    const updating=!!target;
    const prompt=box(updating?uiT('更新我的 MOD'):uiT('上传新 MOD'),pubEditor(pkg,target,d,preview,expanded),[['close',uiT('取消')],['draft',uiT('保存草稿')],['next',uiT('核对并继续'),'gold']]);
    modal.classList.add('authorDialog');wireEditor(d);$('.modalBody').scrollTop=scroll;
    let cursor=0;$('.modalBody').onscroll=e=>{cursor=e.target.scrollTop};
    let a=await prompt;
    scroll=cursor;expanded=$('.pubMore').open;
    d={pendingReceipt:d.pendingReceipt||'',workshop:target?.id||'',title:fieldText('pubTitle'),description:fieldText('pubDesc'),note:fieldText('pubNote'),language:$('#pubLanguage').value,tags:fieldText('pubTags'),visibility:+$('#pubVisibility').value,dependencies:fieldText('pubDeps'),descriptors:$$('.pubChecks input:checked:not(:disabled)').map(el=>+el.value)};
    if(a==='close')return;
    if(a==='draft'){await save({...d,draft:true});notify(uiT('已保存本机草稿，下次选择同一个 MOD 时可继续。请重新核对主封面。'),false,4800);return}
    if(a==='page'){await api('open',{kind:'externalWorkshop',id:target.id});continue}
    if(a==='mine'){
      try{
        let p=await authorItems();
        if(p){
          if(pkg.linked&&p.id!==pkg.linked){await box(uiT('编号不匹配'),uiT('工作目录已关联作品 #')+esc(pkg.linked)+uiT('，请重新选择。'));continue}
          const ref=originalMod(pkg,p.id);
          if(ref&&ref!==pkg.id&&!await confirmBox(uiT('MOD 标识发生变化'),uiT('请确认 ')+esc(pkg.id)+uiT(' 是 ')+esc(ref)+uiT(' 的新版本。'),uiT('确认')))continue;
          target=p;d=defaults(p);separate=false;await api('clearPreview');preview=null;expanded=false;scroll=0
        }
      }catch(e){await box(uiT('暂时无法选择作品'),esc(e.message))}
      continue
    }
    if(a==='original'||a==='workspace'){
      const fromSteam=a==='original',from=fromSteam?target:hints;
      if((d.title||d.description||d.tags||d.dependencies)&&!await confirmBox(uiT('替换已填的项目资料？'),uiT('将覆盖编辑框里的标题、简介和标签，保留这次的更新日志、可见性及主封面。'),uiT('填入资料')))continue;
      d.title=from.title||'';d.description=from.description||'';d.tags=fromSteam?(Array.isArray(from.tags)?from.tags.join(', '):String(from.tags||'')):from.tags||'';
      if(!fromSteam){d.dependencies=from.dependencies||'';d.descriptors=from.descriptors||[]}
      expanded=true;continue
    }
    if(a==='bundle'||a==='image'){
      try{preview=(await loadCover(a==='bundle'?'bundledPreview':'previewPicker'))||preview}catch(e){await box(uiT('图片无法读取'),esc(e.message))}continue
    }
    if(a==='clear'){await api('clearPreview');preview=null;continue}
    if(a!=='next')continue;
    const problem=checkPublication(d,preview);
    if(problem){await box(uiT('请检查发布信息'),esc(problem));continue}
    if(d.pendingReceipt){
      const notice=updating?'上次提交回执不完整。请先在工坊核对最新版本，再决定是否继续更新。':'上次没有取得新编号。请先检查已发布作品。如已有新条目，请返回并选择“改为更新作品”。';
      if(!await confirmBox(uiT('请先核对工坊记录'),uiT(notice),uiT(updating?'已核对，继续更新':'已确认没有新条目')))continue
    }
    if(updating){
      let now;
      try{now=await readOwner(target.id)}catch(e){
        let saved=false;
        try{await save({...d,draft:true});saved=true}catch{}
        if(!await publicationProblem(e,'before','',d,saved))return;
        continue
      }
      if(target.updated&&now.updated!==target.updated){
        target=now;await box(uiT('原作品有更新'),uiT('Steam 上的作品在编辑时发生了变化。已经刷新目标信息，请核对新版资料后再继续。'));continue
      }
      target=now
    }
    const confirm=box(updating?uiT('确认更新原作品'):uiT('确认上传新 MOD'),confirmation(pkg,target,d,preview),[['close',uiT('返回修改')],['legal',uiT('工坊协议')],['go',updating?uiT('提交更新'):uiT('发布到 Steam'),'primary']]);
    modal.classList.add('authorDialog');
    const go=$('#modal [data-choice=go]');go.disabled=true;
    const own=$('#own'),bundleOk=$('#bundleOk');
    const ready=()=>own.checked&&(!(pkg.members?.length>1)||bundleOk?.checked);
    own.onchange=()=>{go.disabled=!ready()};
    if(bundleOk)bundleOk.onchange=own.onchange;
    const ans=await confirm;
    if(ans==='legal'){await openFolder('agreement');continue}
    if(ans!=='go'||!ready())continue;
    let r,saved=false;
    try{
       // If the process exits during a Steam call, require a Workshop check on the next try.
       await save({...d,draft:true,pendingReceipt:updating?'submitting':'creating'});
       saved=true;
       r=await job(uiT('准备向 Steam 提交…'),'publish',{...d,mod:pkg.id,bundle:!!bundleOk?.checked,intent:updating?'update':'new',separate,key:pkg.key,expected:target?.updated||'',originalTitle:target?.title||'',confirm:true})
    }catch(e){
       const stage=e.details?.stage||'before',num=validItemId(e.details?.createdId)?e.details.createdId:'';
       if(num){
         target={id:num,title:d.title||pkg.name,visibility:2,updated:'',mine:false};separate=false;
         d={...d,workshop:num};
         state.lastPublication={id:num,mod:pkg.id,title:d.title,pending:true};
       }
       if(saved){
         d.pendingReceipt=['creating','submitting','received'].includes(stage)?stage:'';
         try{await save({...d,draft:true})}catch{saved=false}
       }
       if(!await publicationProblem(e,stage,num,d,saved))return;
       continue
    }
    state.lastPublication=r.receipt;
    state.publicationHistory=[r.receipt,...(state.publicationHistory||[])].slice(0,100);
    try{await save({...defaults({id:r.id}),note:'',draft:false})}catch{r.warnings.push(uiT('未能清除本机草稿。请保留工坊编号。'))}
    if(r.created&&pkg.linked&&pkg.linked!==r.id)r.warnings.push(uiT('原工作目录仍关联 #')+pkg.linked+uiT('。新项目已在本机记录，后续请另存该项目的工作目录。'));
    while(true){
      let c=await box(r.created?uiT('新作品已提交到 Steam'):uiT('Steam 已接收作品更新'),'<div class="intro"><span class="hubCat"></span><div><strong>'+esc(r.receipt.title||r.receipt.name)+'</strong><div class="sub">#'+esc(r.id)+'　·　'+esc(pkg.version)+'　·　'+pkg.files.length+uiT(' 个文件</div></div></div>')+
        (r.agreement?uiT('<p class="amber">Steam 提示作者还需接受工坊协议。</p>'):'')+(r.warnings||[]).map(uiNative).map(s=>'<p class="amber">'+esc(s)+'</p>').join('')+
        uiT('<p>发布记录已显示在创作中心。版本需经过审核，能否下载以工坊状态为准。</p><p class="sub">查询审核只向 Mega Crit 发送编号和本次内容的 SHA-256 校验值。</p>'),[['close',uiT('完成')],...(r.agreement?[['legal',uiT('工坊协议')]]:[]),['copy',uiT('复制链接')],['review',uiT('查审核')],['open',uiT('打开作品'),'gold']]);
      if(c==='close')return;
      if(c==='copy'){await copyText(wsUrl(r.id),uiT('工坊链接'));continue}
      if(c==='review'){try{await checkReview(r.id,r.hash)}catch(e){await box(uiT('审核状态暂不可用'),esc(e.message))}continue}
      if(c==='open')await api('open',{kind:'externalWorkshop',id:r.id});
      if(c==='legal')await openFolder('agreement');
      return
    }
 }
}
