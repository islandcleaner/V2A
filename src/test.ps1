$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    New-Item -ItemType Directory -Path build -Force | Out-Null
    foreach($ext in 'mp4','mkv','mov','webm','avi'){
        $enc=switch($ext){
            'webm'{'libvpx','libopus'}
            'avi'{'mpeg4','pcm_s16le'}
            'mov'{'mpeg4','pcm_s24le'}
            default {'mpeg4','aac'}
        }
        bin/ffmpeg.exe -v error -y -f lavfi -i color=size=160x90:rate=25:duration=4 -f lavfi -i 'aevalsrc=if(between(t\,1.5\,2.5)\,0.5*sin(440*2*PI*t)\,0):s=48000:d=4' -ac 2 -c:v $enc[0] -c:a $enc[1] "build/sample clip.$ext"
        if($LASTEXITCODE){throw 'Sample creation failed'}
    }
    bin/ffmpeg.exe -v error -y -i 'build/sample clip.mp4' -an -c:v copy build/silent.mp4
    ./src/build.ps1 -Test
    ./V2A.Tests.exe
    if($LASTEXITCODE){throw 'V2A tests failed'}
} finally { Pop-Location }
