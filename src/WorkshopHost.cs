using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class DeskWindow
{
    // Steamworks is process-global. The foreground UI can always regain the client.
    Task<WorkshopReport> subscriptionWatch;
    CancellationTokenSource endSubscriptionWatch;
    bool checkingDisk;
    static readonly HashSet<string> sessionRequired=new HashSet<string>{
        "scan","workshopRefresh","browse","apply","applyFast","restore","installFolder","installZip",
        "removeLocal","returnLocal","published","ownedItem","coverSources","subscriptions",
        "steamItem","publish","launch","closeGame"
    };
    async Task StopSubscriptionWatch(){
        var run=subscriptionWatch;
        if(run==null)return;
        if(endSubscriptionWatch!=null)endSubscriptionWatch.Cancel();
        try{await run;}catch{}
    }
    async Task WorkshopMessage(string id,string op,Map data){
        if(op=="workshopStop"){
            await StopSubscriptionWatch();Reply(id,true,null);return;
        }
        if(op=="workshopDisk"){
            if(busy||checkingDisk||handoff){Reply(id,null,null);return;}
            checkingDisk=true;
            try{
                var result=await Task.Run(()=>desk.WorkshopEnvironment());
                Reply(id,result,null);
            }finally{checkingDisk=false;}
            return;
        }
        if(subscriptionWatch!=null||busy||handoff){
            Reply(id,WorkshopReport.Info("busy"),null);return;
        }
        string reason=data!=null&&data.ContainsKey("reason")?data["reason"] as string:"";
        if(reason=="once"&&(!data.ContainsKey("confirm")||!Object.Equals(data["confirm"],true))){
            Reply(id,null,"请先确认下载请求。");return;
        }
        using(var cancel=new CancellationTokenSource()){
            endSubscriptionWatch=cancel;
            IProgress<WorkshopReport> pulse=new Progress<WorkshopReport>(p=>{
                if(endSubscriptionWatch==cancel&&!cancel.IsCancellationRequested)Reply("workshopProgress",p,null);
            });
            try{
                subscriptionWatch=Task.Run(()=>desk.SyncWorkshop(reason,pulse.Report,cancel.Token));
                WorkshopReport result=await subscriptionWatch;
                Reply(id,result,null);
            }catch(OperationCanceledException){Reply(id,WorkshopReport.Info("suspended"),null);}
            catch(Exception ex){
                var problem=WorkshopReport.Info("error");
                problem.error=ex is InvalidOperationException||ex is NotSupportedException?ex.Message:"暂时无法读取工坊下载状态。";
                Reply(id,problem,null);
            }finally{subscriptionWatch=null;endSubscriptionWatch=null;}
        }
    }
}
