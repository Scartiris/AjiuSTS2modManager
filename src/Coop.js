// Co-op preflight, optional content comparison and playlist composition.
const mergeIdentity=m=>m.source+'\t'+m.id;
function routeList(){
 const p=state.config;
 return indexList((p.hasPlan&&master&&hasMLM()?p.planItems:p.items).filter(x=>x.enabled))
}
function preflightData(){
 const plan=state.config.hasPlan&&hasMLM()&&master;
 const route=routeList(),mismatch=plan&&route.join()!==order.join();
 const absent=active>=0?missingItems(profiles[active]):[];
 const local=order.filter(i=>!M[i].workshop),unknown=order.filter(i=>!M[i].version);
 const testing=activePairs().filter(p=>p.level>=2),download=order.filter(i=>workshopFlag(M[i]));
 const checks=[];
 function push(title,body,severity='info',goto=''){checks.push({title,body,severity,goto})}
 if(!master)push(uiT('MOD 总开关关闭'),uiT('分享码也会保留关闭状态。想带 MOD 联机时，请先打开。'),'warning');
 if(!state.config.revision)push(uiT('没有可写的游戏配置'),uiT('在设置里确认游戏路径和账号，然后重新扫描。'),'error','settings');
 if(changed()&&(!autoApplyOn()||layoutError))push(uiT('尚未应用当前列表'),uiT('分享码会使用你正在编辑的顺序。进游戏前先应用。'),'warning','apply');
 if(mismatch)push(uiT('启动器加载方案有差异'),uiT('Mod Launch Manager 的已选顺序与当前列表不同。应用时会同步。'),'warning','apply');
 if(newItems.length)push(uiT('新增 MOD 尚未写入 · ')+newItems.length,uiT('首次启动时游戏可能加载这些项目。应用列表可明确指定状态。'),'warning','setup');
 if(absent.length)push(uiT('当前播放集缺少 ')+absent.length+uiT(' 项'),uiT('当前列表联机码只含已安装的项目。需要完整列表可在播放集里复制。'),'error','saved');
 const versionIssues=order.filter(i=>compatibility(M[i]).warn),other=issues.filter(x=>!x.edition).length+warnings.length;
 if(versionIssues.length)push(uiT('版本提示')+' · '+versionIssues.length,uiT('请与好友核对游戏分支和 MOD 适用版本。'),versionIssues.some(i=>compatibility(M[i]).hard)?'error':'warning','editions');
 if(other)push(uiT('清单与依赖提示 · ')+other,uiT('检查缺失文件、顺序、互斥与版本要求。'),'error','audit');
 if(testing.length)push(uiT('资源覆盖风险 · ')+testing.length+uiT(' 组'),uiT('同名资源可能彼此替换，建议好友也使用相同顺序。'),'warning','audit');
 if(order.some(i=>isUnsubscribed(M[i])))push(uiT('已退订，文件仍在'),uiT('已启用列表中有已退订的工坊项目，文件可能随时被 Steam 移除。'),'warning','workshopUpdates');
 if(download.length||workshopReview||workshopRefresh)push(uiT('工坊更新尚未完成'),uiT('请等 Steam 安装并刷新列表，再和好友核对版本。'),'warning','workshopUpdates');
 if(local.length)push(uiT('本地 MOD · ')+local.length,uiT('局域或远程联机都需要自行准备对应本地文件。分享码只含清单。'),'info');
 if(unknown.length)push(uiT('未声明版本号 · ')+unknown.length,uiT('可导出主文件核对包，检查同版本不同文件的情况。'),'info','hash');
 if(!checks.length)push(uiT('清单检查通过'),uiT('未检测到列表差异和明显依赖问题。进房前仍建议核对好友的列表校验码。'),'ok');
 return {checks,local,unknown,plan,mismatch,absent}
}
async function readyRoom(){
 const {checks,local}=preflightData(),p=activeDraft();
 let fingerprint=uiT('无法生成');try{fingerprint=(await api('share',{value:p})).fingerprint}catch{}
 const html=uiT('<div class="hubTitle" data-room><div><div class="kicker">杀戮尖塔 2　✦　')+esc(releaseCaption())+'</div><strong>'+esc(profileName())+'</strong><div class="sub">'+order.length+uiT(' 个已选 · ')+(order.length-local.length)+uiT(' 个工坊 · ')+local.length+uiT(' 个本地</div></div><div class="finger"><small>校验码 · 仅供比对</small><b>')+esc(fingerprint)+'</b></div></div>'+
 checks.map(c=>'<div class="setting preflight"><div class="grow"><b class="'+(c.severity==='error'?'red':c.severity==='warning'?'amber':c.severity==='ok'?'green':'')+'">'+esc(c.title)+'</b><p class="sub">'+esc(c.body)+'</p></div>'+(c.goto?choice(c.goto,uiT('查看'),'small'):'')+'</div>').join('')+
 uiT('<p class="sub">校验码用于比对顺序、来源、总开关和声明版本。可用核对包再检查清单、DLL 和 PCK 内容。检查不包含本地存档、个人配置和运行中的游戏逻辑。</p>');
 const k=await box(uiT('联机前体检'),html,[['close',uiT('关闭')],['text',uiT('复制体检结果')],['hash',uiT('导出主文件核对包')],['share',uiT('复制联机码'),'gold']]);
 if(k==='share')return quickShare();
 if(k==='hash')return exportProof();
 if(k==='text')return copyText([uiT('阿九的尖塔Mod管理器 · 联机前体检'),uiT('游戏 ')+releaseCaption()+uiT(' · 列表校验码 ')+fingerprint,order.length+uiT(' 个已选 · ')+local.length+uiT(' 个本地 · 总开关')+(language==='zh'?'':' ')+(master?uiT('开'):uiT('关')),...checks.map(x=>x.title+'　'+x.body)].join('\r\n'),uiT('体检结果'));
 if(k==='saved'&&active>=0)return compareAndUse(profiles[active],active);
 if(k==='setup')return reportBox('setup');
 if(k!=='close')return act(k,$('body'))
}
async function exportProof(){
 const p=activeDraft(),bytes=order.reduce((s,i)=>s+M[i].bytes,0);
 if(!valid(p)||!order.length)throw Error(uiT('请先选择有效的 MOD 列表。'));
 if(!await confirmBox(uiT('为好友生成主文件核对包？'),uiT('将只读检查 ')+order.length+uiT(' 个 MOD，约 ')+humanBytes(bytes)+uiT('。<p>导出的 JSON 包含联机播放集和每个 MOD 的 SHA-256 校验值。好友可在“导入 / 导出”打开，对比文件是否一致。</p><p class="sub">检查 JSON 清单以及声明的主 DLL、PCK，不会打包文件本身、账号、存档或其他本机资料。大型列表需要一点时间。</p>'),uiT('开始核对')))return;
 const hashes=await job(uiT('正在计算文件校验值…'),'hashes',{indices:order});
 if(await api('export',{name:p.name+uiT(' · 联机主文件核对'),value:{format:'spire2-check/1',playlist:p,hashes}}))notify(uiT('已导出播放集和主文件校验值'))
}
async function receiveProof(data){
 const p=data.playlist;
 if(!valid(p)||!Array.isArray(data.hashes)||data.hashes.length!==p.items.length||!data.hashes.every(h=>typeof h==='string'&&/^[A-F0-9]{64}$/.test(h)))throw Error(uiT('主文件核对包不完整或格式错误。'));
 await compareAndUse(compact(p),-1,data.hashes)
}
async function verifyProof(p,hashes){
 const indices=available(p);
 if(!indices.length)return uiT('<p class="amber">本机没有可核对的对应 MOD。</p>');
 let values=await job(uiT('正在读取本机清单和主文件…'),'hashes',{indices});
 const expected=new Map(p.items.map((m,i)=>[identity(m),hashes[i]]));
 const bad=indices.filter((i,n)=>values[n]!==expected.get(identity(M[i])));
 const small=s=>s.slice(0,10)+'…';
 return '<div class="proof '+(bad.length?'red':'green')+uiT('"><b>主文件核对 · 一致 ')+(indices.length-bad.length)+' / '+indices.length+uiT(' 项')+(bad.length?uiT('　不同 ')+bad.length+uiT(' 项'):'')+'</b>'+
  (bad.length?uiT('<p>标记不同的 MOD，其清单或声明的主文件与对方不同。仅同步加载顺序无法修复文件差异。</p><details open class="diffGroup"><summary>本机 / 好友的 SHA-256 前缀</summary>')+bad.map(i=>'<div class="diffRow"><span>'+esc(M[i].id)+'</span><small>'+small(values[indices.indexOf(i)])+' / '+small(expected.get(identity(M[i])))+'</small></div>').join('')+'</details>':'')+
  uiT('<div class="sub">仅核对双方都安装的清单与声明的主 DLL、PCK。个人配置及其他文件不在此范围内。</div></div>')
}
function combine(a,b,kind){
 const left=new Set(a.items.map(identity)),right=new Set(b.items.map(identity));
 let items=kind==='union'?[...a.items,...b.items.filter(x=>!left.has(identity(x)))]:a.items.filter(x=>kind==='common'?right.has(identity(x)):!right.has(identity(x)));
 let repeated=new Set(),seen=new Map(),versions=[];
 for(let m of items){
   let k=mergeIdentity(m);
   if(seen.has(k)&&seen.get(k)!==m.workshop)repeated.add(m.id);
   seen.set(k,m.workshop);
   let other=b.items.find(t=>identity(t)===identity(m));if(other&&other.version!==m.version)versions.push(m.id)
 }
 const first=items.findIndex(x=>x.id==='ModLaunchManager');if(first>0)items.unshift(items.splice(first,1)[0]);
 const dependencies=[...new Set(items.flatMap(x=>{
  let i=indexList([x])[0];return i===undefined?[]:M[i].deps.filter(d=>!d.optional&&!items.some(z=>z.id===d.id)).map(d=>d.id)
 }))];
 return {target:compact({...a,items}),repeated:[...repeated],versions,dependencies}
}
async function mergeProfile(i){
 const a=activeDraft(),b=profiles[i];if(!b)return;
 const kinds={union:uiT('合并'),common:uiT('共同项目'),diff:uiT('只保留当前独有')};
 let kind='union';
 while(true){
  let {target,repeated,versions,dependencies}=combine(a,b,kind);
  let body=uiT('<div class="intro" data-room><span class="hubCat"></span><div><strong>当前列表 ')+a.items.length+uiT(' 项　与　')+esc(b.name)+' '+b.items.length+uiT(' 项</strong><p class="sub">按当前列表顺序保留项目，合并时再追加对方独有的项目。缺失项保留，结果另存，不会改写原播放集或游戏设置。</p></div></div>')+
   '<div class="tabs">'+Object.entries(kinds).map(([k,title])=>choice(k,title,kind===k?'here':'plain')).join('')+'</div>'+
   (versions.length?uiT('<p class="amber">双方记录的版本不同，将沿用当前列表版本　')+esc(versions.join(uiT('、')))+'</p>':'')+
   (dependencies.length?uiT('<p class="amber">结果缺少必要前置　')+esc(dependencies.join(uiT('、')))+uiT('。载入后可补齐前置并排序。</p>'):'')+
   (repeated.length?uiT('<p class="red">同一 ID 来自不同工坊项目，请先分别确认来源　')+esc(repeated.join(uiT('、')))+'</p>':'')+diff(target);
  const ans=await box(uiT('组合播放集'),body,[['close',uiT('取消')],...(!repeated.length&&valid(target)?[['save',uiT('另存 ')+target.items.length+uiT(' 项'),'gold']]:[])]);
  if(ans==='close')return;
  if(ans==='save'){
    let name=await ask(uiT('保存组合结果'),nameFor(kinds[kind]+' · '+b.name));if(!name)continue;
    await saveNew({...target,name,note:uiT('由当前列表与“')+b.name+uiT('”组合。')});notify(uiT('已另存“')+name+uiT('”，当前列表未变'));return
  }
  if(Object.hasOwn(kinds,ans))kind=ans
 }
}
