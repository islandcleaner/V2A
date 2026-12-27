using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;

class Clip {
    public string Path, Rate, Codec;
    public long Duration;
    public int Channels;
}

static class Media {
    static string Quote(string path) { return "\"" + path + "\""; }
    static string Seconds(long ms) { return (ms / 1000m).ToString("F3", CultureInfo.InvariantCulture); }

    static void Run(string name, string args, Action<Stream> read, CancellationToken token) {
        token.ThrowIfCancellationRequested();
        var info = new ProcessStartInfo(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", name+".exe"), args) {
            UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardError=true
        };
        using (var p = Process.Start(info))
        using (token.Register(delegate { try { p.Kill(); } catch (InvalidOperationException) {} })) {
            var error = p.StandardError.ReadToEndAsync();
            try { read(p.StandardOutput.BaseStream); }
            catch { if(!p.HasExited) p.Kill(); throw; }
            p.WaitForExit();
            token.ThrowIfCancellationRequested();
            string description = error.Result.Trim();
            if (p.ExitCode != 0)
                throw new IOException(description.Length == 0 ? "The file could not be processed." :
                    description.Substring(0, Math.Min(description.Length, 450)));
        }
    }

    public static Clip Inspect(string file, CancellationToken token) {
        if (!File.Exists(file)) throw new IOException("The video is no longer available.");
        string json = "";
        Run("ffprobe", "-v error -protocol_whitelist file -show_entries format=duration:stream=codec_type,sample_rate,channels,duration,sample_fmt -of json " + Quote(file),
            s => json = new StreamReader(s).ReadToEnd(), token);
        var data = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
        Dictionary<string,object> audio = null;
        double duration = 0;
        foreach (Dictionary<string,object> stream in (System.Collections.IEnumerable)data["streams"]) {
            if ((string)stream["codec_type"]=="audio" && audio==null) audio=stream;
            if ((string)stream["codec_type"]=="video" && stream.ContainsKey("duration"))
                duration=Math.Max(duration, Convert.ToDouble(stream["duration"],CultureInfo.InvariantCulture));
        }
        if (audio==null) throw new IOException("This video has no audio track. Choose another video.");
        var format=(Dictionary<string,object>)data["format"];
        if (duration<=0 && format.ContainsKey("duration")) duration=Convert.ToDouble(format["duration"],CultureInfo.InvariantCulture);
        if (!(duration>0)) throw new IOException("Could not read the video length.");
        string fmt=audio.ContainsKey("sample_fmt") ? (string)audio["sample_fmt"] : "";
        return new Clip { Path=file, Rate=(string)audio["sample_rate"], Channels=Convert.ToInt32(audio["channels"]),
            Duration=Math.Max(1,(long)Math.Round(duration*1000)),
            Codec=fmt.StartsWith("dbl") ? "pcm_f64le" : fmt.StartsWith("s32") ? "pcm_s32le" : "pcm_f32le" };
    }

    const string Input="-hide_banner -nostdin -loglevel error -protocol_whitelist file ";
    const string Audio=" -map 0:a:0 -vn -sn -dn -map_metadata -1 -map_chapters -1 ";
    public static void Preview(Clip clip,long start,long end,Action<string> emit,CancellationToken token) {
        if(start<0 || start>=end || end>clip.Duration) throw new IOException("Choose a valid preview range.");
        Run("ffmpeg",Input+"-ss "+Seconds(start)+" -i "+Quote(clip.Path)+Audio+"-t "+Seconds(end-start)+
            " -abort_on empty_output -ar 48000 -ac 2 -f s16le pipe:1", stream=>{
                // Quarter-second chunks of interleaved stereo PCM.
                var data=new byte[48000];
                while(true) {
                    int size=0,n;
                    while(size<data.Length && (n=stream.Read(data,size,data.Length-size))>0) size+=n;
                    token.ThrowIfCancellationRequested();
                    if(size>0) emit(Convert.ToBase64String(data,0,size));
                    if(size<data.Length) break;
                }
            },token);
    }
    public static int[] Wave(Clip clip, CancellationToken token) {
        int[] peaks=new int[600];
        Run("ffmpeg", Input+"-i "+Quote(clip.Path)+Audio+"-ac 1 -ar 2000 -f s16le pipe:1", s => {
            long count=0;
            byte[] b=new byte[16384];
            int n, low=-1;
            while ((n=s.Read(b,0,b.Length))>0) {
                for (int i=0;i<n;i++) {
                    if (low<0) { low=b[i]; continue; }
                    int peak=Math.Abs((int)(short)(low | b[i]<<8));
                    low=-1;
                    int k=(int)Math.Min(peaks.Length-1,count++*peaks.Length/(clip.Duration*2));
                    peaks[k]=Math.Max(peaks[k],peak);
                }
            }
        },token);
        return peaks;
    }

    public static void Export(Clip clip,long start,long end,bool wav,string output,Action<int> progress,CancellationToken token) {
        if(start<0 || end>clip.Duration || start>=end) throw new IOException("Choose a valid time range.");
        if(String.Equals(clip.Path,output,StringComparison.OrdinalIgnoreCase)) throw new IOException("Choose a different output file.");
        string tmp=Path.Combine(Path.GetDirectoryName(output),"v2a-"+Guid.NewGuid().ToString("N")+".part");
        string encoding=wav ? "-c:a "+clip.Codec+" -rf64 auto -f wav" :
            "-c:a libmp3lame -b:a 320k -ac "+Math.Min(2,clip.Channels)+" -ar "+(clip.Rate=="48000"?"48000":"44100")+" -f mp3";
        try {
            Run("ffmpeg", Input+"-ss "+Seconds(start)+" -i "+Quote(clip.Path)+Audio+"-t "+Seconds(end-start)+
                " -abort_on empty_output -progress pipe:1 "+encoding+" -n "+Quote(tmp), s=>{
                    var reader=new StreamReader(s);
                    string line;
                    while ((line=reader.ReadLine())!=null) {
                        long us;
                        if(line.StartsWith("out_time_us=") && long.TryParse(line.Substring(12),out us))
                            progress((int)Math.Min(99,Math.Max(0,us/10/(end-start))));
                    }
                },token);
            token.ThrowIfCancellationRequested();
            if(new FileInfo(tmp).Length<128) throw new IOException("No audio was found in that range.");
            if(File.Exists(output)) File.Replace(tmp,output,null);
            else File.Move(tmp,output);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
}
