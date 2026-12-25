Object.assign(paths,{
 image:'M3 5h18v14H3ZM4 16l5-5 3 3 3-3 6 6M16 7.5a1.5 1.5 0 1 0 0 3 1.5 1.5 0 1 0 0-3',
 friends:'M15 21v-2a5 5 0 0 0-5-5H7a5 5 0 0 0-5 5v2M8.5 3a4 4 0 1 0 .01 8 4 4 0 0 0-.01-8m7 1a3.6 3.6 0 0 1 0 7m2 3a5 5 0 0 1 4 5v2',
 star:'m12 2 3.1 6.3L22 9.4l-5 4.9 1.2 6.9L12 18 5.8 21.2 7 14.3 2 9.4l6.9-1.1Z',
 pin:'M6 10V7a6 6 0 0 1 12 0v3M5 10h14a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1v-9q0-1 1-1M12 14v3',
 edit:'m3 16 13-13q1-1 2 0l3 3q1 1 0 2L8 21l-6 1Zm11-11 5 5M12 21h10',
 tools:'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zm10 3h6m-3-3v6',
 filter:'M3 4h18v2l-7 7v5l-4 3v-8L3 6Z',
 paw:'M10 10q2-1 4 0l5 5q3 5-2 6l-5-1-5 1q-5-1-2-6Z M4 7a2 3 -30 1 0 .1 0M9 2a2 3 -10 1 0 .1 0M15 2a2 3 10 1 0 .1 0M20 7a2 3 30 1 0 .1 0',
 crown:'M4 16 2 6l5 4 5-7 5 7 5-4-2 10Z M5 20h14M12 10v2',
 shield:'m12 2 8 3v6c0 6-4 9-8 11-4-2-8-5-8-11V5Z M12 7v5m0 3v.1'
});
const typeNames=['前置库','角色','卡牌','遗物','玩法扩展','皮肤','卡面','动画特效','界面','音效音乐','汉化文本','联机','存档','辅助工具','兼容补丁','药水','事件','怪物','章节地图','其他'];
const typeColor=[204,326,264,39,355,340,281,22,186,297,157,209,34,177,26,143,60,5,193,231];
const typeIcon=[1,3,4,8,0,9,4,2,5,8,1,6,7,5,7,8,1,7,0,8];
const classKey=m=>m.source+'|'+m.id;
const autoType=m=>{
 const tags=new Set(),official=new Set();
 const add=(t,c=true)=>{if(c)tags.add(t)};
 const tagMap=[/library|libraries|framework|^core$|依赖库|前置|ライブラリ|前提mod|フレームワーク/,/^(characters?|class|角色|人物|キャラクター|キャラ)$/, /^cards?$|卡牌$|^new cards|^カード$/, /relic|遗物|レリック/,/gameplay|mechanic|content|expansion|modifier|扩展|ゲームプレイ|拡張/,/skin|character art|cosmetic|美化|皮肤|スキン|外見/,/card art|portrait|卡面|カードイラスト|カードアート/,/animation|effects|vfx|动画|特效|アニメーション|エフェクト/,/^(ui|ux|interface|hud|界面)$/, /music|sound|audio|音乐|音效|音楽|効果音/,/translat|language|localiz|汉化|文本|翻訳|日本語化/,/multiplayer|co-?op|联机|マルチ/,/save|存档|セーブ/,/tools?|utility|qol|辅助|工具|ツール|利便性/,/compatib|patches|补丁|互換|パッチ/,/potion|药水|ポーション/,/events?|事件|ancients|イベント/,/monsters?|enemies|怪物|モンスター/,/^acts?$|^maps?$|章节|地图|マップ/];
 for(let raw of [...(m.online?.tags||[]),...(subscription(m)?.tags||[]),...(m.manifestTags||[])]){
   let q=raw.toLowerCase().trim();
   tagMap.forEach((re,n)=>{if(re.test(q))official.add(typeNames[n])})
 }
 const n=(m.id+' '+m.name).toLowerCase(),s=m.description.toLowerCase().slice(0,520),t=n+' '+s;
 const lib=/lib\b|yuicore|前置库|前置模组|ライブラリ|前提mod|library\b|framework/.test(n)||/^(?:shared (?:runtime|base)|modding utility|foundation library)|配置框架|模组框架/.test(s);
 const tr=/translat|locali[sz]ation|汉化|翻译|文本|中文补丁|语言包|日本語化|日本語訳|翻訳/.test(n)||/translation pack|localized text of other/.test(s);
 const art=/cardface|卡图|卡面|卡牌插图|异画|カードイラスト|カードアート|femportraits|_art_signature|animedefectcards|animewaifusilent/.test(n)||/卡图替换|所有卡图|card portraits|卡牌插图|卡图是/.test(s);
 const skin=/skin|换装|战损|皮肤|立绘|娘化|スキン|立ち絵|人物美化|hpwear|merchant2cute|merchantportraits|feminization|visual replacement/.test(n)||/形象与|换装|替换为娘化形象|replace .{0,25}battle visuals|appearance,|event illustrations/.test(s);
 const fx=/anim(?!e)|特效|转场|アニメーション|エフェクト|motion|regentfx|入场/.test(n)||/战斗动画|受击动画|待机动画|专属动作|spine motions/.test(s);
 const coop=/联机|multiplayer|co-?op|quicklink|emotes|マルチプレイ|協力プレイ/.test(n)||/联机快速|联机表情|让联机|for multiplayer|开黑必装|friend-interaction/.test(s);
 const audio=/music|audio|声音|音乐|音效|sfx|之歌|配音|语音|音楽|効果音|ボイス/.test(n)||/新增.{0,15}音效|背景音乐|motions, voices/.test(s);
 const ui=/\bui\b|\bhud\b|界面|menus?|wallpaper|图标|icons\b|主菜单/.test(n);
 const support=/modlaunchmanager|config|damage.?meter|statistics|skada|minty|utility|tool|工具|统计|修改器|管理器|快捷|优化|ツール|マネージャー/.test(n)||/qol compilation|辅助功能/.test(s);
 const comp=/compat|兼容|patch|补丁|互換|パッチ/.test(n),save=/quicksl|saves?|存档|读档|快速sl|セーブデータ/.test(n);
 add('兼容补丁',comp&&!tr);add('前置库',lib);
 add('汉化文本',tr);add('存档',save);
 add('联机',coop&&!tr&&!/singleplayer/.test(n)&&!support);add('辅助工具',support);if(support&&coop)add('联机');
 add('界面',ui&&!lib);add('皮肤',skin&&!/femportraits/.test(n));add('卡面',art);add('动画特效',fx&&!lib);add('音效音乐',audio);
 if(!tr&&!lib&&!art&&!skin&&!fx&&!save){
   add('角色',/new (playable )?(characte[r]|class)|playable character|新角色|角色扩展|可玩角色|新增角色|新キャラクター|プレイアブルキャラ/.test(t));
   add('卡牌',/cardexpan|cards?\b|卡牌拓展|卡牌扩展|新卡牌|添加.{0,18}卡牌|新カード|カードを追加/.test(n+' '+s.replace(/non-card/g,''))&&!/card art|card portraits|卡图|卡面|卡牌插图/.test(n)&&(!support||m.gameplay));
   add('遗物',/relics?|遗物|レリック/.test(n)||/添加.{0,14}遗物|relic, potion|new relic/.test(s));
   add('玩法扩展',m.gameplay!==false&&/拓展|扩展|玩法|新机制|新怪物|新地图|新事件|新的章节|\b4th act|content expansion|additional content|enchantment, monster|engrave them|new event|new shop|ゲームプレイ拡張/.test(t))
 }
 if(lib&&/compat/.test(n))tags.add('兼容补丁');
 // Prefer a specific manifest over broader project-level tags, especially for packs with several children.
 if(!tags.size&&/animat|animations|特效|动画/.test((m.online?.title||'').toLowerCase()))add('动画特效');
 if(m.gameplay===false&&(skin||fx||art||tr||ui)){
   official.delete('角色');official.delete('卡牌');
   if(!skin)official.delete('皮肤')
 }
 if(tr){official.delete('辅助工具');official.delete('联机')}
 if(lib||comp)official.delete('辅助工具');
 if(lib||save||m.gameplay===false)official.delete('玩法扩展');
 if(!tags.size&&!official.size)add(m.gameplay?'玩法扩展':'其他');
 return {list:[...new Set([...tags,...official])],official:[...official]}
};
function tagMods(){
 for(let m of M){
  let t=autoType(m),custom=prefs.categories?.[modKey(m)];
  m.manual=Array.isArray(custom)&&custom.some(x=>typeNames.includes(x));
  m.kinds=m.manual?custom.filter(x=>typeNames.includes(x)):t.list;
  m.typeSource=m.manual?uiT('手动标注'):t.official.length&&((m.online?.tags||[]).length||(subscription(m)?.tags||[]).length)?uiT('工坊标签 + 本地推断'):uiT('本地推断');
  m.kind=typeNames.indexOf(m.kinds[0]);
  m.search=[m.name,m.id,m.author,m.workshop,m.online?.title,subscription(m)?.title,workshopFacts.get(m.workshop)?.title,...(m.online?.tags||[]),...(subscription(m)?.tags||[]),...(m.manifestTags||[]),...m.kinds.flatMap(uiAliases)].join(' ').toLowerCase()
 }
}
function tag(m,t){return '<span class="type" style="--th:'+typeColor[typeNames.indexOf(t)]+'" title="'+esc(m.typeSource+' · '+m.kinds.map(uiT).join(' / '))+'">'+esc(uiT(t))+'</span>'}
async function categories(i){
 let m=M[i],auto=autoType(m);
 let x=await box(uiT('标注 MOD 类型'),'<strong>'+esc(m.name)+uiT('</strong><p>可选择多个类别，点击顺序决定主标签。</p><div class="categories">')+typeNames.map((t,k)=>'<label><input type="checkbox" value="'+t+'" '+(m.kinds.includes(t)?'checked data-added="'+m.kinds.indexOf(t)+'"':'')+'>'+uiT(t)+'</label>').join('')+'</div>'+
 uiT('<p class="sub">本地与工坊识别　')+esc(auto.list.map(uiT).join(uiT('、')))+uiT('</p><p class="sub">原始工坊标签　')+esc([...new Set([...(m.online?.tags||[]),...(subscription(m)?.tags||[])])].join(uiT('、'))||uiT('暂无缓存'))+'</p>',[['close',uiT('取消')],['auto',uiT('恢复自动识别')],['save',uiT('保存标签'),'gold']]);
 if(x==='close')return;
 let c={...(prefs.categories||{})},k=modKey(m);
 if(x==='auto')delete c[k];else{
   let checked=$$('.categories input:checked').sort((a,b)=>+a.dataset.added-+b.dataset.added).map(x=>x.value);
   if(!checked.length)throw Error(uiT('请至少选择一个分类'));
   c[k]=checked
 }
 await persist(profiles,hidden,{categories:c});tagMods();draw();notify(uiT('已更新分类'))
}
function getConflicts(list){
 const results=[],known=new Set();
 for(let i of list){
  let m=M[i];
  for(let j of list){
   if(j===i)continue;
   let peer=M[j],rule=rules.find(r=>Array.isArray(r)&&r.includes(modKey(m))&&r.includes(modKey(peer)));
   let same=m.id.toLowerCase()===peer.id.toLowerCase();
   let reason=same?uiT('MOD ID 相同或仅大小写不同'):rule?uiT('你设置的互斥规则'):m.conflicts?.includes(peer.id)?uiT('清单声明互斥'):'';
   if(!reason)continue;
   let key=Math.min(i,j)+':'+Math.max(i,j);if(known.has(key))continue;
   results.push({a:i,b:j,reason});known.add(key)
  }
 }
 return results
}
const activePairs=(list=order)=>(state.audit?.pairs||[]).filter(p=>!mutedPair(p)&&list.includes(p.a)&&list.includes(p.b));
const related=i=>(state.audit?.pairs||[]).filter(p=>p.a===i||p.b===i);
function verifyMore(problems){
 for(let x of getConflicts(order)){
   problems.add(x.a);problems.add(x.b);
   issues.push({i:x.a,j:x.b,s:x.reason+' · '+M[x.b].name})
 }
 const chk=(i,k,msg)=>{problems.add(i);issues.push({i,j:k,s:msg})};
 for(let i of order){
   let m=M[i],pos=order.indexOf(i);
   for(let j of pinnedBefore(i,order))if(pos<order.indexOf(j))chk(i,j,uiF('按自定义顺序，应排在 {0} 之后',M[j].name));
   for(let x of m.before||[]){let j=order.find(n=>M[n].id===x);if(j!==undefined&&pos>order.indexOf(j))chk(i,j,uiF('清单要求排在 {0} 之前',x))}
   for(let x of m.after||[]){let j=order.find(n=>M[n].id===x);if(j!==undefined&&pos<order.indexOf(j))chk(i,j,uiF('清单要求排在 {0} 之后',x))}
 }
 let stack=[],seen=new Set();
 const visit=i=>{
   if(stack.includes(i)){
     const cycle=stack.slice(stack.indexOf(i));
     for(let x of cycle)problems.add(x);
     chk(i,i,uiT('循环依赖 · ')+[...cycle,i].map(n=>M[n].id).join(' → '));return
   }
   if(seen.has(i))return;seen.add(i);stack.push(i);
   for(let d of M[i].deps.filter(x=>!x.optional)){
    let j=order.find(n=>M[n].id===d.id);if(j!==undefined)visit(j)
   }
   stack.pop()
 };
 order.forEach(visit)
}
async function precheck(list){
 let next=[...order,...list];
 if(!await protect(next))return false;
 const bad=getConflicts(next).filter(x=>list.includes(x.a)||list.includes(x.b));
 const overlap=activePairs(next).filter(p=>p.level===2&&(list.includes(p.a)||list.includes(p.b)));
 const lines=list.flatMap(i=>compatibilityNotice(M[i]).map(text=>'<p class="red">'+esc(M[i].name)+' · '+esc(text)+'</p>')).join('')+bad.map(x=>'<p class="red">'+names([x.a,x.b])+' · '+esc(x.reason)+'</p>').join('')+overlap.slice(0,8).map(x=>'<p>'+names([x.a,x.b])+'</p><div class="path">'+esc(x.files[0]?.path)+'</div>').join('');
 if(lines)return confirmBox(uiT('发现可能的冲突'),lines+uiT('<div class="sub">资源覆盖有时是有意替换。继续只调整当前草稿，可在冲突检查中查看详情。</div>'),uiT('仍然加入'));
 return true
}
function reportHtml(){
 return issues.map(x=>'<div class="alert">'+choice('go'+x.i,M[x.i].name,'small')+'<span>'+esc(x.s)+'</span></div>').join('')+warnings.map(x=>'<p class="red">'+esc(x)+'</p>').join('')
}
function pairHtml(p){
 const a=order.includes(p.a),b=order.includes(p.b);
 let ids=[p.a,p.b];if(a&&b)ids.sort((x,y)=>order.indexOf(x)-order.indexOf(y));
 let file=f=>'<div class="finding"><code>'+esc(f.path)+'</code><p>'+esc(uiNative(f.detail))+'</p>'+(f.samples?.length?uiT('<small>示例　')+esc(f.samples.join(uiT('、')))+'</small>':'')+'</div>';
 return '<div class="riskBox"><div class="riskHdr"><b class="'+(p.level===2?'amber':'sub')+'">'+(p.files[0]?.kind==='atlas'?uiT('图集布局不同'):p.level===2?uiT('资源可能互相覆盖'):uiT('文本或导入信息不同'))+'</b><span class="sub">'+p.count+(p.count===1&&language==='en'?' matching path':uiT(' 个同名路径'))+'</span></div><div class="chips">'+ids.map(i=>choice('go'+i,(order.includes(i)?'#'+(order.indexOf(i)+1):uiT('未启用'))+'  '+M[i].name,'target')).join(uiT('<span class="sub">与</span>'))+'</div>'+
 p.files.slice(0,1).map(file).join('')+(p.files.length>1?uiT('<details><summary>查看其余 ')+(p.files.length-1)+uiT(' 条</summary>')+p.files.slice(1).map(file).join('')+'</details>':'')+
 (p.count>p.files.length?uiT('<small>重叠路径过多，已折叠次要结果。</small>'):'')+
 '<div class="chips">'+ids.filter(i=>order.includes(i)).map(i=>choice('disable'+i,uiT('停用 ')+M[i].id,'plain','minus')).join('')+'</div></div>'
}
function statusText(){
 let a=state.audit,hot=activePairs(),hard=hot.filter(p=>p.level>1);
 let stats=uiT('<p class="sub">扫描 ')+a.read+' / '+a.packs+uiT(' 个 PCK，共 ')+a.entries.toLocaleString(languageTags[language])+uiT(' 条目录记录。忽略常见工程文件和内容相同的资源。</p>');
 stats+=a.warnings.map(uiNative).map(s=>'<p class="amber">'+esc(s)+'</p>').join('');
 return stats
}

function auditText(){
 const a=state.audit;
 let lines=[uiT('阿九的尖塔Mod管理器 · 配置检查'),uiT('游戏 ')+releaseCaption()+' · '+M.length+uiT(' 个 MOD · 已选 ')+order.length+uiT(' · 总开关')+(language==='zh'?'':' ')+(master?uiT('开'):uiT('关')),
   a.read+'/'+a.packs+uiT(' 个 PCK，')+a.entries+uiT(' 条资源目录记录'),'',...issues.map(x=>uiT('[需处理] ')+M[x.i].id+' '+x.s),...a.warnings.map(uiNative)];
 for(const [id,g] of sharedInstalls)lines.push('['+uiT('本地与工坊重复')+'] '+id+' · '+g.map(i=>(M[i].workshop||uiT('本地'))+' '+M[i].version).join(' / ')+' · '+copyStatus(g));
 for(let p of activePairs()){
  lines.push('','['+(p.level===2?uiT('覆盖风险'):uiT('提示'))+'] '+M[p.a].id+' / '+M[p.b].id+' · '+p.count+uiT(' 个路径'));
  for(let f of p.files)lines.push(f.path+'　'+uiNative(f.detail)+(f.samples?.length?uiT('  示例 ')+f.samples.join(', '):''))
 }
 lines.push('',uiT('当前加载顺序'),...order.map((i,n)=>[n+1,M[i].id,M[i].version,M[i].workshop||uiT('本地')].join('  ')));
 lines.push('',uiT('仅依据安装的 MOD 清单和可读取的 PCK 目录检查，代码层与运行时行为请结合游戏日志验证。'));
 return lines.join('\r\n')
}
async function reportBox(tab='active',focus=-1){
 while(true){
  const live=activePairs(),others=state.audit.pairs.filter(p=>!order.includes(p.a)||!order.includes(p.b)),high=live.filter(p=>p.level===2);
  const tabs=[['active',uiT('当前列表'),live.length+issues.length],['off',uiT('未同时启用'),others.length],['setup',uiT('扫描详情'),warnings.length+missing.length+newItems.length],['logs',uiT('游戏日志'),'']];
  let body='<div data-room class="auditTop"><span class="hubCat"></span><div><strong>'+issues.length+uiT(' 项需检查　·　')+high.length+uiT(' 组覆盖风险　·　')+(live.length-high.length)+uiT(' 组提示</strong><p class="sub">依据清单、依赖关系与可读的 PCK 资源目录。资源重叠不能直接判定不兼容，DLL 运行时行为需进游戏确认。</p></div></div><div class="tabs">')+tabs.map(([k,n,t])=>choice('tab:'+k,n+(t?' '+t:''),tab===k?'here':'plain')).join('')+'</div>';
  if(tab==='active'){
    body+=duplicateSummary();
    body+=reportHtml()||uiT('<p class="green">未发现缺失前置、版本超限、启用项重复或已声明的互斥问题。</p>');
    if(high.length)body+=uiT('<p class="sub">点击 MOD 名称可定位。遇到卡图、皮肤或界面异常，建议先建测试播放集，每次只保留一方验证。</p>');
    body+=high.map(pairHtml).join('');
    if(live.length>high.length)body+=uiT('<details class="tipBlock"><summary>较低风险 · ')+(live.length-high.length)+uiT(' 组文本或导入差异</summary>')+live.filter(p=>p.level<2).map(pairHtml).join('')+'</details>';
    body+=statusText()
  }else if(tab==='off'){
    body+=uiT('<p class="sub">这些组合当前没有同时启用。仅在尝试一起启用时提醒。</p>')+others.map(pairHtml).join('')||uiT('未发现重叠资源。')
  }else if(tab==='setup'){
    body+=duplicateSummary()+statusText()+uiT('<h3>新增 · 尚未写入游戏配置</h3><div class="chips">')+(newItems.map(i=>choice('go'+i,M[i].name)).join('')||uiT('无'))+'</div>'+
      (newItems.length?uiT('<p class="sub">')+(autoApplyOn()?uiT('新增项目会在启动游戏前自动写入配置，也可以点击“自动应用”立即写入。'):uiT('游戏可能在首次启动时自动加载未记录项目。点击“应用更改”可明确写入启停状态。'))+uiT('</p>'):'')+
      uiT('<h3>旧记录 · 未找到文件</h3><p>')+esc(missing.map(x=>x.id).join(uiT('、'))||uiT('无'))+'</p>'+
      (state.config.hasPlan?'<h3>Mod Launch Manager</h3><p>'+(state.config.planDiff?uiT('游戏与启动器方案有差异，可用顶部播放集切换查看。'):uiT('方案与游戏列表相符。'))+uiT('总开关开启且已启用该 MOD 时，应用会同步两份配置。</p>'):'')+
      uiT('<h3>已忽略的资源重叠</h3><div class="chips">')+(state.audit.pairs.map((p,j)=>mutedPair(p)?choice('unmute'+j,uiT('恢复 · ')+M[p.a].name+' / '+M[p.b].name,'small'): '').join('')||uiT('无'))+'</div>'+
      uiT('<h3>扫描提示</h3><p>')+esc(warnings.join('\n')||uiT('无'))+uiT('</p><h3>自定义互斥</h3><div class="chips">')+(rules.map((r,k)=>choice('unrule'+k,r.map(x=>x.slice(x.indexOf('|')+1)).join(' × '),'','close')).join('')||uiT('右键 MOD 可以设置一对互斥项目。'))+'</div>'
  }else if(tab==='logs'){
    const log=await api('logs');
    body+='<p class="sub">'+(log.time?uiT('上次游戏日志 ')+log.time+' · '+log.total+uiT(' 条不同的 MOD 相关错误或警告。显示最近 40 条。日志可能对应旧方案，归属仅供参考。'):uiT('还没有找到 godot.log。'))+'</p>'+
     log.items.map(x=>'<div class="finding">'+(x.index>=0?choice('go'+x.index,M[x.index].name,'small'):'')+'<p class="path">'+esc(x.message)+'</p></div>').join('')+choice('openLogs',uiT('打开游戏日志目录'),'','folder')
  }else if(tab==='one'&&M[focus]){
   const m=M[focus],list=related(focus);
   body+='<h3>'+esc(m.name)+' · '+m.resources+uiT(' 个纳入比对的 PCK 资源</h3>')+
      '<p>'+esc([...modWarnings(m),...compatibilityNotice(m),...issues.filter(x=>!x.edition&&(x.i===focus||x.j===focus)).map(x=>x.s)].join('\n')||uiT('没有此项的清单错误提示。'))+'</p>'+
      uiT('<p class="sub">含未同时启用的组合。</p>')+(list.map(pairHtml).join('')||uiT('<p>未发现与其他包重叠的有效资源。</p>'))
  }
  let ans=await box(uiT('冲突与依赖检查'),body,[['close',uiT('关闭')],['copy',uiT('复制报告')],['ranks',uiT('顺序规则')],['fix',uiT('补齐前置并排序'),'gold']]);
  if(ans==='close')return;
  if(ans==='copies')return duplicateBox();
  if(ans==='copy'){await api('copy',{text:auditText()});notify(uiT('检查报告和加载顺序已复制'));return}
  if(ans.startsWith('tab:')){tab=ans.split(':')[1];continue}
  if(ans.startsWith('go'))return jump(+ans.slice(2));
  if(ans.startsWith('disable')){await toggle(+ans.slice(7));continue}
  if(ans.startsWith('unmute')){await mutePair(state.audit.pairs[+ans.slice(6)]);continue}
  if(ans.startsWith('unrule')){let next=rules.filter((_,n)=>n!==+ans.slice(6));await persist(profiles,hidden,{rules:next});rules=next;draw();continue}
  if(ans==='openLogs')return openFolder('logs');
  if(ans==='ranks')return sortRulesBox();
  if(ans==='fix')return fix()
 }
}
async function fix(){
 let next=sorted(order,true),extra=next.filter(i=>!order.includes(i)),miss=new Set();
 for(let i of next)for(let d of M[i].deps)if(!d.optional&&byId(d.id)<0)miss.add(d.id);
 if(next.join()===order.join())return notify(miss.size?uiT('尚未安装 ')+[...miss].join(uiT('、')):uiT('前置已齐全，当前顺序符合声明要求'));
 if(!await confirmBox(uiT('按依赖调整播放集？'),(extra.length?uiT('同时启用 ')+shortNames(extra)+uiT('。'):'')+uiT('前置项目将排在使用它们的 MOD 前面。不会自动停用出现资源覆盖的项目。')+(miss.size?uiT('<p>仍需安装 ')+esc([...miss].join(uiT('、')))+'</p>':''),uiT('调整列表')))return;
 if(await precheck(extra))change(next)
}
async function setRule(i){
 let opts=M.map((m,n)=>({m,n})).filter(x=>x.n!==i).sort((a,b)=>a.m.name.localeCompare(b.m.name,'zh-CN'));
 let action=await box(uiT('设置互斥提醒'),'<strong>'+esc(M[i].name)+uiT('</strong><p>选择不希望一起启用的另一个 MOD。以后加载播放集或启用相关 MOD 时会自动提示。</p><select id="partner">')+opts.map(({m,n})=>'<option value="'+n+'">'+esc(m.name+' · '+m.id)+'</option>').join('')+uiT('</select><p class="sub">可在“冲突检查 → 扫描详情”中移除规则。</p>'),[['close',uiT('取消')],['yes',uiT('保存规则'),'gold']]);
 if(action!=='yes'||opts.length===0)return;
 let pair=[modKey(M[i]),modKey(M[+$('#partner').value])].sort();
 let next=[...rules.filter(r=>JSON.stringify(r)!==JSON.stringify(pair)),pair];
 await persist(profiles,hidden,{rules:next});rules=next;draw();notify(uiT('已保存这对 MOD 的互斥规则'))
}
async function extraAction(action,el,e,i){
 const m=M[i],k=m?modKey(m):'';
 switch(action){
 case 'about':{
  let x=await box(uiT('阿九的尖塔Mod管理器'),uiT('<div class="hero about"></div><h3>阿九的尖塔Mod管理器　v')+esc(MANAGER_VERSION)+uiT('</h3><p>为《杀戮尖塔 2》Steam 版制作。角色原画由阿九提供。</p><p class="sub">默认显示书房。单击 MOD 切换左侧封面，点大图放大，按 Esc 回到书房。双击行内文字切换启停，拖动调整顺序。Ctrl 多选，Shift 连选，Ctrl+A 选择本栏全部。右键可收藏、锁定、标注类型、记笔记或指定互斥组合。顶部“播放集”管理多套配置。</p><p class="sub">Ctrl+S 保存播放集　Ctrl+Z 撤销　Ctrl+Y 重做　F5 重新扫描</p>'),[['guide',uiT('操作图解')+' · F1'],['manager',uiT('管理器更新')],['license',uiT('第三方许可')],['close',uiT('完成'),'gold']]);
  if(x==='guide')return fieldGuide();
  if(x==='manager')return managerUpdates();
  if(x==='license')await box(uiT('第三方许可'),'<pre class="licenses">'+esc(await api('license'))+'</pre>');
  return
 }
 case 'guide':return fieldGuide();
 case 'tools':return menu(el,[['guide',uiT('操作图解')+' · F1','book'],['startupInfo',uiT('启动诊断'),'info'],['editions',uiT('游戏版本与分支'),'layers'],['workshopUpdates',uiT('工坊 MOD 更新'),'downfile'],['managerUpdates',uiT('管理器本体更新'),'reload'],['authoring',uiT('创作中心 · 上传与更新'),'upfile'],['localList',uiT('扫描本地 MOD 文件'),'search'],...(sharedInstalls.size?[['allCopies',uiT('本地与工坊重复')+' · '+sharedInstalls.size,'copy','red']]:[]),['groups',uiT('我的文件夹'),'folder'],['ready',uiT('联机前体检'),'friends'],['changedMods',uiT('更新与安装记录'),'history'],['diagnosis',prefs.diagnostic?uiT('继续故障排查'):uiT('故障排查'),'shield'],['subs',uiT('读取 Steam 订阅时间'),'steam'],['gallery',uiT('工坊图库与封面'),'image'],['covers',uiT('刷新工坊信息'),'downfile'],['files',uiT('打开目录'),'folder'],['logs',uiT('最近游戏日志'),'history'],['audit',uiT('冲突与依赖检查'),'shield'],['priorities',uiT('自定义加载顺序'),'sort'],['fix',uiT('补齐前置并排序'),'wand'],['vault',uiT('已移出的本地 MOD'),'folder'],null,['undo',uiT('撤销调整'),'back'],['redo',uiT('重做调整'),'reload'],['art',uiT('更换管理器封面'),'edit'],['about',uiT('关于阿九'),'crown']]);
 case 'ready':return readyRoom();
 case 'logs':return reportBox('logs');
 case 'fix':return fix();
 case 'modCheck':return reportBox('one',i);
 case 'rule':return setRule(i);
 case 'category':return categories(i);
 case 'fav':case 'pin':{
    let old=action==='fav'?favs:pins,marked=old.includes(k),n=marked?old.filter(s=>s!==k):[...old,k];
    if(action==='fav'){await persist(profiles,hidden,{favs:n});favs=n}else{await persist(profiles,hidden,{pins:n});pins=n}
    draw();notify((marked?uiT('已取消'):uiT('已'))+(action==='fav'?uiT('收藏'):uiT('锁定'))+' · '+m.name);return
 }
 case 'note':{
    let a=await box(uiT('本机备注'),'<strong>'+esc(m.name)+uiT('</strong><textarea id="note" maxlength="500" placeholder="例如 与某个皮肤搭配使用，或只在单人模式开启">')+esc(labels[k]||'')+uiT('</textarea><p class="sub">可从搜索框查找备注。联机码不会包含此内容。</p>'),[['close',uiT('取消')],['save',uiT('保存'),'gold']]);
    if(a==='save'){let n={...labels,[k]:$('#note').value.trim()};await persist(profiles,hidden,{labels:n});labels=n;draw()}return
 }
 case 'multi':{
    let list=sorted(order.filter(i=>M[i].gameplay!==false||M[i].kinds.includes('联机')),true);
    let name=await ask(uiT('联机播放集 · 保留影响玩法、未注明、联机及前置项目'),nameFor(uiT('联机搭配')));
    if(name){await saveNew({...profile(name,list,true),note:uiT('按清单初筛，请和好友对比后再联机。')});return library()}return
 }
 case 'how':return reportBox('setup');
 case 'install':case 'vault':case 'removeLocal':return manageLocal(action,i)
 }
}
function decorate(m,i){
 let isFav=favs.includes(modKey(m)),locked=pins.includes(modKey(m)),foot=related(i).filter(p=>order.includes(p.a===i?p.b:p.a)).length;
 return '<div class="traits"><div class="tags">'+m.kinds.map(t=>tag(m,t)).join('')+'</div>'+btn('category',m.typeSource,'edit','plain small',uiT('修改类型'))+'</div>'+
   '<div class="miniTools">'+btn('fav',isFav?uiT('已收藏'):uiT('收藏'),'star',isFav?'starOn':'')+btn('pin',locked?uiT('已锁定'):uiT('锁定'),'pin',locked?'starOn':'')+btn('note',uiT('备注'),'edit')+btn('modCheck',foot?uiT('覆盖 ')+foot:uiT('检查'),'shield',foot?'amber':'')+'</div>'+
   (labels[modKey(m)]?'<p class="myNote">'+esc(labels[modKey(m)])+'</p>':'')+
   (m.source==='mods_directory'?'<div style="margin-top:8px">'+btn('removeLocal',uiT('移出本地 MOD'),'folder','small')+'</div>':'')
}


