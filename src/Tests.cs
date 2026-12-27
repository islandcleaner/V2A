using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
partial class Editor {
    async void TestScreen(object sender,CoreWebView2NavigationCompletedEventArgs e) {
        try {
            var core=view.CoreWebView2;
            core.IsMuted=true;
            await Task.Delay(450);
            Console.WriteLine(e.IsSuccess+" "+await core.ExecuteScriptAsync("document.title+' '+typeof render"));
            using(var f=File.Create("build/empty.png")) await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
            HandleAction("drop",Path.GetFullPath("build/sample clip.mp4"));
            await Task.Delay(650);
            Console.WriteLine(await core.ExecuteScriptAsync("[total,peaks.length,document.body.innerText]"));
            await core.ExecuteScriptAsync("setPoint('start',1250);setPoint('end',2750)");
            await core.ExecuteScriptAsync("$('play').click();window.meter=audio.createAnalyser();output.connect(meter);window.peak=()=>{let s=new Float32Array(meter.fftSize);meter.getFloatTimeDomainData(s);return Math.max(...s)}");
            await Task.Delay(650);
            Console.WriteLine(await core.ExecuteScriptAsync("[audio.state,playing,cursor,peak(),sources.size,$('status').textContent]"));
            if(await core.ExecuteScriptAsync("playing&&cursor>1500&&cursor<2500&&peak()>0.05")!="true")throw new Exception("Playback failed");
            await core.ExecuteScriptAsync("$('play').click();window.pausedAt=cursor");
            await Task.Delay(180);
            if(await core.ExecuteScriptAsync("!playing&&cursor===pausedAt&&sources.size===0")!="true")throw new Exception("Pause failed");
            using(var f=File.Create("build/loaded.png")) await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
            await core.ExecuteScriptAsync("showPosition(2300);$('play').click()");
            await Task.Delay(850);
            if(await core.ExecuteScriptAsync("!playing&&cursor===2750&&sources.size===0")!="true")throw new Exception("Seek/resume failed");
            Console.WriteLine("Preview pause, seek, resume and end passed");
            await core.ExecuteScriptAsync("$('mp3').click();$('extract').click()");
            await Task.Delay(650);
            if(await core.ExecuteScriptAsync("$('status').className==='done'")!="true" ||
                Media.Inspect("build/ui.mp3",CancellationToken.None).Duration!=1500) throw new Exception("UI save failed");
            Console.WriteLine("UI save passed");
            await core.ExecuteScriptAsync("$('reset').click();document.body.dispatchEvent(new KeyboardEvent('keydown',{code:'Space',bubbles:true}))");
            await Task.Delay(2550);
            Console.WriteLine(await core.ExecuteScriptAsync("[playing,cursor,queued,sources.size,$('status').textContent]"));
            if(await core.ExecuteScriptAsync("playing&&cursor>2100&&queued>=3500")!="true")throw new Exception("Streaming failed");
            await core.ExecuteScriptAsync("document.body.dispatchEvent(new KeyboardEvent('keydown',{code:'Space',bubbles:true}))");
            if(await core.ExecuteScriptAsync("!playing&&sources.size===0")!="true")throw new Exception("Space pause failed");
            Console.WriteLine("Streaming and Space shortcut passed");
            await core.ExecuteScriptAsync("$('reset').click();$('start').dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight'}))");
            if(await core.ExecuteScriptAsync("a===1000&&b===4000")!="true") throw new Exception("Keyboard failed");
            core.Profile.PreferredColorScheme=CoreWebView2PreferredColorScheme.Light;
            foreach(int width in new int[]{390,768,1080}) {
                Width=(int)(width*1.5);
                await Task.Delay(150);
                using(var f=File.Create("build/light"+width+".png")) await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
                Console.WriteLine(await core.ExecuteScriptAsync("[innerWidth,document.body.scrollWidth,$('from').value,$('to').value]"));
            }
            core.Profile.PreferredColorScheme=CoreWebView2PreferredColorScheme.Auto;
            foreach(string input in Directory.GetFiles("build","sample clip.*")) {
                HandleAction("drop",Path.GetFullPath(input));
                await Task.Delay(400);
                await core.ExecuteScriptAsync("setPoint('start',1500);setPoint('end',2400);$('play').click()");
                await Task.Delay(450);
                if(await core.ExecuteScriptAsync("playing&&peak()>0.05&&cursor>1500&&cursor<2400")!="true")throw new Exception(input+" playback failed");
                await core.ExecuteScriptAsync("pause()");
                Console.WriteLine(input+" preview passed");
                var c=Media.Inspect(Path.GetFullPath(input),CancellationToken.None);
                Console.WriteLine(input+" "+c.Duration+" "+c.Codec);
                foreach(bool wav in new[]{false,true}) {
                    string result=Path.GetFullPath("build/"+Path.GetExtension(input).Substring(1)+(wav?".wav":".mp3"));
                    Media.Export(c,1250,2750,wav,result,p=>{},CancellationToken.None);
                    var check=Media.Inspect(result,CancellationToken.None);
                    var peaks=Media.Wave(check,CancellationToken.None);
                    int first=Array.FindIndex(peaks,v=>v>2000),last=Array.FindLastIndex(peaks,v=>v>2000);
                    Console.WriteLine(result+" "+check.Duration+" "+check.Rate+" "+check.Channels+" "+first+".."+last);
                    if(Math.Abs(check.Duration-1500)>50||check.Rate!="48000"||check.Channels!=2||Math.Abs(first-100)>15||Math.Abs(last-500)>15)
                        Environment.ExitCode=1;
                }
            }
            try { Media.Inspect("build/silent.mp4",CancellationToken.None); throw new Exception("No audio detection failed"); }
            catch(IOException ex){Console.WriteLine(ex.Message);}
        } catch(Exception ex) { Console.WriteLine(ex); Environment.ExitCode=1; }
        Close();
    }
}
