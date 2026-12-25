// Only local screenshots with fictional playsets. Load one page at a time.
const guidePages=[
 ['home','layers','开始管理','先保存当前搭配','在设置里核对游戏路径和 Steam 账号对应的配置。点顶部「新建」，保存你现在的搭配。','开关和拖动排序默认自动应用。点击「启动游戏」会先保存再启动。游戏运行时，同一按钮改为「关闭游戏」。','F5 重新扫描。已应用的配置可从「备份与还原」找回。'],
 ['drag','sort','拖动排序','让前置 MOD 先加载','按住行内文字或六点把手，上下拖到金色插入线处松开。拖到另一栏可以启用或停用。','按住 Ctrl 多选，Shift 连选。也可以点右栏的「依赖排序」，按前置关系调整顺序。','Ctrl+Z 撤销，Ctrl+Y 重做。右栏序号表示加载顺序。'],
 ['sets','star','播放集','单人和联机各存一套','点「播放集」搜索名称、备注或 MOD ID。可以置顶常用搭配，或先创建副本再试新 MOD。','载入播放集后默认自动应用。只想留存好友的搭配时，选择「仅存为播放集」。','Ctrl+S 保存播放集。保存时不会改写游戏当前配置。'],
 ['share','friends','好友联机','把完整联机码发给好友','点右上「复制联机码」，把 ST2- 开头的整串内容发给好友。聊天软件截断长消息时，可改发导出的 JSON。','好友在主界面按 Ctrl+V，核对缺失项、版本和顺序。两边再做「联机前体检」，确认游戏分支相同。','短校验码只用来比对。联机码不含 MOD 文件和存档。'],
 ['branch','shield','兼容性','先看分支，再查冲突','点底栏的游戏版本查看正式版或测试版。红色版本提示表示明确不匹配，金色表示目标版本不同，需要核对。','本地和工坊的同一 MOD ID 会标红。只启用一份，再点「冲突检查」查看缺失前置和资源覆盖。','作者没写兼容范围时，仍需进游戏验证。'],
 ['menu','steam','工坊操作','右键直达订阅作品','右键订阅的 MOD，选择「打开创意工坊」。选中后按 Shift+W 也能打开。单击切换封面，Esc 回到书房。','Steam 负责下载订阅更新，管理器读取状态并刷新列表。若 Windows 提示权限受限，先退出并将管理器移到普通目录。','退订前先保存播放集。Steam 可能稍后才清理磁盘文件。'],
 ['author','upfile','作者上传','新建作品或更新原条目','点「上传 / 更新」。新作品默认仅自己可见。更新时选原作品并核对工坊编号，保留原订阅关系。','合并上传时选主 MOD 的目录或 ZIP，每个子 MOD 放入独立子目录。提交前请核对所有清单、封面和可见性。','Steam 接收后，在「提交记录与审核」里查询游戏审核结果。']
];
async function fieldGuide(){
 if(!state||modal.open||working)return;
 dismissMenus();
 let page=0,zoom=false;
 while(true){
  const pages=guidePages,[key,ic,name,title,a,b,hint]=pages[page],t=x=>esc(uiT(x));
  const tabs=pages.map(([k,id,title],i)=>'<button class="folioTab" data-choice="page'+i+'" aria-pressed="'+(i===page)+'">'+icon(id,16)+t(title)+'</button>').join('');
  const pic='<img class="folioImage" src="https://assets.spire.invalid/guide-'+language+'-'+key+'.png" alt="'+t(title)+'">';
  const html=zoom?'<button class="folioZoom" data-choice="zoom" title="'+t('返回')+'">'+pic+'</button>':
   '<div class="folioTabs">'+tabs+'</div><div class="folioSpread"><button class="folioArt" data-choice="zoom" title="'+t('点击放大示例')+'">'+pic+'<span>'+icon('search',15)+t('点击放大示例')+'</span></button><article><small>✦　0'+(page+1)+'　/　0'+pages.length+'</small><h3>'+t(title)+'</h3><p>'+t(a)+'</p><p>'+t(b)+'</p><div class="folioHint">'+t(hint)+'</div></article></div>';
  const options=zoom?[['zoom',uiT('返回'),'gold']]:[['close',uiT('关闭')],...(page?[['prev',uiT('上一页')]]:[]),page===pages.length-1?['close',uiT('完成'),'gold']:['next',uiT('下一页'),'gold']];
  const answer=box(uiT('操作图解')+'　·　'+uiT(name),html,options);
  modal.classList.add('folio');if(zoom)modal.classList.add('magnified');
  modal.onkeydown=e=>{
   if(e.key==='Escape'&&zoom){e.preventDefault();modal.querySelector('[data-choice=zoom]').click();return}
   if(!zoom&&(e.key==='ArrowLeft'||e.key==='ArrowRight')){
     e.preventDefault();modal.querySelector(e.key==='ArrowLeft'?'[data-choice=prev]':'[data-choice=next]')?.click()
   }
  };
  if(!zoom)modal.querySelector('[aria-pressed="true"]').focus();
  const action=await answer;
  if(action==='close')return;
  if(action==='zoom'){zoom=!zoom;continue}
  page=action==='next'?page+1:action==='prev'?page-1:Number(action.slice(4));
  if(!pages[page])return
 }
}
document.addEventListener('keydown',e=>{
 if(e.key==='F1'&&!e.repeat&&!e.ctrlKey&&!e.altKey&&!e.shiftKey){
  e.preventDefault();e.stopImmediatePropagation();
  if(!modal.open&&state&&!working&&drag===-1&&$('#veil').hidden)fieldGuide().catch(report)
 }
},true);
