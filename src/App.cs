using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Program {
    [STAThread]
    static void Main() {
        AppDomain.CurrentDomain.AssemblyResolve += (sender,e)=>{
            string name=new AssemblyName(e.Name).Name;
            if (!name.StartsWith("Microsoft.Web.WebView2.")) return null;
            return Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bin",name+".dll"));
        };
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try { Start(); } catch(Exception e) { MessageBox.Show(e.Message,"V2A"); }
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void Start() { Application.Run(new Editor()); }
}

partial class Editor : Form {
    readonly WebView2 view=new WebView2();
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    CancellationTokenSource wave, job;
    CancellationTokenSource player;
    SemaphoreSlim slots;
    int playbackId;
    Clip clip;
    bool closing;
    public Editor() {
        Text="V2A";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition=FormStartPosition.CenterScreen;
#if TEST
        ShowInTaskbar=false;
        Opacity=0.01;
#endif
        float scale;
        using(var g=CreateGraphics()) scale=g.DpiX/96f;
        var area=Screen.FromControl(this).WorkingArea;
        MinimumSize=new Size((int)(380*scale),(int)(460*scale));
        ClientSize=new Size(Math.Min((int)(738*scale),area.Width-40),Math.Min((int)(714*scale),area.Height-(int)(70*scale)));
        view.Dock=DockStyle.Fill;
        Controls.Add(view);
        Shown+=Initialize;
        FormClosing+=(s,e)=>{
            closing=true;
            StopPreview();
            if(wave!=null) wave.Cancel();
            if(job!=null) { e.Cancel=true; job.Cancel(); }
        };
    }

    async void Initialize(object sender,EventArgs ev) {
        try {
            CoreWebView2Environment.SetLoaderDllFolderPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bin"));
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"V2A","WebView"));
            await view.EnsureCoreWebView2Async(env);
            var core=view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            bool initial=true;
            core.NavigationStarting+=(s,e)=>{ e.Cancel=!initial; initial=false; };
            core.NewWindowRequested+=(s,e)=>e.Handled=true;
            core.WebMessageReceived+=(s,e)=>{
                string message=e.TryGetWebMessageAsString();
                string path=null;
                if(message=="drop" && e.AdditionalObjects.Count>0) {
                    var file=e.AdditionalObjects[0] as CoreWebView2File;
                    if(file!=null) path=file.Path;
                }
                BeginInvoke(new Action(()=>HandleAction(message,path)));
            };
#if TEST
            core.NavigationCompleted+=TestScreen;
#endif
            using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html")))
                core.NavigateToString(r.ReadToEnd());
        } catch(Exception e) { MessageBox.Show("Unable to start WebView2. "+e.Message,"V2A"); Close(); }
    }
    void Send(object data) {
        if (!closing && !IsDisposed) view.CoreWebView2.PostWebMessageAsJson(json.Serialize(data));
    }
    void StopPreview() {
        if(player!=null) player.Cancel();
        player=null;
        slots=null;
    }
    async void Preview(int id,long start,long end) {
        StopPreview();
        playbackId=id;
        Clip source=clip;
        using(var cancel=player=new CancellationTokenSource())
        using(var queue=slots=new SemaphoreSlim(8)) {
            try {
                IProgress<string> delivery=new Progress<string>(pcm=>{
                    if(!cancel.IsCancellationRequested) Send(new {type="pcm",id=id,pcm=pcm});
                });
                await Task.Run(()=>Media.Preview(source,start,end,data=>{
                    // At most two seconds queued. The player returns a slot after each chunk.
                    queue.Wait(cancel.Token);
                    delivery.Report(data);
                },cancel.Token));
                if(!cancel.IsCancellationRequested) Send(new {type="eof",id=id});
            } catch(Exception ex) {
                if(!cancel.IsCancellationRequested) Send(new {type="playError",id=id,error=ex.Message});
            } finally {
                if(player==cancel) { player=null; slots=null; }
            }
        }
    }
    async void HandleAction(string message,string path) {
        if(closing) return;
        if(message=="stop") { StopPreview(); return; }
        if(message.StartsWith("ack ")) {
            if(slots!=null && message=="ack "+playbackId) slots.Release();
            return;
        }
        if (job!=null) { if(message=="cancel") job.Cancel(); return; }
        try {
            if(message.StartsWith("play ") && clip!=null) {
                string[] p=message.Split(' ');
                Preview(int.Parse(p[1]),long.Parse(p[2]),long.Parse(p[3]));
                return;
            }
            StopPreview();
            if(message=="pick") {
                using(var picker=new OpenFileDialog { Title="Choose a video",Filter="Video files|*.mp4;*.mkv;*.mov;*.webm;*.avi;*.m4v;*.mts;*.m2ts;*.flv;*.wmv;*.mpg;*.mpeg;*.ts|All files|*.*" }) {
                    if(picker.ShowDialog(this)!=DialogResult.OK) return;
                    path=picker.FileName;
                }
            }
            if(path!=null) {
                job=new CancellationTokenSource();
                Send(new {type="loading"});
                var loaded=await Task.Run(()=>Media.Inspect(path,job.Token));
                if(wave!=null) wave.Cancel();
                clip=loaded;
                Send(new { type="clip",name=Path.GetFileName(path),duration=clip.Duration,rate=clip.Rate,channels=clip.Channels,depth=clip.Codec=="pcm_f64le"?64:32 });
                wave=new CancellationTokenSource();
                LoadWave(clip,wave.Token);
            } else if(message.StartsWith("save ") && clip!=null) {
                string[] parts=message.Split(' ');
                bool wav=parts[1]=="wav";
                long start=long.Parse(parts[2]), end=long.Parse(parts[3]);
                string ext=wav?"wav":"mp3";
                using(var dialog=new SaveFileDialog { Title="Save audio", FileName=Path.GetFileNameWithoutExtension(clip.Path)+"."+ext,
                    InitialDirectory=Path.GetDirectoryName(clip.Path),DefaultExt=ext,Filter=ext.ToUpper()+" audio|*."+ext,OverwritePrompt=true }) {
#if TEST
                    string output=Path.GetFullPath("build/ui."+ext);
#else
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                    string output=dialog.FileName;
#endif
                    if(!output.EndsWith("."+ext,StringComparison.OrdinalIgnoreCase)) throw new IOException("Save with the ."+ext+" extension.");
                    job=new CancellationTokenSource();
                    Send(new {type="progress",percent=0});
                    IProgress<int> report=new Progress<int>(p=>{ if(job!=null) Send(new {type="progress",percent=p}); });
                    await Task.Run(()=>Media.Export(clip,start,end,wav,output,report.Report,job.Token));
                    Send(new {type="done",output=output});
                }
            }
        } catch(OperationCanceledException) { Send(new {type="cancelled"}); }
          catch(Exception e) { Send(new {type="error",error=e.Message}); }
        finally {
            if(job!=null) job.Dispose();
            job=null;
            if(closing) Close();
        }
    }
    async void LoadWave(Clip current,CancellationToken token) {
        try {
            int[] peaks=await Task.Run(()=>Media.Wave(current,token));
            if(!token.IsCancellationRequested) Send(new {type="wave",peaks=peaks});
        } catch(Exception) { if(!token.IsCancellationRequested) Send(new {type="wave",peaks=new int[0]}); }
    }
}
